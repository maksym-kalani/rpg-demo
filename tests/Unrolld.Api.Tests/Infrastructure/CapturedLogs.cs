using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Unrolld.Api.Tests.Infrastructure;

public sealed class CapturedLogs : ILoggerProvider, ISupportExternalScope
{
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();
    public ConcurrentQueue<Entry> Entries { get; } = new();

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new CaptureLogger(this, categoryName);
    /// <inheritdoc />
    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;
    /// <inheritdoc />
    public void Dispose() { }

    public sealed record Entry(string Category, LogLevel Level, string Message,
        KeyValuePair<string, object?>[] State, Exception? Exception, string[] Scopes)
    {
        public string AllValues => string.Join("\n", new[] { Message, Exception?.ToString() }
            .Concat(State.Select(p => p.Value?.ToString())).Concat(Scopes));
    }

    private sealed class CaptureLogger(CapturedLogs owner, string category) : ILogger
    {
        /// <inheritdoc />
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => owner._scopes.Push(state);
        /// <inheritdoc />
        public bool IsEnabled(LogLevel logLevel) => true;
        /// <inheritdoc />
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var scopes = new List<string>();
            owner._scopes.ForEachScope((scope, values) =>
            {
                values.Add(scope?.ToString() ?? "");
                if (scope is IEnumerable<KeyValuePair<string, object?>> fields)
                    values.AddRange(fields.Select(p => $"{p.Key}={p.Value}"));
            }, scopes);
            owner.Entries.Enqueue(new Entry(category, logLevel, formatter(state, exception),
                state is IEnumerable<KeyValuePair<string, object?>> fields ? fields.ToArray() : [], exception, scopes.ToArray()));
        }
    }
}
