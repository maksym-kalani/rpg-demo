using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using RpgDemo.Business.Constants;
using RpgDemo.Business.Exceptions;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Configuration;
using RpgDemo.Business.Models.Auth;
using RpgDemo.Data;
using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Services;

public class AuthService(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    AppDbContext dbContext,
    IOptions<JwtSettings> jwtSettings,
    INotificationService notificationService) : IAuthService
{
    private readonly JwtSettings _jwtSettings = jwtSettings.Value;

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var user = new AppUser
        {
            UserName = request.Email,
            Email = request.Email,
            CreatedAt = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            var duplicateErrors = new[] { "DuplicateUserName", "DuplicateEmail" };
            if (result.Errors.Any(e => duplicateErrors.Contains(e.Code)))
                throw new ConflictException(StringConstants.EmailAlreadyInUse);

            throw new PasswordValidationException(result.Errors.Select(e => e.Description));
        }

        await userManager.AddToRoleAsync(user, AppRoles.User);

        return await GenerateAuthResponseAsync(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var result = await signInManager.PasswordSignInAsync(
            request.Email, request.Password, isPersistent: false, lockoutOnFailure: true);

        if (result.IsLockedOut)
            throw new AuthenticationException(StringConstants.AccountLockedOut);

        if (!result.Succeeded)
            throw new AuthenticationException(StringConstants.InvalidEmailOrPassword);

        var user = await userManager.FindByEmailAsync(request.Email)
            ?? throw new AuthenticationException(StringConstants.InvalidEmailOrPassword);

        return await GenerateAuthResponseAsync(user);
    }

    public async Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request)
    {
        var tokenHash = HashToken(request.RefreshToken);
        var storedToken = await dbContext.RefreshTokens
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Token == tokenHash);

        // Token reuse detection: only trigger when a rotated token is replayed (not explicitly revoked ones)
        if (storedToken is not null && storedToken.IsRevoked && storedToken.RevokeReason == RevokeReason.Rotated)
        {
            var activeTokens = await dbContext.RefreshTokens
                .Where(r => r.UserId == storedToken.UserId && r.RevokedAt == null && r.ExpiresAt > DateTime.UtcNow)
                .ToListAsync();

            foreach (var token in activeTokens)
            {
                token.RevokedAt = DateTime.UtcNow;
                token.RevokeReason = RevokeReason.SecurityRevocation;
            }

            await dbContext.SaveChangesAsync();

            throw new AuthenticationException(StringConstants.TokenReuseDetected);
        }

        if (storedToken is null || !storedToken.IsActive)
            throw new AuthenticationException(StringConstants.InvalidOrExpiredRefreshToken);

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        storedToken.RevokedAt = DateTime.UtcNow;
        storedToken.RevokeReason = RevokeReason.Rotated;
        await dbContext.SaveChangesAsync();

        var response = await GenerateAuthResponseAsync(storedToken.User);

        await transaction.CommitAsync();

        // Best-effort cleanup: remove expired tokens and user-revoked tokens, but keep
        // rotated tokens so that reuse detection continues to work
        var staleTokens = await dbContext.RefreshTokens
            .Where(r => r.UserId == storedToken.UserId &&
                (r.ExpiresAt <= DateTime.UtcNow ||
                 (r.RevokedAt != null && r.RevokeReason != RevokeReason.Rotated)))
            .ToListAsync();
        dbContext.RefreshTokens.RemoveRange(staleTokens);
        await dbContext.SaveChangesAsync();

        return response;
    }

    public async Task RevokeRefreshTokenAsync(ClaimsPrincipal userPrincipal, RefreshTokenRequest request)
    {
        var tokenHash = HashToken(request.RefreshToken);
        var storedToken = await dbContext.RefreshTokens
            .FirstOrDefaultAsync(r => r.Token == tokenHash);

        if (storedToken is null || !storedToken.IsActive)
            throw new AuthenticationException(StringConstants.InvalidOrExpiredRefreshToken);

        var user = await GetUserAsync(userPrincipal);
        if (storedToken.UserId != user.Id)
            throw new AuthorizationException(StringConstants.TokenDoesNotBelongToUser);

        storedToken.RevokedAt = DateTime.UtcNow;
        storedToken.RevokeReason = RevokeReason.UserRevoked;
        await dbContext.SaveChangesAsync();
    }

    public async Task AssignRoleAsync(AssignRoleRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email)
            ?? throw new NotFoundException(string.Format(StringConstants.UserNotFound, request.Email));

        var validRoles = new[] { AppRoles.Admin, AppRoles.Moderator, AppRoles.User };
        if (!validRoles.Contains(request.Role))
            throw new BusinessValidationException(string.Format(StringConstants.InvalidRole, request.Role, string.Join(", ", validRoles)));

        if (await userManager.IsInRoleAsync(user, request.Role))
            throw new ConflictException(string.Format(StringConstants.UserAlreadyHasRole, request.Role));

        var result = await userManager.AddToRoleAsync(user, request.Role);
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new BusinessValidationException(errors);
        }
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
            return;

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        await notificationService.SendPasswordResetTokenAsync(request.Email, token);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
            throw new BusinessValidationException(StringConstants.PasswordResetFailed);

        var result = await userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            var hasPasswordErrors = result.Errors.Any(e =>
                e.Code.StartsWith("Password", StringComparison.Ordinal));

            if (hasPasswordErrors)
                throw new PasswordValidationException(result.Errors.Select(e => e.Description));

            throw new BusinessValidationException(StringConstants.PasswordResetFailed);
        }

        await RevokeAllActiveRefreshTokensAsync(user.Id);
    }

    public async Task ChangePasswordAsync(ClaimsPrincipal userPrincipal, ChangePasswordRequest request)
    {
        var user = await GetUserAsync(userPrincipal);

        // Verify current password via SignInManager so failures count toward lockout.
        var signInResult = await signInManager.CheckPasswordSignInAsync(
            user, request.CurrentPassword, lockoutOnFailure: true);

        if (signInResult.IsLockedOut)
            throw new AuthenticationException(StringConstants.AccountLockedOut);

        if (!signInResult.Succeeded)
            throw new AuthenticationException(StringConstants.IncorrectCurrentPassword);

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        var result = await userManager.ChangePasswordAsync(
            user, request.CurrentPassword, request.NewPassword);

        if (!result.Succeeded)
            throw new PasswordValidationException(result.Errors.Select(e => e.Description));

        await RevokeAllActiveRefreshTokensAsync(user.Id);

        await transaction.CommitAsync();
    }

    private async Task<AppUser> GetUserAsync(ClaimsPrincipal userPrincipal)
    {
        var userId = userPrincipal.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? throw new AuthenticationException(StringConstants.UserIdNotFoundInToken);

        return await userManager.FindByIdAsync(userId)
            ?? throw new AuthenticationException(StringConstants.UserIdNotFoundInToken);
    }

    private async Task RevokeAllActiveRefreshTokensAsync(string userId)
    {
        var activeTokens = await dbContext.RefreshTokens
            .Where(r => r.UserId == userId && r.RevokedAt == null && r.ExpiresAt > DateTime.UtcNow)
            .ToListAsync();

        if (activeTokens.Count == 0)
            return;

        var now = DateTime.UtcNow;
        foreach (var token in activeTokens)
        {
            token.RevokedAt = now;
            token.RevokeReason = RevokeReason.SecurityRevocation;
        }

        await dbContext.SaveChangesAsync();
    }

    private async Task<AuthResponse> GenerateAuthResponseAsync(AppUser user)
    {
        var accessToken = await GenerateAccessTokenAsync(user);
        var (_, rawToken) = await GenerateRefreshTokenAsync(user);

        return new AuthResponse
        {
            AccessToken = accessToken,
            RefreshToken = rawToken,
            ExpiresAt = DateTime.UtcNow.AddMinutes(_jwtSettings.AccessTokenExpirationMinutes)
        };
    }

    private async Task<string> GenerateAccessTokenAsync(AppUser user)
    {
        var roles = await userManager.GetRolesAsync(user);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email!),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(StringConstants.SecurityStampClaim, user.SecurityStamp ?? string.Empty)
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Key));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expiration = DateTime.UtcNow.AddMinutes(_jwtSettings.AccessTokenExpirationMinutes);

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: expiration,
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private async Task<(RefreshToken Entity, string RawToken)> GenerateRefreshTokenAsync(AppUser user)
    {
        // Enforce max active sessions cap — revoke oldest tokens beyond limit (minus 1 for the new one)
        var maxSessions = _jwtSettings.MaxActiveSessionsPerUser;
        var activeTokens = await dbContext.RefreshTokens
            .Where(r => r.UserId == user.Id && r.RevokedAt == null && r.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        if (activeTokens.Count >= maxSessions)
        {
            var tokensToRevoke = activeTokens.Skip(maxSessions - 1);
            foreach (var token in tokensToRevoke)
            {
                token.RevokedAt = DateTime.UtcNow;
                token.RevokeReason = RevokeReason.SecurityRevocation;
            }
        }

        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            Token = HashToken(rawToken),
            ExpiresAt = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpirationDays),
            CreatedAt = DateTime.UtcNow,
            UserId = user.Id
        };

        dbContext.RefreshTokens.Add(refreshToken);
        await dbContext.SaveChangesAsync();

        return (refreshToken, rawToken);
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexStringLower(bytes);
    }
}