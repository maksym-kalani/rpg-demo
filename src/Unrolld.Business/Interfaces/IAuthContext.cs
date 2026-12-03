namespace Unrolld.Business.Interfaces;

/// <summary>
/// Provides the current request's account identity.
/// </summary>
public interface IAuthContext
{
    /// <summary>
    /// Gets the account ID from the current request.
    /// </summary>
    /// <value>The account ID, or null when no subject claim is available.</value>
    string? UserId { get; }
}
