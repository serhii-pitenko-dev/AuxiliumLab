using System.Security.Cryptography;
using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;

namespace AiSandBox.UI.Web.Features.Series.Start;

/// <summary>Series that are put together and started one after another. It is only in the memory of the page.</summary>
public sealed class SeriesBatch
{
    private readonly OptionsDto options;
    private readonly CommandSender commands;
    private readonly Action<BatchRow> changed;
    private readonly List<BatchRow> rows = [];

    /// <param name="options">The defaults of new rows.</param>
    /// <param name="commands">Sends the starts.</param>
    /// <param name="changed">Called when the state of a row has changed while it is sent.</param>
    internal SeriesBatch(OptionsDto options, CommandSender commands, Action<BatchRow> changed)
    {
        this.options = options;
        this.commands = commands;
        this.changed = changed;
        Recording = new RecordingFields(options.Recording);
    }

    internal IReadOnlyList<BatchRow> Rows => rows;

    /// <summary>All rows are sent with <see cref="Seed"/>, so that equal settings give the same maps.</summary>
    internal bool HasSameSeed { get; set; } = true;

    /// <summary>Null until the first Run draws it, unless the user gives it.</summary>
    internal long? Seed { get; set; }

    internal RecordingFields Recording { get; }

    internal bool IsSending { get; private set; }

    internal bool CanRun => !IsSending && rows.Any(row => row.IsOpen);

    /// <summary>Something would be lost that cannot be seen on another page.</summary>
    internal bool AsksBeforeLeaving => IsSending || rows.Any(row => row.State == BatchRowState.NotConfirmed);

    internal void Add(PresetDto? preset)
    {
        var row = new BatchRow(new EpisodeForm(options));
        rows.Add(row);
        if (preset is not null)
        {
            row.Form.StartWith(preset);
        }
    }

    /// <summary>Fills the rows that nobody has touched yet.</summary>
    internal void StartWith(PresetDto preset)
    {
        if (IsSending)
        {
            return;
        }

        foreach (var row in rows.Where(row => row.State == BatchRowState.Edited))
        {
            row.Form.StartWith(preset);
        }
    }

    /// <summary>
    /// Fills the first row of a new batch, and from a series also the seed and the recording. A stage of a training has none of them,
    /// and no number of episodes or threads.
    /// </summary>
    internal void FillWith(EpisodeValues source)
    {
        rows[0].Form.FillWith(source);
        if (source.Series is { } series)
        {
            rows[0].Episodes = series.Episodes;
            rows[0].Threads = series.RequestedThreads;
            HasSameSeed = true;
            Seed = series.Seed;
            Recording.FillWith(series.Recording);
        }
    }

    /// <summary>Adds a new row with the same values after this one.</summary>
    internal void Duplicate(BatchRow row) => rows.Insert(rows.IndexOf(row) + 1, row.Copy());

    internal void Remove(BatchRow row) => rows.Remove(row);

    /// <summary>
    /// Sends the open rows in their order, each as a new start. Ends early after a row that could not be confirmed.
    /// </summary>
    /// <param name="closing">Cancelled: the rows that have not been sent yet are not sent.</param>
    internal async Task RunAsync(CancellationToken closing)
    {
        IsSending = true;
        if (HasSameSeed)
        {
            Seed ??= BitConverter.ToInt64(RandomNumberGenerator.GetBytes(sizeof(long)));
        }

        foreach (var row in rows.Where(row => row.IsOpen).ToArray())
        {
            var series = row.ToDto(HasSameSeed ? Seed : row.Seed, Recording.ToDto());
            await SendAsync(row, new SeriesStart(series));
            if (row.State == BatchRowState.NotConfirmed || closing.IsCancellationRequested)
            {
                break;
            }
        }

        IsSending = false;
    }

    /// <summary>
    /// Sends exactly the same start with the same key again, whatever the fields of the batch have now.
    /// </summary>
    internal async Task TryAgainAsync(BatchRow row)
    {
        IsSending = true;
        await SendAsync(row, row.Start!);
        IsSending = false;
    }

    /// <summary>What the server said about a value of the recording, which all rows were sent with.</summary>
    internal string? GetRecordingRefusal<T>(string field, Func<RecordingSettingsDto, T?> getSent, T? value) =>
        rows.Select(row => row.GetRefusal(
                $"recording.{field}",
                sent => sent.Recording is { } recording ? getSent(recording) : default,
                value))
            .FirstOrDefault(error => error is not null);

    private async Task SendAsync(BatchRow row, SeriesStart start)
    {
        row.BeginSending(start);
        changed(row);
        try
        {
            row.EndSending(await commands.StartSeriesAsync(start));
        }
        catch (ApiException exception)
        {
            row.EndSending(exception);
        }

        changed(row);
    }
}
