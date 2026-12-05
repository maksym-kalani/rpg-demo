using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Unrolld.Api.Tests.Infrastructure;

public sealed class CommitFaultInterceptor : DbTransactionInterceptor
{
    public bool FailBeforeCommit { get; set; }
    public bool FailAfterCommit { get; set; }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
        TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        if (FailBeforeCommit)
            throw new InvalidOperationException("Injected pre-commit failure");
        return ValueTask.FromResult(result);
    }

    /// <inheritdoc />
    public override Task TransactionCommittedAsync(DbTransaction transaction,
        TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        if (FailAfterCommit)
            throw new InvalidOperationException("Injected post-commit failure");
        return Task.CompletedTask;
    }
}
