using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Unrolld.Api.Logging;

namespace Unrolld.Api.Tests.Logging;

public class RedactingConsoleFormatterTests
{
    [Theory]
    [InlineData("Password")]
    [InlineData("currentPassword")]
    [InlineData("NEWPASSWORD")]
    [InlineData("Token")]
    [InlineData("AccessToken")]
    [InlineData("RefreshToken")]
    [InlineData("CustomCredential")]
    public void Write_OnSecretField_MasksMessageStateAndScopes(string property)
    {
        // Arrange
        const string secret = "message-secret-canary";
        const string scopeSecret = "scope-secret-canary";
        var options = Substitute.For<IOptionsMonitor<RedactingConsoleFormatterOptions>>();
        options.CurrentValue.Returns(new RedactingConsoleFormatterOptions
        {
            IncludeScopes = true,
            AdditionalSecretProperties = ["CustomCredential"],
        });
        var sut = new RedactingConsoleFormatter(options);
        var scopes = Substitute.For<IExternalScopeProvider>();
        var scope = new Dictionary<string, object?> { ["IdToken"] = scopeSecret, ["RequestId"] = 7 };
        scopes.When(provider => provider.ForEachScope(Arg.Any<Action<object?, List<object?>>>(), Arg.Any<List<object?>>()))
            .Do(call => call.Arg<Action<object?, List<object?>>>()(scope, call.Arg<List<object?>>()));
        var entry = new LogEntry<KeyValuePair<string, object?>[]>(LogLevel.Warning, "Microsoft.Test", new EventId(12),
            [new("UserId", 42), new(property, secret), new("{OriginalFormat}", "User {UserId:D4}: {{{" + property + "}}}")],
            new InvalidOperationException("Operation failed"), (_, _) => $"User 0042: {{{secret}}}");
        using var writer = new StringWriter(CultureInfo.InvariantCulture);

        // Act
        sut.Write(entry, scopes, writer);

        // Assert
        var output = writer.ToString();
        Assert.DoesNotContain(secret, output);
        Assert.DoesNotContain(scopeSecret, output);
        using var json = JsonDocument.Parse(output);
        var log = json.RootElement;
        Assert.Equal("User 0042: {[REDACTED]}", log.GetProperty("Message").GetString());
        Assert.Equal(42, log.GetProperty("State").GetProperty("UserId").GetInt32());
        Assert.Equal("[REDACTED]", log.GetProperty("State").GetProperty(property).GetString());
        Assert.Equal(7, log.GetProperty("Scopes")[0].GetProperty("RequestId").GetInt32());
        Assert.Equal("[REDACTED]", log.GetProperty("Scopes")[0].GetProperty("IdToken").GetString());
        Assert.Contains("Operation failed", log.GetProperty("Exception").GetString());
    }

    [Theory]
    [InlineData("maria@example.com", "m***@example.com")]
    [InlineData("m@example.com", "***@example.com")]
    [InlineData("invalid-email-canary", "[REDACTED]")]
    public void Write_OnEmailField_MasksLocalPartInMessageAndState(string email, string expected)
    {
        // Arrange
        var options = Substitute.For<IOptionsMonitor<RedactingConsoleFormatterOptions>>();
        options.CurrentValue.Returns(new RedactingConsoleFormatterOptions());
        var sut = new RedactingConsoleFormatter(options);
        var entry = new LogEntry<KeyValuePair<string, object?>[]>(LogLevel.Information, "Unrolld.Notifications", new EventId(1),
            [new("RecipientEmail", email), new("{OriginalFormat}", "Sent to {RecipientEmail}")],
            null, (_, _) => $"Sent to {email}");
        using var writer = new StringWriter(CultureInfo.InvariantCulture);

        // Act
        sut.Write(entry, null, writer);

        // Assert
        var output = writer.ToString();
        Assert.DoesNotContain(email, output);
        using var json = JsonDocument.Parse(output);
        Assert.Equal($"Sent to {expected}", json.RootElement.GetProperty("Message").GetString());
        Assert.Equal(expected, json.RootElement.GetProperty("State").GetProperty("RecipientEmail").GetString());
    }

}
