using System.Globalization;
using AiSandBox.Simulation.Application;
using Microsoft.Extensions.Configuration;

namespace AiSandBox.Simulation.Infrastructure;

/// <summary>Reads the section <c>Series</c>. A value that is not a whole number counts as missing.</summary>
internal sealed class SeriesConfiguration(IConfiguration configuration) : ISeriesConfiguration
{
    private const string ThreadsKey = "Series:Threads";
    private const string FailedEpisodesLimitKey = "Series:FailedEpisodesLimit";
    private const int DefaultThreads = 12;
    private const int DefaultFailedEpisodesLimit = 10;
    private const int MinFailedEpisodesLimit = 1;

    public SeriesSetting GetThreads() => Read(ThreadsKey, DefaultThreads);

    public SeriesSetting GetFailedEpisodesLimit()
    {
        var limit = Read(FailedEpisodesLimitKey, DefaultFailedEpisodesLimit);
        return limit.Used >= MinFailedEpisodesLimit
            ? limit
            : new SeriesSetting(FailedEpisodesLimitKey, MinFailedEpisodesLimit, TooLow: limit.Used);
    }

    private SeriesSetting Read(string key, int defaultValue)
    {
        var text = configuration[key];
        if (string.IsNullOrWhiteSpace(text))
        {
            return new SeriesSetting(key, defaultValue);
        }

        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? new SeriesSetting(key, value)
            : new SeriesSetting(key, defaultValue, NotANumber: text);
    }
}
