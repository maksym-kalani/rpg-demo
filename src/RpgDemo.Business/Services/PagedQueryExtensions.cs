using Microsoft.EntityFrameworkCore;
using RpgDemo.Business.Constants;
using RpgDemo.Business.Exceptions;
using RpgDemo.Business.Models.Common;

namespace RpgDemo.Business.Services;

internal static class PagedQueryExtensions
{
    public static async Task<PagedResponse<TResponse>> ToPagedResponseAsync<TEntity, TResponse>(
        this IQueryable<TEntity> query,
        PagedRequest request,
        SortMap<TEntity> sortMap,
        Func<TEntity, TResponse> map,
        CancellationToken ct)
    {
        var totalCount = await query.CountAsync(ct);
        var offset = (long)(request.Page - 1) * request.PageSize;
        if (offset > int.MaxValue)
            throw new BusinessValidationException(StringConstants.PageTooLarge);

        var entities = await query
            .ApplySort(request, sortMap)
            .Skip((int)offset)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResponse<TResponse>
        {
            Items = entities.Select(map).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount,
        };
    }

    private static IQueryable<TEntity> ApplySort<TEntity>(
        this IQueryable<TEntity> query,
        PagedRequest request,
        SortMap<TEntity> sortMap)
    {
        var (field, direction) = string.IsNullOrWhiteSpace(request.SortBy)
            ? (sortMap.DefaultField, sortMap.DefaultDirection)
            : (request.SortBy, request.SortDirection);

        if (!sortMap.TryGet(field, out var keySelector))
            throw new BusinessValidationException(string.Format(
                StringConstants.UnsupportedSortField,
                field,
                string.Join(", ", sortMap.SupportedFields)));

        var ordered = direction == SortDirection.Desc
            ? query.OrderByDescending(keySelector)
            : query.OrderBy(keySelector);

        return ordered.ThenBy(sortMap.TieBreaker);
    }
}
