using Microsoft.Extensions.Logging;
using Unrolld.Business.Interfaces;

namespace Unrolld.Business.Services;

public partial class ConsoleNotificationService(ILogger<ConsoleNotificationService> logger) : INotificationService
{
    [LoggerMessage(0, LogLevel.Information, "Password reset token for {Email}: {Token}")]
    private static partial void LogPasswordReset(ILogger logger, string email, string token);

    /// <inheritdoc />
    public Task SendPasswordResetTokenAsync(string email, string token)
    {
        LogPasswordReset(logger, email, token);
        return Task.CompletedTask;
    }
}
