using Microsoft.Extensions.Logging;
using Unrolld.Business.Interfaces;
using Unrolld.Business.Mappers;
using Unrolld.Business.Models.Common;
using Unrolld.Business.Models.GameSystem;
using Unrolld.Data;
using Unrolld.Data.Entities;

namespace Unrolld.Business.Services;

public partial class GameSystemService(AppDbContext context, ILogger<GameSystemService> logger) : IGameSystemService
{
    [LoggerMessage(0, LogLevel.Debug, "Retrieving game systems page {Page} size {PageSize}")]
    private static partial void LogPage(ILogger logger, int page, int pageSize);

    [LoggerMessage(0, LogLevel.Debug, "Retrieved {Count} of {Total} game systems")]
    private static partial void LogRetrieved(ILogger logger, int count, int total);

    [LoggerMessage(0, LogLevel.Debug, "Retrieving game system {Id}")]
    private static partial void LogRetrieving(ILogger logger, Guid id);

    [LoggerMessage(0, LogLevel.Debug, "Game system {Id} not found")]
    private static partial void LogNotFound(ILogger logger, Guid id);

    [LoggerMessage(0, LogLevel.Debug, "Created game system {Id} with name {Name}")]
    private static partial void LogCreated(ILogger logger, Guid id, string name);

    [LoggerMessage(0, LogLevel.Debug, "Updating game system {Id}")]
    private static partial void LogUpdating(ILogger logger, Guid id);

    [LoggerMessage(0, LogLevel.Debug, "Game system {Id} not found for update")]
    private static partial void LogUpdateNotFound(ILogger logger, Guid id);

    [LoggerMessage(0, LogLevel.Debug, "Updated game system {Id}")]
    private static partial void LogUpdated(ILogger logger, Guid id);

    [LoggerMessage(0, LogLevel.Debug, "Deleting game system {Id}")]
    private static partial void LogDeleting(ILogger logger, Guid id);

    [LoggerMessage(0, LogLevel.Debug, "Game system {Id} not found for deletion")]
    private static partial void LogDeleteNotFound(ILogger logger, Guid id);

    [LoggerMessage(0, LogLevel.Debug, "Deleted game system {Id}")]
    private static partial void LogDeleted(ILogger logger, Guid id);

    private static readonly SortMap<GameSystem> SortMap =
        new SortMap<GameSystem>(nameof(GameSystem.Name), SortDirection.Asc, g => g.Id)
            .Add(nameof(GameSystem.Name), g => g.Name)
            .Add(nameof(GameSystem.CreatedAt), g => g.CreatedAt);

    /// <inheritdoc />
    public async Task<PagedResponse<GameSystemResponse>> GetAllAsync(GameSystemQueryRequest request, CancellationToken ct = default)
    {
        if (logger.IsEnabled(LogLevel.Debug))
            LogPage(logger, request.Page, request.PageSize);

        IQueryable<GameSystem> query = context.GameSystems;
        if (!string.IsNullOrWhiteSpace(request.Name))
            query = query.Where(g => g.Name.ToLower().Contains(request.Name.ToLower()));

        var result = await query.ToPagedResponseAsync(request, SortMap, e => e.ToResponse(), ct);
        if (logger.IsEnabled(LogLevel.Debug))
            LogRetrieved(logger, result.Items.Count, result.TotalCount);
        return result;
    }

    /// <inheritdoc />
    public async Task<GameSystemResponse?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        LogRetrieving(logger, id);
        var entity = await context.GameSystems.FindAsync([id], ct);
        if (entity is null)
            LogNotFound(logger, id);
        return entity?.ToResponse();
    }

    /// <inheritdoc />
    public async Task<GameSystemResponse> CreateAsync(CreateGameSystemRequest request, CancellationToken ct = default)
    {
        var entity = new GameSystem
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Description = request.Description,
            CoverImageUrl = request.CoverImageUrl,
            CreatedAt = DateTime.UtcNow,
        };
        context.GameSystems.Add(entity);
        await context.SaveChangesAsync(ct);
        if (logger.IsEnabled(LogLevel.Debug))
            LogCreated(logger, entity.Id, entity.Name);
        return entity.ToResponse();
    }

    /// <inheritdoc />
    public async Task<GameSystemResponse?> UpdateAsync(Guid id, UpdateGameSystemRequest request, CancellationToken ct = default)
    {
        LogUpdating(logger, id);
        var existing = await context.GameSystems.FindAsync([id], ct);
        if (existing is null)
        {
            LogUpdateNotFound(logger, id);
            return null;
        }

        existing.Name = request.Name;
        existing.Description = request.Description;
        existing.CoverImageUrl = request.CoverImageUrl;

        await context.SaveChangesAsync(ct);
        LogUpdated(logger, id);
        return existing.ToResponse();
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        LogDeleting(logger, id);
        var existing = await context.GameSystems.FindAsync([id], ct);
        if (existing is null)
        {
            LogDeleteNotFound(logger, id);
            return false;
        }

        context.GameSystems.Remove(existing);
        await context.SaveChangesAsync(ct);
        LogDeleted(logger, id);
        return true;
    }
}