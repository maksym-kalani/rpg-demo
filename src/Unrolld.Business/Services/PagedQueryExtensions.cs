using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Unrolld.Business.Constants;
using Unrolld.Business.Exceptions;
using Unrolld.Business.Models.Common;

namespace Unrolld.Business.Services;

internal static class PagedQueryExtensions
{
    private static readonly CompositeFormat UnsupportedSortFieldFormat = CompositeFormat.Parse(StringConstants.UnsupportedSortField);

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
                CultureInfo.CurrentCulture, UnsupportedSortFieldFormat,
                field,
                string.Join(", ", sortMap.SupportedFields)));

        var ordered = direction == SortDirection.Desc
            ? query.OrderByDescending(keySelector)
            : query.OrderBy(keySelector);

        return ordered.ThenBy(sortMap.TieBreaker);
    }
}
