using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Unrolld.Data;

namespace Unrolld.Business.Tests;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly string _directory = Path.Join(Path.GetTempPath(), $"unrolld-pg-{Guid.NewGuid():N}");

    public AppDbContext CreateContext(DbCommandInterceptor? interceptor = null)
    {
        var connection = new NpgsqlConnectionStringBuilder
        {
            Host = _directory,
            Database = "postgres",
            Username = Environment.UserName,
            Pooling = false,
        };
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection.ConnectionString);
        if (interceptor is not null)
            options.AddInterceptors(interceptor);
        return new AppDbContext(options.Options);
    }

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_directory);
        try
        {
            await RunAsync("initdb", "-D", Path.Join(_directory, "data"), "--auth-local=trust",
                "--auth-host=reject", "--encoding=UTF8", "--locale=en_US.utf8");
            await RunAsync("pg_ctl", "-D", Path.Join(_directory, "data"), "-l", Path.Join(_directory, "postgres.log"),
                "-o", $"-c listen_addresses='' -c unix_socket_directories='{_directory}' -c unix_socket_permissions=0700",
                "-w", "-t", "15", "start");
            await using var context = CreateContext();
            await context.Database.EnsureCreatedAsync();
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (File.Exists(Path.Join(_directory, "data", "postmaster.pid")))
            await RunAsync("pg_ctl", "-D", Path.Join(_directory, "data"), "-m", "immediate", "-w", "-t", "15", "stop");
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, true);
    }

    private static async Task RunAsync(string executable, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Could not start {executable}.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(true);
            await process.WaitForExitAsync();
            throw;
        }
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"{executable} failed ({process.ExitCode}): {await output}{await error}");
    }
}
