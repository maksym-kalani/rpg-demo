using Microsoft.Extensions.Logging;
using NSubstitute;
using Unrolld.Business.Services;

namespace Unrolld.Business.Tests.Services;

public class ConsoleNotificationServiceTests
{
    [Fact]
    public async Task SendPasswordResetTokenAsync_OnInvocation_LogsOnlyUndeliveredOperation()
    {
        // Arrange
        const string email = "notification-canary@example.invalid";
        const string token = "reset-token-canary";
        var logger = Substitute.For<ILogger<ConsoleNotificationService>>();
        var service = new ConsoleNotificationService(logger);

        // Act
        await service.SendPasswordResetTokenAsync(email, token);

        // Assert
        var call = Assert.Single(logger.ReceivedCalls(), c => c.GetMethodInfo().Name == nameof(ILogger.Log));
        var arguments = call.GetArguments();
        Assert.Null(arguments[3]);
        var message = arguments[2]!.ToString()!;
        Assert.DoesNotContain(email, message);
        Assert.DoesNotContain(token, message);
        Assert.Contains("not delivered", message);
    }
}
