using Microsoft.AspNetCore.HttpLogging;
using Microsoft.Extensions.Options;

namespace Unrolld.Api.Helpers;

public static class SecretSafeLoggingExtensions
{
    public static void AddApplicationLogging(this WebApplicationBuilder builder)
    {
        if (builder.Environment.IsProduction())
        {
            builder.Logging.AddSecretSafeLogging();
            return;
        }

        builder.Services.AddHttpLogging(options =>
        {
            options.LoggingFields = HttpLoggingFields.RequestPath | HttpLoggingFields.RequestHeaders
                | HttpLoggingFields.ResponseHeaders;
            options.CombineLogs = true;
        });
    }

    public static ILoggingBuilder AddSecretSafeLogging(this ILoggingBuilder logging)
    {
        logging.Services.PostConfigure<LoggerFilterOptions>(options =>
        {
            var rules = options.Rules.ToArray();
            options.Rules.Clear();
            options.Rules.Add(new LoggerFilterRule(null, null, options.MinLevel,
                (_, category, _) => IsApplicationCategory(category)));
            foreach (var rule in rules)
            {
                options.Rules.Add(new LoggerFilterRule(rule.ProviderName, rule.CategoryName, rule.LogLevel,
                    (provider, category, level) => IsApplicationCategory(category)
                        && (rule.Filter?.Invoke(provider, category, level) ?? true)));
            }
        });
        return logging;
    }

    private static bool IsApplicationCategory(string? category)
        => category?.StartsWith("Unrolld.", StringComparison.Ordinal) == true;
}
