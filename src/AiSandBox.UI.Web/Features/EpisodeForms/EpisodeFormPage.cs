using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;
using Microsoft.AspNetCore.Components;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>
/// The base of a page with forms of episode settings (<see cref="EpisodeSettingsFields"/>): it reads the options, the presets
/// and the trained models. Without the options nothing can be sent; without the others the forms work.
/// </summary>
public abstract class EpisodeFormPage : PollingComponent
{
    private Poller presetPoller = null!;

    /// <summary>The model of the address was chosen in the form, or it cannot be.</summary>
    private bool isModelDone;

    /// <summary>The trained model that the page is opened with, if any.</summary>
    [SupplyParameterFromQuery(Name = Routes.ModelParameter)]
    public long? Model { get; set; }

    /// <summary>Null until they have been read.</summary>
    private protected OptionsDto? Options { get; private set; }

    private protected PresetList Presets { get; } = new();

    private protected ModelList Models { get; } = new();

    protected override void OnInitialized()
    {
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
        Poll(
            token => ReadAsync(Api.GetModelsAsync, Models.ReportFailure, token),
            answer =>
            {
                Models.Show(answer);
                Start();
            },
            untilSuccess: true);
    }

    /// <summary>
    /// Called when the options have been read, and again every time when the presets have been read. Creates the forms and
    /// gives them <see cref="PresetList.Default"/> with <see cref="EpisodeForm.StartWith"/>.
    /// </summary>
    private protected abstract void StartForms(OptionsDto options);

    /// <summary>Chooses a model in the first form. Called once, after <see cref="StartForms"/> has got the presets.</summary>
    private protected abstract void ChooseModel(BrainChoice model);

    /// <summary>After a preset was saved or deleted, or when that could not be confirmed.</summary>
    protected void ReadPresetsAgain() => presetPoller.ReadNow();

    /// <summary>With what is there until now; the answers come in any order.</summary>
    private void Start()
    {
        if (Options is null)
        {
            return;
        }

        StartForms(Options);
        // The model comes after the default preset, which fills only a form that nobody has changed.
        if (Model is not { } id || isModelDone || !Presets.IsAvailable || !Models.IsAvailable)
        {
            return;
        }

        isModelDone = true;
        if (Models.Find(id) is null)
        {
            Notifications.Warning($"Model {id} cannot be chosen, or no longer.");
        }
        else
        {
            ChooseModel(BrainChoice.Of(id));
        }
    }

    private async Task<T> ReadAsync<T>(
        Func<CancellationToken, Task<T>> read, Action reportFailure, CancellationToken cancellationToken)
    {
        try
        {
            return await read(cancellationToken);
        }
        catch (Exception exception) when (exception is ApiException or OperationCanceledException)
        {
            // Said at the first failed try (a time limit cancels it): the user does not have to wait for the retries.
            reportFailure();
            StateHasChanged();
            throw;
        }
    }
}
