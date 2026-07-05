using System.Security.Claims;
using RpgDemo.Business.Models.Auth;

namespace RpgDemo.Business.Interfaces;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request);
    Task<AuthResponse> LoginAsync(LoginRequest request);
    Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request);
    Task RevokeRefreshTokenAsync(ClaimsPrincipal userPrincipal, RefreshTokenRequest request);
    Task AssignRoleAsync(AssignRoleRequest request);
    Task ForgotPasswordAsync(ForgotPasswordRequest request);
    Task ResetPasswordAsync(ResetPasswordRequest request);
    Task ChangePasswordAsync(ClaimsPrincipal userPrincipal, ChangePasswordRequest request);
}