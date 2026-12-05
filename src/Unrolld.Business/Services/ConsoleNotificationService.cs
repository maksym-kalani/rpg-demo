using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Unrolld.Business.Configuration;
using Unrolld.Business.Interfaces;

namespace Unrolld.Business.Services;

public class ConsoleNotificationService(
    ILogger<ConsoleNotificationService> logger,
    IOptions<OperationLoggingOptions> loggingOptions) : INotificationService
{
    /// <inheritdoc />
    public Task SendPasswordResetTokenAsync(string email, string token)
    {
        logger.LogWarning("Password reset notification not delivered: transport is not configured (recipient {Email}, token [REDACTED])",
            loggingOptions.Value.Mask(email));
        return Task.CompletedTask;
    }
}
