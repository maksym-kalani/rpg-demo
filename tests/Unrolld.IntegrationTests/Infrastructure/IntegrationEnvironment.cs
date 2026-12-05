using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Unrolld.Business.Models.Auth;
using Unrolld.Data;
using Unrolld.Data.Entities;

namespace Unrolld.IntegrationTests.Infrastructure;

internal sealed class IntegrationEnvironment : IAsyncDisposable
{
    private readonly string _databaseName = $"test_{Guid.NewGuid():N}";
    private ApiFactory? _factory;
    private PostgresRun? _postgres;
    private string? _keyDirectory;

    public async Task InitializeAsync()
    {
        _postgres = PostgresRun.Current;
        try
        {
            await _postgres.CreateDatabaseAsync(_databaseName);
            _keyDirectory = Path.Combine(_postgres.RootDirectory, _databaseName);
            Directory.CreateDirectory(_keyDirectory);
            _factory = new ApiFactory(_postgres.ConnectionString(_databaseName), _keyDirectory);
            _factory.UseKestrel(0);
            _factory.StartServer();
        }
        catch (Exception initializationException)
        {
            _postgres.PreserveDiagnostics = true;
            try
            {
                await DisposeAsync();
            }
            catch (Exception cleanupException)
            {
                throw new AggregateException("Test setup and cleanup failed.",
                    initializationException, cleanupException);
            }

            throw;
        }
    }

    public AppDbContext CreateDbContext() => PostgresRun.CreateDbContext(
        (_postgres ?? throw new InvalidOperationException("The test environment is not initialized."))
        .ConnectionString(_databaseName));

    public HttpClient CreateClient()
    {
        var factory = _factory ?? throw new InvalidOperationException("The API is not initialized.");
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = factory.ClientOptions.BaseAddress,
            AllowAutoRedirect = false,
            HandleCookies = false
        });
        client.Timeout = TimeSpan.FromSeconds(30);
        return client;
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string role)
    {
        var factory = _factory ?? throw new InvalidOperationException("The API is not initialized.");
        string userName = $"actor_{Guid.NewGuid():N}";
        string password = $"Aa1!{Convert.ToHexString(RandomNumberGenerator.GetBytes(24))}";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser { UserName = userName, Email = $"{userName}@example.test" };
            RequireIdentitySuccess(await manager.CreateAsync(user, password), "create actor");
            RequireIdentitySuccess(await manager.AddToRoleAsync(user, role), "assign actor role");
        }

        using var loginClient = CreateClient();
        using var response = await loginClient.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            UserName = userName,
            Password = password
        });
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new InvalidOperationException($"Actor login failed with HTTP {(int)response.StatusCode}.");
        }

        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        if (string.IsNullOrWhiteSpace(auth?.AccessToken))
        {
            throw new InvalidOperationException("Actor login did not return an access token.");
        }

        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        List<Exception> failures = [];
        var factory = _factory;
        _factory = null;
        var postgres = _postgres;
        try
        {
            if (factory is not null)
            {
                await factory.DisposeAsync();
            }
        }
        catch (Exception exception)
        {
            failures.Add(exception);
        }

        try
        {
            if (postgres is not null)
            {
                await postgres.DropDatabaseAsync(_databaseName);
                _postgres = null;
            }
        }
        catch (Exception exception)
        {
            failures.Add(exception);
        }

        try
        {
            if (_keyDirectory is not null && Directory.Exists(_keyDirectory))
            {
                Directory.Delete(_keyDirectory, recursive: true);
                _keyDirectory = null;
            }
        }
        catch (Exception exception)
        {
            failures.Add(exception);
        }

        if (failures.Count > 0)
        {
            if (postgres is not null)
            {
                postgres.PreserveDiagnostics = true;
            }

            throw new AggregateException("Test environment cleanup failed.", failures);
        }
    }

    private static void RequireIdentitySuccess(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not {operation}: {string.Join(", ", result.Errors.Select(error => error.Code))}.");
        }
    }
}
