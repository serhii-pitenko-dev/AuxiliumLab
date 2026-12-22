using System.Globalization;
using AiSandBox.Simulation.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Infrastructure;

/// <summary>Reads the section <c>Series</c>. A value that is not a whole number counts as missing.</summary>
internal sealed partial class SeriesConfiguration(IConfiguration configuration, ILogger<SeriesConfiguration> logger)
    : ISeriesConfiguration
{
    private const string ThreadsKey = "Series:Threads";
    private const string FailedEpisodesLimitKey = "Series:FailedEpisodesLimit";
    private const int DefaultThreads = 12;
    private const int DefaultFailedEpisodesLimit = 10;
    private const int MinFailedEpisodesLimit = 1;

    public int GetThreads() => Read(ThreadsKey, DefaultThreads);

    public int GetFailedEpisodesLimit()
    {
        var limit = Read(FailedEpisodesLimitKey, DefaultFailedEpisodesLimit);
        if (limit >= MinFailedEpisodesLimit)
        {
            return limit;
        }

        LogTooLow(FailedEpisodesLimitKey, limit, MinFailedEpisodesLimit);
        return MinFailedEpisodesLimit;
    }

    private int Read(string key, int defaultValue)
    {
        var text = configuration[key];
        if (string.IsNullOrWhiteSpace(text))
        {
            return defaultValue;
        }

        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            return value;
        }

        LogNotANumber(key, text, defaultValue);
        return defaultValue;
    }

    [LoggerMessage(LogLevel.Warning, "Setting {Key} is {Value}, which is not a whole number; {Used} is used")]
    private partial void LogNotANumber(string key, string value, int used);

    [LoggerMessage(LogLevel.Warning, "Setting {Key} is {Value}, which is too low; {Used} is used")]
    private partial void LogTooLow(string key, int value, int used);
}
