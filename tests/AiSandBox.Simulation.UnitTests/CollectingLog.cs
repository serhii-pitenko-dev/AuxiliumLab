using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Keeps every message with the properties of its scopes.</summary>
internal sealed class CollectingLog(StateWatch watch) : ILoggerProvider, ISupportExternalScope
{
    private readonly ConcurrentQueue<LogEntry> entries = [];
    private IExternalScopeProvider scopes = new LoggerExternalScopeProvider();

    /// <summary>Called on the thread that writes the entry, so it can hold the program back at this place.</summary>
    public Action<LogEntry> OnEntry { get; set; } = _ => { };

    public IReadOnlyList<LogEntry> Entries => [.. entries];

    public IReadOnlyList<LogEntry> Find(LogLevel level, string text) =>
        [.. entries.Where(entry => entry.Level == level && entry.Message.Contains(text, StringComparison.Ordinal))];

    public Task UntilAsync(LogLevel level, string text) =>
        watch.UntilAsync(() => Find(level, text).Count > 0, $"the message '{text}'");

    public ILogger CreateLogger(string categoryName) => new Logger(this);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => scopes = scopeProvider;

    public void Dispose()
    {
    }

    private void Add(LogEntry entry)
    {
        entries.Enqueue(entry);
        watch.Pulse();
        OnEntry(entry);
    }

    internal sealed record LogEntry(
        LogLevel Level,
        string Message,
        Exception? Exception,
        IReadOnlyDictionary<string, object?> Scope);

    private sealed class Logger(CollectingLog log) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => log.scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var scope = new Dictionary<string, object?>();
            log.scopes.ForEachScope(
                (item, properties) =>
                {
                    foreach (var (key, value) in item as IEnumerable<KeyValuePair<string, object?>> ?? [])
                    {
                        properties[key] = value;
                    }
                },
                scope);
            log.Add(new LogEntry(logLevel, formatter(state, exception), exception, scope));
        }
    }
}
