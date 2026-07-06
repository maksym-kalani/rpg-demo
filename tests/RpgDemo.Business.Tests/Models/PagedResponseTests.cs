using RpgDemo.Business.Models.Common;

namespace RpgDemo.Business.Tests.Models;

public class PagedResponseTests
{
    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(1, 20, 1)]
    [InlineData(20, 20, 1)]
    [InlineData(21, 20, 2)]
    public void TotalPages_OnVariousCounts_RoundsUpToFullPages(int totalCount, int pageSize, int expectedTotalPages)
    {
        // Arrange
        var response = new PagedResponse<int>
        {
            Items = [],
            Page = 1,
            PageSize = pageSize,
            TotalCount = totalCount,
        };

        // Act & Assert
        Assert.Equal(expectedTotalPages, response.TotalPages);
    }

    [Theory]
    [InlineData(1, 40, true, false)]
    [InlineData(2, 40, false, true)]
    [InlineData(1, 5, false, false)]
    [InlineData(1, 0, false, false)]
    public void HasNextAndPreviousPage_OnPagePosition_ReflectNeighbouringPages(
        int page, int totalCount, bool expectedHasNext, bool expectedHasPrevious)
    {
        // Arrange
        var response = new PagedResponse<int>
        {
            Items = [],
            Page = page,
            PageSize = 20,
            TotalCount = totalCount,
        };

        // Act & Assert
        Assert.Equal(expectedHasNext, response.HasNextPage);
        Assert.Equal(expectedHasPrevious, response.HasPreviousPage);
    }
}
