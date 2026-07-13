using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Configuration;
using RpgDemo.Business.Services;

namespace RpgDemo.Business;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddBusiness(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.AddScoped<IGameSystemService, GameSystemService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IBansService, BansService>();
        services.AddScoped<IUsersService, UsersService>();
        services.AddScoped<INotificationService, ConsoleNotificationService>();
        return services;
    }
}