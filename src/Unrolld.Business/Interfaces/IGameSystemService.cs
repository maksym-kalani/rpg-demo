using Unrolld.Business.Models.Common;
using Unrolld.Business.Models.GameSystem;

namespace Unrolld.Business.Interfaces;

/// <summary>
/// Creates, changes, deletes, and retrieves game systems.
/// </summary>
public interface IGameSystemService
{
    /// <summary>
    /// Lists game systems with a case-insensitive name filter, sort order, and pagination.
    /// </summary>
    /// <param name="request">The name filter, sort order, and page selection.</param>
    /// <param name="ct">The cancellation token for database operations.</param>
    /// <returns>The selected game-system page and pagination data.</returns>
    Task<PagedResponse<GameSystemResponse>> GetAllAsync(GameSystemQueryRequest request, CancellationToken ct = default);

    /// <summary>
    /// Retrieves a game system by its ID.
    /// </summary>
    /// <param name="id">The game-system ID.</param>
    /// <param name="ct">The cancellation token for database operations.</param>
    /// <returns>The game system, or null when it does not exist.</returns>
    Task<GameSystemResponse?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Creates a game system with a new ID and creation time.
    /// </summary>
    /// <param name="request">The game-system details to store.</param>
    /// <param name="ct">The cancellation token for database operations.</param>
    /// <returns>The stored game system.</returns>
    Task<GameSystemResponse> CreateAsync(CreateGameSystemRequest request, CancellationToken ct = default);

    /// <summary>
    /// Replaces an existing game system's name, description, and cover-image URL.
    /// </summary>
    /// <param name="id">The game-system ID.</param>
    /// <param name="request">The replacement game-system details.</param>
    /// <param name="ct">The cancellation token for database operations.</param>
    /// <returns>The updated game system, or null when it does not exist.</returns>
    Task<GameSystemResponse?> UpdateAsync(Guid id, UpdateGameSystemRequest request, CancellationToken ct = default);

    /// <summary>
    /// Deletes a game system by its ID.
    /// </summary>
    /// <param name="id">The game-system ID.</param>
    /// <param name="ct">The cancellation token for database operations.</param>
    /// <returns>True when the game system was deleted; false when it did not exist.</returns>
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
