using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Unrolld.Api.Helpers;
using Unrolld.Api.Tests.Infrastructure;
using Unrolld.Data;

namespace Unrolld.Api.Tests.Helpers;

public class SecretSafeLoggingExtensionsTests
{
    [Fact]
    public void AddSecretSafeLogging_OnProviderOverridesAndReload_BlocksUnauditedCategoriesAtEveryLevel()
    {
        // Arrange
        using var capture = new CapturedLogs();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Logging:LogLevel:Default"] = "Information",
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging(b =>
        {
            b.AddSecretSafeLogging();
            b.AddConfiguration(configuration.GetSection("Logging"));
            b.AddProvider(capture);
            b.AddFilter<CapturedLogs>("Microsoft", LogLevel.Trace);
            b.AddFilter<CapturedLogs>("System", LogLevel.Trace);
            b.AddFilter<CapturedLogs>("Npgsql", LogLevel.Trace);
        });
        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<ILoggerFactory>();
        var application = factory.CreateLogger("Unrolld.Business.Services.GameSystemService");
        Assert.False(application.IsEnabled(LogLevel.Debug));

        // Act
        configuration["Logging:LogLevel:Default"] = "Trace";
        configuration["Logging:LogLevel:Microsoft.AspNetCore"] = "Trace";
        configuration.Reload();
        string[] categories =
        [
            "Microsoft.AspNetCore.Hosting.Diagnostics", "Microsoft.AspNetCore.Server.Kestrel",
            "Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware", "Microsoft.AspNetCore.Mvc.ModelBinding",
            "Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerHandler", "Microsoft.AspNetCore.Identity.UserManager",
            "Microsoft.AspNetCore.DataProtection", "Microsoft.EntityFrameworkCore.Database.Command",
            "Microsoft.EntityFrameworkCore.Update", "Npgsql.Command", "Microsoft.IdentityModel",
            "System.IdentityModel.Tokens.Jwt", "External.Analytics",
        ];
        foreach (var level in Enum.GetValues<LogLevel>().Where(l => l != LogLevel.None))
        {
            foreach (var category in categories)
            {
                var logger = factory.CreateLogger(category);
                Assert.False(logger.IsEnabled(level));
                logger.Log(level, new InvalidOperationException("exception-canary"), "request-canary");
            }
            application.Log(level, "Audited operation complete");
        }

        // Assert
        Assert.Equal(6, capture.Entries.Count);
        Assert.Equal(Enum.GetValues<LogLevel>().Where(l => l != LogLevel.None), capture.Entries.Select(e => e.Level));
        Assert.All(capture.Entries, e => Assert.DoesNotContain("canary", e.AllValues));
    }

    [Fact]
    public void AddSecretSafeLogging_OnNoConfiguredRules_StillBlocksFrameworkLogs()
    {
        // Arrange
        using var capture = new CapturedLogs();
        using var factory = LoggerFactory.Create(b => b.ClearProviders().SetMinimumLevel(LogLevel.Trace)
            .AddProvider(capture).AddSecretSafeLogging());

        // Act
        factory.CreateLogger("Microsoft.AspNetCore.Hosting.Diagnostics").LogCritical("target-canary");
        factory.CreateLogger("Unrolld.Middleware.RequestLoggingMiddleware").LogInformation("Safe completion");

        // Assert
        Assert.Equal("Safe completion", Assert.Single(capture.Entries).Message);
    }

    [Fact]
    public void AddData_OnProductionRegistration_DoesNotEnableSensitiveEfDiagnostics()
    {
        // Arrange
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=logging-tests",
        }).Build();
        var services = new ServiceCollection().AddData(configuration);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        // Act
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<AppDbContext>>();
        var core = options.FindExtension<CoreOptionsExtension>()!;

        // Assert
        Assert.False(core.IsSensitiveDataLoggingEnabled);
        Assert.False(core.DetailedErrorsEnabled);
    }
}
