using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Unrolld.Business.Configuration;
using Unrolld.Business.Interfaces;
using Unrolld.Business.Services;

namespace Unrolld.Business;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddBusiness(this IServiceCollection services, IConfiguration configuration, bool includeOperationDetails = false)
    {
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.Configure<OperationLoggingOptions>(options => options.IncludeDetails = includeOperationDetails);
        services.AddScoped<IGameSystemService, GameSystemService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IBansService, BansService>();
        services.AddScoped<IUsersService, UsersService>();
        services.AddScoped<INotificationService, ConsoleNotificationService>();
        return services;
    }
}
