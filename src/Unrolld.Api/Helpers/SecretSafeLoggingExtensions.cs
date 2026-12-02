using Microsoft.Extensions.Options;

namespace Unrolld.Api.Helpers;

public static class SecretSafeLoggingExtensions
{
    public static ILoggingBuilder AddSecretSafeLogging(this ILoggingBuilder logging)
    {
        // Framework request scopes include raw paths. Identity and EF error events can include
        // submitted values even with sensitive-data logging disabled. Only audited application
        // categories may reach providers; use our metadata log instead of those diagnostics.
        logging.Services.PostConfigure<LoggerFilterOptions>(options =>
        {
            var rules = options.Rules.ToArray();
            options.Rules.Clear();
            options.Rules.Add(new LoggerFilterRule(null, null, options.MinLevel,
                (_, category, _) => IsApplicationCategory(category)));
            foreach (var rule in rules)
            {
                // Preserve configured levels and provider precedence, but gate every rule so a
                // provider-specific or reloaded Debug/Trace setting cannot bypass the boundary.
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
