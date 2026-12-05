using Microsoft.Extensions.Logging;
using Unrolld.Business.Interfaces;

namespace Unrolld.Business.Services;

public class ConsoleNotificationService(ILogger<ConsoleNotificationService> logger) : INotificationService
{
    /// <inheritdoc />
    public Task SendPasswordResetTokenAsync(string email, string token)
    {
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Password reset token for {Email}: {Token}", email, token);
        return Task.CompletedTask;
    }
}
