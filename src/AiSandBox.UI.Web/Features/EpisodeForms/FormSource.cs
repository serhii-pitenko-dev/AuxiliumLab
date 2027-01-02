using System.Globalization;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>
/// What a new form is filled from, as the address of the page says: a series, a training or an experiment to repeat, or a stage of a
/// training whose models play. The texts of the address can be anything.
/// </summary>
public sealed class FormSource
{
    private const string SeriesKind = "Series";
    private const string TrainingKind = "Training";
    private const string ExperimentKind = "Experiment";

    private FormSource(string kind, string id, string? stage, bool isCopy)
    {
        Address = (kind, id, stage);
        IsCopy = isCopy;
        Id = Parse(id);
        Stage = Parse(stage);
    }

    /// <summary>The same address is the same source: a form is filled only once from it.</summary>
    internal (string Kind, string Id, string? Stage) Address { get; }

    /// <summary>Null when the address has none: then there is nothing to read.</summary>
    internal long? Id { get; }

    /// <inheritdoc cref="Id"/>
    internal long? Stage { get; }

    internal bool IsSeries => Address.Kind == SeriesKind;

    internal bool IsExperiment => Address.Kind == ExperimentKind;

    /// <summary>The form gets all settings, with the seed. Otherwise only those under which a model plays.</summary>
    internal bool IsCopy { get; }

    /// <summary>Neither read nor found to be missing: the form has to wait.</summary>
    internal bool IsPending => Name is null && Problem is null;

    /// <summary>It could not be read until now.</summary>
    internal bool HasFailed { get; private set; }

    /// <summary>What the form was filled from. Null before, and when there is a <see cref="Problem"/>.</summary>
    internal string? Name { get; private set; }

    /// <summary>Of its page. Null when it has none.</summary>
    internal string? Href { get; private set; }

    /// <summary>What the user has to do, because it could not be taken over.</summary>
    internal IReadOnlyList<string> Remarks { get; private set; } = [];

    /// <summary>Why the form has its defaults instead.</summary>
    internal string? Problem { get; private set; }

    /// <summary><c>Series 16</c>, as the address has it.</summary>
    internal string Title => Address.Id is "" ? $"The {Address.Kind.ToLowerInvariant()} of the address" : $"{Address.Kind} {Address.Id}";

    internal static FormSource OfSeries(string id) => new(SeriesKind, id, stage: null, isCopy: true);

    internal static FormSource OfTraining(string id) => new(TrainingKind, id, stage: null, isCopy: true);

    internal static FormSource OfExperiment(string id) => new(ExperimentKind, id, stage: null, isCopy: true);

    /// <param name="id">Of the training. Null: the address has only the stage.</param>
    /// <param name="stage">Its number.</param>
    internal static FormSource OfStage(string? id, string? stage) => new(TrainingKind, id ?? "", stage ?? "", isCopy: false);

    internal void ReportFailure() => HasFailed = true;

    internal void Refuse(string problem) => Problem = problem;

    internal void RefuseAsMissing() => Refuse($"{Title} does not exist, or no longer.");

    internal void Accept(string name, string? href = null) => (Name, Href) = (name, href);

    internal void Describe(IReadOnlyList<string> remarks) => Remarks = remarks;

    private static long? Parse(string? text) =>
        long.TryParse(text, NumberStyles.None, Format.Culture, out var number) && number > 0 ? number : null;
}
