using System.Collections.Concurrent;
using Unrolld.Business.Interfaces;

namespace Unrolld.Api.Tests.Infrastructure;

public sealed class TestNotificationTransport : INotificationService
{
    public ConcurrentQueue<(string Email, string Token)> Messages { get; } = new();

    /// <inheritdoc />
    public Task SendPasswordResetTokenAsync(string email, string token)
    {
        Messages.Enqueue((email, token));
        return Task.CompletedTask;
    }
}
