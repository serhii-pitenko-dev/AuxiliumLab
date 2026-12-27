using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Shell;

/// <summary>What the rows of a list are, in the words of the dialog and the message of a deletion.</summary>
/// <param name="One">For example <c>training</c>.</param>
/// <param name="Many">For example <c>trainings</c>.</param>
/// <param name="Consequence">What goes with them, or stays.</param>
/// <param name="GetName">Names a row.</param>
public sealed record DeletedKind(string One, string Many, string Consequence, Func<ListedRowDto, string> GetName)
{
    public static readonly DeletedKind Trainings = new(
        "training",
        "trainings",
        "All data and models of a training are deleted with it.",
        row => row.Name ?? $"Training {row.Id}");

    public static readonly DeletedKind Series = new(
        "series",
        "series",
        "All results and recordings of a series are deleted with it.",
        row => $"Series {row.Id}");

    public static readonly DeletedKind Recordings = new(
        "recording",
        "recordings",
        "The series, its results and its figures stay.",
        row => $"Episode {row.Id}");

    /// <summary><c>3 trainings</c></summary>
    public string GetCount(int count) => $"{Format.Count(count)} {(count == 1 ? One : Many)}";
}
