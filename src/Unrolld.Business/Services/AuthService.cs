using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Unrolld.Business.Configuration;
using Unrolld.Business.Constants;
using Unrolld.Business.Exceptions;
using Unrolld.Business.Helpers;
using Unrolld.Business.Interfaces;
using Unrolld.Business.Models.Auth;
using Unrolld.Data;
using Unrolld.Data.Entities;

namespace Unrolld.Business.Services;

public class AuthService(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    AppDbContext dbContext,
    IOptions<JwtSettings> jwtSettings,
    INotificationService notificationService,
    IAuthContext authContext) : IAuthService
{
    private static readonly CompositeFormat BannedPermanentlyFormat = CompositeFormat.Parse(StringConstants.BannedPermanently);
    private static readonly CompositeFormat BannedTemporarilyFormat = CompositeFormat.Parse(StringConstants.BannedTemporarily);
    private static readonly CompositeFormat UserNotFoundFormat = CompositeFormat.Parse(StringConstants.UserNotFound);
    private static readonly CompositeFormat InvalidRoleFormat = CompositeFormat.Parse(StringConstants.InvalidRole);
    private static readonly CompositeFormat UserAlreadyHasRoleFormat = CompositeFormat.Parse(StringConstants.UserAlreadyHasRole);

    private readonly JwtSettings _jwtSettings = jwtSettings.Value;

    /// <inheritdoc />
    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var user = new AppUser
        {
            UserName = request.UserName,
            Email = request.Email,
            CreatedAt = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == "DuplicateUserName"))
                throw new ConflictException(StringConstants.UsernameAlreadyInUse);
            if (result.Errors.Any(e => e.Code == "DuplicateEmail"))
                throw new ConflictException(StringConstants.EmailAlreadyInUse);

            var hasPasswordErrors = result.Errors.Any(e =>
                e.Code.StartsWith("Password", StringComparison.Ordinal));
            if (hasPasswordErrors)
                throw new PasswordValidationException(result.Errors.Select(e => e.Description));

            throw new BusinessValidationException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        await userManager.AddToRoleAsync(user, AppRoles.User);

        return await GenerateAuthResponseAsync(user);
    }

    /// <inheritdoc />
    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var result = await signInManager.PasswordSignInAsync(
            request.UserName, request.Password, isPersistent: false, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            var lockedUser = await userManager.FindByNameAsync(request.UserName);

            if (lockedUser is null || !await userManager.CheckPasswordAsync(lockedUser, request.Password))
                throw new AuthenticationException(StringConstants.InvalidUsernameOrPassword);

            var activeBan = await dbContext.UserBans
                .ActiveForUser(lockedUser.Id, DateTime.UtcNow)
                .OrderByDescending(b => b.BannedAt)
                .FirstOrDefaultAsync();

            if (activeBan is null)
                throw new AuthenticationException(StringConstants.AccountLockedOut);

            throw new AuthenticationException(activeBan.BannedUntil is null
                ? string.Format(CultureInfo.CurrentCulture, BannedPermanentlyFormat, activeBan.Reason)
                : string.Format(CultureInfo.CurrentCulture, BannedTemporarilyFormat, activeBan.BannedUntil, activeBan.Reason));
        }

        if (!result.Succeeded)
            throw new AuthenticationException(StringConstants.InvalidUsernameOrPassword);

        var user = await userManager.FindByNameAsync(request.UserName)
            ?? throw new AuthenticationException(StringConstants.InvalidUsernameOrPassword);

        return await GenerateAuthResponseAsync(user);
    }

    /// <inheritdoc />
    public async Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request)
    {
        var tokenHash = HashToken(request.RefreshToken);
        var storedToken = await dbContext.RefreshTokens
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Token == tokenHash);

        if (storedToken is not null && storedToken.IsRevoked && storedToken.RevokeReason == RevokeReason.Rotated)
        {
            await RefreshTokenOps.RevokeAllActiveAsync(dbContext, storedToken.UserId);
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

        var staleTokens = await dbContext.RefreshTokens
            .Where(r => r.UserId == storedToken.UserId &&
                (r.ExpiresAt <= DateTime.UtcNow ||
                 (r.RevokedAt != null && r.RevokeReason != RevokeReason.Rotated)))
            .ToListAsync();
        dbContext.RefreshTokens.RemoveRange(staleTokens);
        await dbContext.SaveChangesAsync();

        return response;
    }

    /// <inheritdoc />
    public async Task RevokeRefreshTokenAsync(RefreshTokenRequest request)
    {
        var tokenHash = HashToken(request.RefreshToken);
        var storedToken = await dbContext.RefreshTokens
            .FirstOrDefaultAsync(r => r.Token == tokenHash);

        if (storedToken is null || !storedToken.IsActive)
            throw new AuthenticationException(StringConstants.InvalidOrExpiredRefreshToken);

        var user = await GetCurrentUserAsync();
        if (storedToken.UserId != user.Id)
            throw new AuthorizationException(StringConstants.TokenDoesNotBelongToUser);

        storedToken.RevokedAt = DateTime.UtcNow;
        storedToken.RevokeReason = RevokeReason.UserRevoked;
        await dbContext.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task AssignRoleAsync(AssignRoleRequest request)
    {
        var user = await userManager.FindByNameAsync(request.UserName)
            ?? throw new NotFoundException(string.Format(CultureInfo.CurrentCulture, UserNotFoundFormat, request.UserName));

        var validRoles = new[] { AppRoles.Admin, AppRoles.Moderator, AppRoles.User };
        if (!validRoles.Contains(request.Role))
            throw new BusinessValidationException(string.Format(CultureInfo.CurrentCulture, InvalidRoleFormat, request.Role, string.Join(", ", validRoles)));

        if (await userManager.IsInRoleAsync(user, request.Role))
            throw new ConflictException(string.Format(CultureInfo.CurrentCulture, UserAlreadyHasRoleFormat, request.Role));

        var result = await userManager.AddToRoleAsync(user, request.Role);
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new BusinessValidationException(errors);
        }
    }

    /// <inheritdoc />
    public async Task ForgotPasswordAsync(ForgotPasswordRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
            return;

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        await notificationService.SendPasswordResetTokenAsync(request.Email, token);
    }

    /// <inheritdoc />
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

        await RefreshTokenOps.RevokeAllActiveAsync(dbContext, user.Id);
    }

    /// <inheritdoc />
    public async Task ChangePasswordAsync(ChangePasswordRequest request)
    {
        var user = await GetCurrentUserAsync();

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

        await RefreshTokenOps.RevokeAllActiveAsync(dbContext, user.Id);

        await transaction.CommitAsync();
    }

    private async Task<AppUser> GetCurrentUserAsync() =>
        await userManager.FindByIdAsync(authContext.GetUserIdOrThrow())
        ?? throw new AuthenticationException(StringConstants.UserIdNotFoundInToken);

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
            new(StringConstants.UserNameClaim, user.UserName!),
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
