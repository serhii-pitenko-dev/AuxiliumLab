using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;

namespace AiSandBox.UI.Web.Features.Series.Start;

internal enum BatchRowState
{
    /// <summary>Not sent since it was added, or since its refusal was dropped.</summary>
    Edited,

    Sending,

    /// <summary>It is a series now. Locked.</summary>
    Started,

    /// <summary>No series was created. It can be corrected and sent again.</summary>
    Refused,

    /// <summary>It is not known whether a series was created. Locked: only the same start can be sent again.</summary>
    NotConfirmed,
}

/// <summary>A row of <see cref="SeriesBatch"/>: one series that is started or will be.</summary>
public sealed class BatchRow
{
    private const int DefaultEpisodes = 100;

    internal BatchRow(EpisodeForm form) => Form = form;

    internal EpisodeForm Form { get; }

    internal int? Episodes { get; set; } = DefaultEpisodes;

    /// <summary>Null: the number of appsettings.json.</summary>
    internal int? Threads { get; set; }

    /// <summary>Of this row alone; not used when all rows have the same seed. Null: Host draws it.</summary>
    internal long? Seed { get; set; }

    internal BatchRowState State { get; private set; }

    /// <summary>What was sent last, with its key.</summary>
    internal SeriesStart? Start { get; private set; }

    /// <summary>Only of a started row.</summary>
    internal SeriesStartedDto? Started { get; private set; }

    /// <summary>Why the row is refused or not confirmed.</summary>
    internal ApiException? Failure { get; private set; }

    /// <summary>Can be changed, and is sent by the next Run.</summary>
    internal bool IsOpen => State is BatchRowState.Edited or BatchRowState.Refused;

    /// <summary>A new row with the same values.</summary>
    internal BatchRow Copy() => new(Form.Copy()) { Episodes = Episodes, Threads = Threads, Seed = Seed };

    internal StartSeriesDto ToDto(long? seed, RecordingSettingsDto? recording) => new()
    {
        Episodes = Episodes,
        Width = Form.Settings.Width,
        Height = Form.Settings.Height,
        BlockSharePercent = Form.Settings.BlockSharePercent,
        MaxTurns = Form.Settings.MaxTurns,
        ActorSpeed = Form.Settings.ActorSpeed,
        VisionRadius = Form.Settings.VisionRadius,
        Brain = Form.Settings.Brain,
        ModelId = Form.Settings.ModelId,
        Enemies = Form.Settings.ToEnemies(),
        Seed = seed,
        Threads = Threads,
        Recording = recording,
    };

    /// <summary>The refused values can be sent again: the last word is with the server.</summary>
    internal void DropRefusal()
    {
        Form.Refusal = null;
        if (State == BatchRowState.Refused)
        {
            State = BatchRowState.Edited;
            Failure = null;
        }
    }

    /// <param name="start">The same object again repeats a start whose outcome is not known.</param>
    internal void BeginSending(SeriesStart start)
    {
        State = BatchRowState.Sending;
        Start = start;
        Failure = null;
    }

    internal void EndSending(SeriesStartedDto started)
    {
        State = BatchRowState.Started;
        Started = started;
    }

    internal void EndSending(ApiException failure)
    {
        Failure = failure;
        if (failure.IsUnconfirmed)
        {
            State = BatchRowState.NotConfirmed;
            return;
        }

        State = BatchRowState.Refused;
        Form.Refusal = new Refusal(Start!.Series, failure);
    }

    /// <inheritdoc cref="Refusal.GetError"/>
    internal string? GetRefusal<T>(string field, Func<StartSeriesDto, T> getSent, T value) =>
        Form.Refusal?.GetError(field, getSent, value);
}
