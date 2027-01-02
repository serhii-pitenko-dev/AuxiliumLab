namespace AiSandBox.SharedKernel;

public static class ErrorCodes
{
    /// <summary>Any failure that is not an <see cref="AppException"/>.</summary>
    public const string Unexpected = "Unexpected";

    /// <summary>A setting of an episode, or its ready initial state, is not valid.</summary>
    public const string InvalidEpisodeSetup = "InvalidEpisodeSetup";

    /// <summary>The decisions of a step are not exactly one known action for each actor that was asked.</summary>
    public const string InvalidDecision = "InvalidDecision";

    /// <summary>A value of a request is missing, cannot be read or is outside its limits.</summary>
    public const string ValidationFailed = "ValidationFailed";

    /// <summary>There is no series with the given id.</summary>
    public const string SeriesNotFound = "SeriesNotFound";

    /// <summary>The state of the series does not allow the command.</summary>
    public const string SeriesStateConflict = "SeriesStateConflict";

    /// <summary>The series has no recording of the given episode.</summary>
    public const string RecordingNotFound = "RecordingNotFound";

    /// <summary>The recording has fewer steps than the given one.</summary>
    public const string RecordingStepNotFound = "RecordingStepNotFound";

    /// <summary>The saved data of a recording or of a ready map cannot be read.</summary>
    public const string RecordingUnreadable = "RecordingUnreadable";

    /// <summary>There is no preset with the given id.</summary>
    public const string PresetNotFound = "PresetNotFound";

    /// <summary>Another preset has the name, ignoring case.</summary>
    public const string PresetNameTaken = "PresetNameTaken";

    /// <summary>There are already as many presets as there can be.</summary>
    public const string PresetLimitReached = "PresetLimitReached";

    /// <summary>The last preset cannot be deleted.</summary>
    public const string LastPreset = "LastPreset";

    /// <summary>There is no live run with the given id, or not any more.</summary>
    public const string LiveRunNotFound = "LiveRunNotFound";

    /// <summary>The state of the live run does not allow the command, or another one is running.</summary>
    public const string LiveRunStateConflict = "LiveRunStateConflict";

    /// <summary>The live run has not played the given step, or not yet.</summary>
    public const string StepNotPlayed = "StepNotPlayed";

    /// <summary>The trainer cannot be reached or is busy with another training.</summary>
    public const string TrainerNotAvailable = "TrainerNotAvailable";

    /// <summary>The trainer has reported an error, or the exchange with it has failed.</summary>
    public const string TrainerFailed = "TrainerFailed";

    /// <summary>There is no training with the given id.</summary>
    public const string TrainingNotFound = "TrainingNotFound";

    /// <summary>Another training has the name, ignoring case.</summary>
    public const string TrainingNameTaken = "TrainingNameTaken";

    /// <summary>There is no experiment with the given id.</summary>
    public const string ExperimentNotFound = "ExperimentNotFound";

    /// <summary>Another experiment has the name, or a training has the name of one of its trainings, ignoring case.</summary>
    public const string ExperimentNameTaken = "ExperimentNameTaken";

    /// <summary>Models of the experiment are used, so nothing of it was deleted.</summary>
    public const string ExperimentInUse = "ExperimentInUse";

    /// <summary>The experiment was deleted except for the training that had run: its model is used by now.</summary>
    public const string ExperimentPartlyDeleted = "ExperimentPartlyDeleted";

    /// <summary>A preset or a series that has not ended uses the model, so its training cannot be deleted.</summary>
    public const string ModelInUse = "ModelInUse";

    /// <summary>The live run cannot be saved any more, because its model is deleted.</summary>
    public const string ModelDeleted = "ModelDeleted";

    /// <summary>The file of a trained model is damaged or does not fit.</summary>
    public const string ModelUnreadable = "ModelUnreadable";

    /// <summary>The database cannot be used now; nothing was changed.</summary>
    public const string DatabaseNotReady = "DatabaseNotReady";

    /// <summary>The database was lost while a change was being saved; whether it was saved is unknown.</summary>
    public const string DatabaseLost = "DatabaseLost";
}
