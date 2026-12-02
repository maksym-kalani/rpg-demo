using Microsoft.Extensions.Options;

namespace Unrolld.Api.Helpers;

public static class SecretSafeLoggingExtensions
{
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
