using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.EpisodeForms;

namespace AiSandBox.UI.Web.Features.Training.Experiments;

/// <summary>The values of an experiment in words.</summary>
internal static class ExperimentTexts
{
    /// <summary><c>Running, 2 of 3 ended, 1 failed, 1 deleted</c>: ended are those of the variants that are still there.</summary>
    public static string GetStatus(ExperimentStatusDto status)
    {
        List<string> parts = [status.State, $"{status.Ended} of {status.Left} ended"];
        if (status.Failed > 0)
        {
            parts.Add($"{status.Failed} failed");
        }

        if (status.Deleted > 0)
        {
            parts.Add($"{status.Deleted} deleted");
        }

        return string.Join(", ", parts);
    }

    /// <summary>The labels of the settings that vary. Not with commas between them: some labels have one.</summary>
    public static string GetVaryingSettings(IReadOnlyList<string> settings) =>
        string.Join("; ", settings.Select(SettingTexts.GetVaryingLabel));
}
