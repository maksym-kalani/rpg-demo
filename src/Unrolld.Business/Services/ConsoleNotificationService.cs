using Microsoft.Extensions.Logging;
using Unrolld.Business.Interfaces;

namespace Unrolld.Business.Services;

public class ConsoleNotificationService(ILogger<ConsoleNotificationService> logger) : INotificationService
{
    /// <inheritdoc />
    public Task SendPasswordResetTokenAsync(string email, string token)
    {
        // This stub does not send email. Never log recovery credentials or recipient values.
        logger.LogWarning("Password reset notification not delivered: transport is not configured");
        return Task.CompletedTask;
    }
}
