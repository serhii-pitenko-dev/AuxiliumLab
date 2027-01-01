using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Shell;

/// <summary>The one table of error codes in words, for the whole UI.</summary>
internal static class ErrorTexts
{
    /// <summary>For a code that this UI does not know.</summary>
    public const string Unknown = "The request failed. The details are in the log of Host.";

    /// <summary>
    /// For the start of a series whose outcome is not known. Other than after the other commands, trying again is safe: the
    /// start has a key.
    /// </summary>
    public const string UnconfirmedStart =
        "Could not confirm whether the series was created. "
        + "It is safe to press Try again in its row: that never makes a second series.";

    /// <summary>The same for the start of a training.</summary>
    public const string UnconfirmedTrainingStart =
        "Could not confirm whether the training was created. "
        + "It is safe to press Try again on the page: that never makes a second training.";

    /// <summary>The same for the start of an experiment.</summary>
    public const string UnconfirmedExperimentStart =
        "Could not confirm whether the experiment was created. "
        + "It is safe to press Try again on the page: that never makes a second experiment.";

    /// <summary>The text of the code, with everything that the answer names: what uses a model, or the name that is taken.</summary>
    public static string Get(ApiException exception)
    {
        if (exception.TakenExperimentName is { } taken)
        {
            return $"{(taken.IsOfTraining ? "A training" : "Another experiment")} has the name {taken.Name} already.";
        }

        var users = GetUsers(exception.SeriesIds, exception.PresetNames, exception.TrainingNames);
        string[] sentences =
        [
            Get(exception.Code),
            .. users is "" ? Array.Empty<string>() : [$"Used by: {users}."],
            .. exception.Variants.Select(variant =>
                $"{variant.Name} is used by: {GetUsers(variant.SeriesIds, variant.PresetNames, variant.TrainingNames)}."),
        ];
        return string.Join(' ', sentences);
    }

    public static string Get(string code) => code switch
    {
        ErrorCodes.Unexpected => "Something unexpected went wrong. The details are in the log of Host.",
        ErrorCodes.InvalidEpisodeSetup => "An episode cannot be set up with these settings or this map.",
        ErrorCodes.InvalidDecision => "The brain gave a decision that is not valid.",
        ErrorCodes.ValidationFailed => "A value is missing, cannot be read or is outside its limits.",
        ErrorCodes.SeriesNotFound => "The series does not exist, or no longer.",
        ErrorCodes.SeriesStateConflict => "The state of the series does not allow this.",
        ErrorCodes.RecordingNotFound => "The recording does not exist, or no longer.",
        ErrorCodes.RecordingStepNotFound => "The recording does not have this step.",
        ErrorCodes.RecordingUnreadable => "The saved recording or map cannot be read. The details are in the log of Host.",
        ErrorCodes.PresetNotFound => "The preset does not exist, or no longer.",
        ErrorCodes.PresetNameTaken => "Another preset has this name already.",
        ErrorCodes.PresetLimitReached => "There are already as many presets as there can be. Delete one first.",
        ErrorCodes.LastPreset => "The last preset cannot be deleted.",
        ErrorCodes.LiveRunNotFound =>
            "The live run is gone: it was cancelled, replaced, not read for a while, or Host was restarted.",
        ErrorCodes.LiveRunStateConflict => "The state of the live run does not allow this, or another one is running.",
        ErrorCodes.StepNotPlayed => "The live run has not played this step.",
        ErrorCodes.TrainerNotAvailable => "The trainer cannot be reached, or it is busy.",
        ErrorCodes.TrainerFailed => "The trainer has failed.",
        ErrorCodes.TrainingNotFound => "The training does not exist, or no longer.",
        ErrorCodes.TrainingNameTaken => "Another training has this name already.",
        ErrorCodes.ExperimentNotFound => "The experiment does not exist, or no longer.",
        ErrorCodes.ExperimentNameTaken =>
            "Another experiment has this name already, or a training has the name of one of the variants.",
        ErrorCodes.ExperimentInUse =>
            "Models of the experiment are still used by a preset, or by a series or training that has not ended. Nothing was deleted.",
        ErrorCodes.ExperimentPartlyDeleted =>
            "One variant is left: it ended by itself, and its model was taken into use before it could be deleted.",
        ErrorCodes.ModelInUse => "The model is still used by a preset, or by a series or training that has not ended.",
        ErrorCodes.ModelDeleted => "The model of the live run is deleted, so it cannot be saved any more.",
        ErrorCodes.ModelUnreadable => "The model is damaged or does not fit.",
        ErrorCodes.DatabaseNotReady => "The database cannot be used now. Nothing changed.",
        ErrorCodes.DatabaseLost =>
            "Could not confirm whether it was done: the database was lost meanwhile. Check before you try again.",
        ApiException.NoAnswer =>
            "Could not confirm whether it was done: the server did not answer. Check before you try again.",
        _ => Unknown,
    };

    /// <summary><c>series 16; presets Mine, Big; training Next</c>. Empty when there are none.</summary>
    private static string GetUsers(
        IReadOnlyList<long> seriesIds, IReadOnlyList<string> presetNames, IReadOnlyList<string> trainingNames)
    {
        string?[] users =
        [
            seriesIds.Count == 0 ? null : $"series {string.Join(", ", seriesIds)}",
            GetNamed("preset", presetNames),
            GetNamed("training", trainingNames),
        ];
        return string.Join("; ", users.OfType<string>());
    }

    /// <summary><c>presets Mine, Big</c></summary>
    private static string? GetNamed(string what, IReadOnlyList<string> names) => names.Count switch
    {
        0 => null,
        1 => $"{what} {names[0]}",
        _ => $"{what}s {string.Join(", ", names)}",
    };
}
