using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Series;
using AiSandBox.UI.Web.Features.Training;
using AiSandBox.UI.Web.Shell;
using Microsoft.AspNetCore.Components;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>
/// The base of a page with forms of episode settings (<see cref="EpisodeSettingsFields"/>): it reads the options, the presets
/// and the trained models. Without the options nothing can be sent; without the others the forms work, unless they are filled from
/// something that exists.
/// </summary>
public abstract class EpisodeFormPage : FilledFormPage
{
    private Poller presetPoller = null!;

    /// <summary>What was read of the source and is not in the form yet.</summary>
    private Func<OptionsDto, EpisodeValues>? values;

    /// <summary>The id of the training whose models play. A text, as <see cref="FilledFormPage.Like"/>.</summary>
    [SupplyParameterFromQuery(Name = Routes.TrainingParameter)]
    public string? TrainingId { get; set; }

    /// <summary>The number of its stage whose conditions the form gets.</summary>
    [SupplyParameterFromQuery(Name = Routes.StageParameter)]
    public string? Stage { get; set; }

    /// <summary>Null until they have been read.</summary>
    private protected OptionsDto? Options { get; private set; }

    private protected PresetList Presets { get; } = new();

    private protected ModelList Models { get; } = new();

    protected override void OnInitialized()
    {
        base.OnInitialized();
        Poll(
            Api.GetOptionsAsync,
            answer =>
            {
                Options = answer;
                Start();
            },
            untilSuccess: true,
            needsDatabase: false);
        presetPoller = Poll(
            token => ReadAsync(Api.GetPresetsAsync, Presets.ReportFailure, token),
            answer =>
            {
                Presets.Show(answer);
                Start();
            },
            untilSuccess: true);
        Poll(token => ReadAsync(Api.GetModelsAsync, Models.ReportFailure, token), Models.Show, untilSuccess: true);
    }

    /// <summary>
    /// Called when the options have been read, and again every time when the presets have been read. Creates the forms and
    /// gives them <see cref="PresetList.Default"/> with <see cref="EpisodeForm.StartWith"/>.
    /// </summary>
    private protected abstract void StartForms(OptionsDto options);

    /// <summary>Fills the first form with the source. Called once for each, right after <see cref="StartForms"/>.</summary>
    private protected abstract void FillForms(EpisodeValues source);

    /// <summary>Removes the forms: <see cref="StartForms"/> will create new ones.</summary>
    private protected abstract void DropForms();

    /// <summary>After a preset was saved or deleted, or when that could not be confirmed.</summary>
    protected void ReadPresetsAgain() => presetPoller.ReadNow();

    private protected override FormSource? FindSource() =>
        Like is not null ? FormSource.OfSeries(Like)
        : TrainingId is not null || Stage is not null ? FormSource.OfStage(TrainingId, Stage)
        : null;

    private protected override async Task<Action> ReadSourceAsync(FormSource source, long id, CancellationToken cancellationToken)
    {
        if (source.IsSeries)
        {
            var series = await ReadSourceAsync(source, token => Api.GetSeriesAsync(id, token), cancellationToken);
            return () => Take(source, series);
        }

        var training = await ReadSourceAsync(source, token => Api.GetTrainingAsync(id, token), cancellationToken);
        return () => Take(source, training);
    }

    private protected override void DropForm()
    {
        values = null;
        DropForms();
    }

    private protected override void Start()
    {
        if (Options is null || Source is { IsPending: true })
        {
            return;
        }

        StartForms(Options);
        if (values is not null)
        {
            var source = values(Options);
            values = null;
            Source!.Describe(source.Remarks);
            FillForms(source);
        }
    }

    private void Take(FormSource source, SeriesDto series)
    {
        if (SeriesTexts.GetReasonNotToRepeat(series) is { } reason)
        {
            source.Refuse($"{source.Title}: {reason}");
            return;
        }

        source.Accept($"series {series.Id}");
        values = _ => EpisodeValues.From(series);
    }

    private void Take(FormSource source, TrainingDto training)
    {
        if (training.Stages.FirstOrDefault(item => item.Number == source.Stage) is not { } stage)
        {
            source.Refuse($"Training {training.Name} has no stage {source.Address.Stage}".TrimEnd() + ".");
            return;
        }

        source.Accept($"training {training.Name}, stage {TrainingTexts.GetStage(stage)}", Routes.GetTraining(training.Id));
        values = options => EpisodeValues.From(training, stage, options);
    }
}
