using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Unrolld.Business.Interfaces;
using Unrolld.Data;

namespace Unrolld.Api.Tests.Infrastructure;

public sealed class PostgresHttpFixture : IAsyncDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "ur-" + Guid.NewGuid().ToString("N")[..12]);
    private readonly string _signingKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(48));
    private ApplicationFactory? _factory;
    private bool _started;

    public HttpClient Client { get; private set; } = null!;
    public TestNotificationTransport Notifications { get; } = new();
    public CommitFaultInterceptor CommitFaults { get; } = new();
    public FixtureClock Clock { get; } = new();
    public string DirectoryPath => _directory;

    public static async Task<PostgresHttpFixture> StartAsync()
    {
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException("The isolated PostgreSQL fixture requires the Linux project devenv shell.");
        var fixture = new PostgresHttpFixture();
        try
        {
            Directory.CreateDirectory(fixture._directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            await RunPostgresAsync("initdb", "-D", fixture.DataPath, "--no-locale", "--encoding=UTF8", "--auth=trust", "--username=fixture");
            await RunPostgresAsync("pg_ctl", "-D", fixture.DataPath, "-l", Path.Combine(fixture._directory, "postgres.log"),
                "-o", $"-h '' -k {fixture._directory} -F", "-w", "-t", "20", "start");
            fixture._started = true;
            fixture.StartHost();
            return fixture;
        }
        catch
        {
            await fixture.DisposeAsync();
            throw;
        }
    }

    public AsyncServiceScope CreateScope() => _factory!.Services.CreateAsyncScope();

    public async Task RestartAsync()
    {
        Client.Dispose();
        await _factory!.DisposeAsync();
        StartHost();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        try
        {
            Client?.Dispose();
            if (_factory is not null)
                await _factory.DisposeAsync();
        }
        finally
        {
            if (_started || File.Exists(Path.Combine(DataPath, "postmaster.pid")))
            {
                await RunPostgresAsync("pg_ctl", "-D", DataPath, "-m", "immediate", "-w", "-t", "20", "stop");
                _started = false;
            }
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, true);
        }
    }

    private string DataPath => Path.Combine(_directory, "data");

    private void StartHost()
    {
        _factory = new ApplicationFactory(this);
        Client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Client.Timeout = TimeSpan.FromSeconds(20);
    }

    private static async Task RunPostgresAsync(string executable, params string[] arguments)
    {
        var info = new ProcessStartInfo(executable) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new InvalidOperationException($"Cannot start {executable}; use the project devenv shell.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch
        {
            process.Kill(true);
            await process.WaitForExitAsync();
            throw;
        }
        await Task.WhenAll(output, error);
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"{executable} failed with exit {process.ExitCode}; PostgreSQL 16 and an unprivileged user are required.");
    }

    private sealed class ApplicationFactory(PostgresHttpFixture fixture) : WebApplicationFactory<Program>
    {
        /// <inheritdoc />
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = $"Host={fixture._directory};Database=postgres;Username=fixture;Pooling=false;Timeout=10",
                ["Jwt:Key"] = fixture._signingKey,
                ["Jwt:Issuer"] = "isolated-fixture",
                ["Jwt:Audience"] = "isolated-fixture"
            }));
            return base.CreateHost(builder);
        }

        /// <inheritdoc />
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<INotificationService>();
                services.AddSingleton<INotificationService>(fixture.Notifications);
                services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(fixture._directory, "keys")))
                    .SetApplicationName("Unrolld.IsolatedTests");
                services.Configure<LoggerFilterOptions>(options => options.MinLevel = LogLevel.None);
                services.AddDbContext<AppDbContext>(options => options.AddInterceptors(fixture.CommitFaults));
            });
        }
    }
}
