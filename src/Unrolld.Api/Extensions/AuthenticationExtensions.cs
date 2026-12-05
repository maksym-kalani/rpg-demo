using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Unrolld.Api.Auth;
using Unrolld.Business.Configuration;
using Unrolld.Business.Constants;
using Unrolld.Business.Interfaces;

namespace Unrolld.Api.Extensions;

public static class AuthenticationExtensions
{
    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        var jwtSettings = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()!;

        if (!environment.IsDevelopment())
        {
            if (jwtSettings.Key.Length < 32)
                throw new InvalidOperationException(StringConstants.JwtKeyTooShort);
            if (jwtSettings.Key.Contains("dev-key", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(StringConstants.DevJwtKeyInProduction);
        }

        services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtSettings.Issuer,
                    ValidAudience = jwtSettings.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.Zero
                };

                options.EventsType = typeof(ProblemDetailsJwtBearerEvents);
            });

        services.AddScoped<ProblemDetailsJwtBearerEvents>();
        services.AddHttpContextAccessor();
        services.AddScoped<IAuthContext, AuthContext>();

        return services;
    }
}
