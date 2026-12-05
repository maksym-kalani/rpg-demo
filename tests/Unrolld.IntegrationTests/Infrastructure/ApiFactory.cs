using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Unrolld.IntegrationTests.Infrastructure;

internal sealed class ApiFactory(string connectionString, string keyDirectory) : WebApplicationFactory<Program>
{
    /// <inheritdoc />
    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["environment"] = "Production",
                ["urls"] = "http://127.0.0.1:0",
                ["ConnectionStrings:DefaultConnection"] = connectionString,
                ["Jwt:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)),
                ["Jwt:Issuer"] = Guid.NewGuid().ToString("N"),
                ["Jwt:Audience"] = Guid.NewGuid().ToString("N")
            }));
        var host = builder.Build();
        try
        {
            host.Start();
            return host;
        }
        catch (Exception startupException)
        {
            try
            {
                host.Dispose();
            }
            catch (Exception cleanupException)
            {
                throw new AggregateException("API startup and cleanup failed.",
                    startupException, cleanupException);
            }

            throw;
        }
    }

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services => services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(keyDirectory))
            .SetApplicationName(Guid.NewGuid().ToString("N")));
    }
}
