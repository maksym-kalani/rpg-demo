using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Unrolld.Api.Auth;
using Unrolld.Api.Extensions;
using Unrolld.Business.Constants;
using Unrolld.Data.Entities;

namespace Unrolld.Api.Tests.Errors;

public class ProblemDetailsCallbackTests
{
    [Theory]
    [InlineData(true, 401, StringConstants.AuthenticationRequired)]
    [InlineData(false, 403, StringConstants.InsufficientPermissions)]
    public async Task JwtCallbacks_OnRejectedAuthentication_WriteSafeProblem(bool challenge, int status, string title)
    {
        // Arrange
        using var userManager = Substitute.For<UserManager<AppUser>>(
            Substitute.For<IUserStore<AppUser>>(), null, null, null, null, null, null, null, null);
        var events = new ProblemDetailsJwtBearerEvents(userManager);
        var context = new DefaultHttpContext { TraceIdentifier = "callback-trace" };
        using var output = new MemoryStream();
        context.Response.Body = output;
        var scheme = new AuthenticationScheme("Bearer", null, typeof(JwtBearerHandler));
        var options = new JwtBearerOptions();
        var challengeContext = new JwtBearerChallengeContext(context, scheme, options, new AuthenticationProperties())
        {
            Error = "private-canary",
            ErrorDescription = "private-canary"
        };

        // Act
        if (challenge)
            await events.Challenge(challengeContext);
        else
            await events.Forbidden(new ForbiddenContext(context, scheme, options));

        // Assert
        Assert.Equal(status, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);
        Assert.Equal(challenge, challengeContext.Handled);
        Assert.Equal(challenge ? "Bearer" : "", context.Response.Headers.WWWAuthenticate.ToString());
        using var body = JsonDocument.Parse(output.ToArray());
        Assert.Equal(status, body.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(title, body.RootElement.GetProperty("title").GetString());
        Assert.Equal("callback-trace", body.RootElement.GetProperty("traceId").GetString());
        Assert.DoesNotContain("private-canary", body.RootElement.GetRawText());
        Assert.Empty(userManager.ReceivedCalls());
    }

    [Fact]
    public async Task OnRejected_OnRateLimit_Writes429Problem()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddAuthRateLimiting();
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<RateLimiterOptions>>().Value;
        var context = new DefaultHttpContext { TraceIdentifier = "rate-limit-trace" };
        using var output = new MemoryStream();
        context.Response.Body = output;
        using var lease = Substitute.For<RateLimitLease>();
        var rejected = new OnRejectedContext { HttpContext = context, Lease = lease };

        // Act
        await options.OnRejected!(rejected, CancellationToken.None);

        // Assert
        Assert.Equal(429, options.RejectionStatusCode);
        Assert.Equal(429, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);
        using var body = JsonDocument.Parse(output.ToArray());
        Assert.Equal(429, body.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("Too Many Requests", body.RootElement.GetProperty("title").GetString());
        Assert.Equal("rate-limit-trace", body.RootElement.GetProperty("traceId").GetString());
    }
}
