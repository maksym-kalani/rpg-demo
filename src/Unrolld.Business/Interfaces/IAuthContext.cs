namespace Unrolld.Business.Interfaces;

public interface IAuthContext
{
    string? UserId { get; }
    Task<bool> CanModerateAsync();
}
