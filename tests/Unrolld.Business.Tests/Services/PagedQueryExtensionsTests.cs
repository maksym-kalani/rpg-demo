using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using NSubstitute;
using Unrolld.Business.Constants;
using Unrolld.Business.Exceptions;
using Unrolld.Business.Models.Common;
using Unrolld.Business.Services;

namespace Unrolld.Business.Tests.Services;

public sealed class PagedQueryExtensionsTests
{
    private readonly SortMap<string> sortMap = new SortMap<string>("Name", SortDirection.Asc, name => name)
        .Add("Name", name => name);

    [Fact]
    public async Task ToPagedResponseAsync_OnOffsetOverflow_ReturnsValidationError()
    {
        // Arrange
        var query = MockCountQuery();
        var request = new PagedRequest { Page = int.MaxValue, PageSize = PagedRequest.MaxPageSize };

        // Act
        var error = await Assert.ThrowsAsync<BusinessValidationException>(() =>
            query.ToPagedResponseAsync(request, sortMap, name => name, CancellationToken.None));

        // Assert
        Assert.Equal(StringConstants.PageTooLarge, error.Message);
    }

    [Fact]
    public async Task ToPagedResponseAsync_OnUnknownSortField_ReturnsValidationError()
    {
        // Arrange
        var query = MockCountQuery();
        var request = new PagedRequest { SortBy = "Unsupported" };

        // Act
        var error = await Assert.ThrowsAsync<BusinessValidationException>(() =>
            query.ToPagedResponseAsync(request, sortMap, name => name, CancellationToken.None));

        // Assert
        Assert.Contains("Unsupported", error.Message);
    }

    private static IQueryable<string> MockCountQuery()
    {
        var provider = Substitute.For<IAsyncQueryProvider>();
        provider.ExecuteAsync<Task<int>>(Arg.Any<Expression>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(0));
        var query = Substitute.For<IQueryable<string>>();
        query.Provider.Returns(provider);
        query.Expression.Returns(Array.Empty<string>().AsQueryable().Expression);
        return query;
    }
}
