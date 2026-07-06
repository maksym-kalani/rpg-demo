using System.ComponentModel.DataAnnotations;

namespace RpgDemo.Business.Models.Common;

public class PagedRequest
{
    public const int MaxPageSize = 100;
    public const int DefaultPageSize = 20;

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; set; } = DefaultPageSize;

    public string? SortBy { get; set; }

    public SortDirection SortDirection { get; set; } = SortDirection.Asc;
}
