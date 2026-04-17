using Microsoft.Extensions.DependencyInjection;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Services;

namespace RpgDemo.Business;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddBusiness(this IServiceCollection services)
    {
        services.AddScoped<IGameSystemService, GameSystemService>();
        return services;
    }
}