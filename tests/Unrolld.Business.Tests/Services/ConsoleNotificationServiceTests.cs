using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Unrolld.Business.Configuration;
using Unrolld.Business.Services;

namespace Unrolld.Business.Tests.Services;

public class ConsoleNotificationServiceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendPasswordResetTokenAsync_OnInvocation_NeverLogsTheToken(bool includeDetails)
    {
        // Arrange
        const string email = "notification-canary@example.invalid";
        const string token = "reset-token-canary";
        var logger = Substitute.For<ILogger<ConsoleNotificationService>>();
        var service = new ConsoleNotificationService(logger,
            Options.Create(new OperationLoggingOptions { IncludeDetails = includeDetails }));

        // Act
        await service.SendPasswordResetTokenAsync(email, token);

        // Assert
        var call = Assert.Single(logger.ReceivedCalls(), c => c.GetMethodInfo().Name == nameof(ILogger.Log));
        var arguments = call.GetArguments();
        Assert.Null(arguments[3]);
        var message = arguments[2]!.ToString()!;
        if (includeDetails) Assert.Contains(email, message);
        else Assert.DoesNotContain(email, message);
        Assert.DoesNotContain(token, message);
        Assert.Contains("token [REDACTED]", message);
        Assert.Contains("not delivered", message);
    }
}
