using Microsoft.Extensions.Logging;
using RpgDemo.Business.Interfaces;

namespace RpgDemo.Business.Services;

public class ConsoleNotificationService(ILogger<ConsoleNotificationService> logger) : INotificationService
{
    public Task SendPasswordResetTokenAsync(string email, string token)
    {
        logger.LogInformation("Password reset token for {Email}: {Token}", email, token);
        return Task.CompletedTask;
    }
}
