using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>
/// The base of a page with forms of episode settings (<see cref="EpisodeSettingsFields"/>): it reads the options and the
/// presets. Without the options nothing can be sent; without the presets the forms work.
/// </summary>
public abstract class EpisodeFormPage : PollingComponent
{
    private Poller presetPoller = null!;

    /// <summary>Null until they have been read.</summary>
    private protected OptionsDto? Options { get; private set; }

    private protected PresetList Presets { get; } = new();

    protected override void OnInitialized()
    {
        Poll(
            Api.GetOptionsAsync,
            answer =>
            {
                Options = answer;
                StartForms(answer);
            },
            untilSuccess: true,
            needsDatabase: false);
        presetPoller = Poll(
            ReadPresetsAsync,
            answer =>
            {
                Presets.Show(answer);
                if (Options is not null)
                {
                    StartForms(Options);
                }
            },
            untilSuccess: true);
    }

    /// <summary>
    /// Called when the options have been read, and again every time when the presets have been read. Creates the forms and
    /// gives them <see cref="PresetList.Default"/> with <see cref="EpisodeForm.StartWith"/>.
    /// </summary>
    private protected abstract void StartForms(OptionsDto options);

    /// <summary>After a preset was saved or deleted, or when that could not be confirmed.</summary>
    protected void ReadPresetsAgain() => presetPoller.ReadNow();

    private async Task<IReadOnlyList<PresetDto>> ReadPresetsAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await Api.GetPresetsAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is ApiException or OperationCanceledException)
        {
            // Said at the first failed try (a time limit cancels it): the user does not have to wait for the retries.
            Presets.ReportFailure();
            StateHasChanged();
            throw;
        }
    }
}
