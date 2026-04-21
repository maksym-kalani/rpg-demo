using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using RpgDemo.Business.Exceptions;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Models.Auth;
using RpgDemo.Data;
using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Services;

public class AuthService(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    AppDbContext dbContext,
    IOptions<JwtSettings> jwtSettings) : IAuthService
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
            throw new AuthenticationException("Account is locked out. Please try again later.");

        if (!result.Succeeded)
            throw new AuthenticationException("Invalid email or password.");

        var user = await userManager.FindByEmailAsync(request.Email)
            ?? throw new AuthenticationException("Invalid email or password.");

        return await GenerateAuthResponseAsync(user);
    }

    public async Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request)
    {
        var tokenHash = HashToken(request.RefreshToken);
        var storedToken = await dbContext.RefreshTokens
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Token == tokenHash);

        // Token reuse detection: if a revoked token is presented, revoke all tokens for the user
        if (storedToken is not null && storedToken.IsRevoked)
        {
            var activeTokens = await dbContext.RefreshTokens
                .Where(r => r.UserId == storedToken.UserId && r.RevokedAt == null && r.ExpiresAt > DateTime.UtcNow)
                .ToListAsync();

            foreach (var token in activeTokens)
                token.RevokedAt = DateTime.UtcNow;

            await dbContext.SaveChangesAsync();

            throw new AuthenticationException("Token reuse detected. All sessions have been revoked.");
        }

        if (storedToken is null || !storedToken.IsActive)
            throw new AuthenticationException("Invalid or expired refresh token.");

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        storedToken.RevokedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();

        var response = await GenerateAuthResponseAsync(storedToken.User);

        await transaction.CommitAsync();

        // Best-effort cleanup of expired/revoked tokens for this user
        var staleTokens = await dbContext.RefreshTokens
            .Where(r => r.UserId == storedToken.UserId && (r.RevokedAt != null || r.ExpiresAt <= DateTime.UtcNow))
            .ToListAsync();
        dbContext.RefreshTokens.RemoveRange(staleTokens);
        await dbContext.SaveChangesAsync();

        return response;
    }

    public async Task RevokeRefreshTokenAsync(RefreshTokenRequest request)
    {
        var tokenHash = HashToken(request.RefreshToken);
        var storedToken = await dbContext.RefreshTokens
            .FirstOrDefaultAsync(r => r.Token == tokenHash);

        if (storedToken is null || !storedToken.IsActive)
            throw new AuthenticationException("Invalid or expired refresh token.");

        if (storedToken.UserId != request.UserId)
            throw new AuthorizationException("Token does not belong to the current user.");

        storedToken.RevokedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();
    }

    public async Task AssignRoleAsync(AssignRoleRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email)
            ?? throw new NotFoundException($"User '{request.Email}' not found.");

        var validRoles = new[] { AppRoles.Admin, AppRoles.Moderator, AppRoles.User };
        if (!validRoles.Contains(request.Role))
            throw new BusinessValidationException($"Invalid role '{request.Role}'. Valid roles: {string.Join(", ", validRoles)}");

        if (await userManager.IsInRoleAsync(user, request.Role))
            throw new ConflictException($"User already has role '{request.Role}'.");

        var result = await userManager.AddToRoleAsync(user, request.Role);
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new BusinessValidationException(errors);
        }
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
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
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