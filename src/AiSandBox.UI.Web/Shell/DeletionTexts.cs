using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Shell;

/// <summary>The dialog before a deletion of several rows and the message after it, in words.</summary>
internal static class DeletionTexts
{
    private const int MaxNamed = 10;

    /// <summary>The first 10 names, then <c>and 2 more</c>.</summary>
    public static IReadOnlyList<string> GetNames(DeletedKind kind, IReadOnlyList<ListedRowDto> rows)
    {
        var names = rows.Take(MaxNamed).Select(kind.GetName);
        return rows.Count > MaxNamed ? [.. names, $"and {Format.Count(rows.Count - MaxNamed)} more"] : [.. names];
    }

    /// <summary>Every row that has not ended, with its state. Null when all have.</summary>
    public static string? GetUnfinished(DeletedKind kind, IReadOnlyList<ListedRowDto> rows)
    {
        string[] names = [.. rows.Where(row => !row.IsFinished()).Select(row => $"{kind.GetName(row)} ({row.State})")];
        return names.Length == 0
            ? null
            : $"Not finished: {string.Join(", ", names)}. A running one is ended first.";
    }

    /// <summary><c>2 of 3 trainings are deleted. Mine: The model is still used ... Used by: preset Big.</c></summary>
    public static string GetResult(DeletedKind kind, DeletionResult result)
    {
        var are = result.Deleted == 1 ? "is" : "are";
        if (result.Deleted == result.Total)
        {
            return $"{kind.GetCount(result.Total)} {are} deleted.";
        }

        List<string> sentences = [$"{Format.Count(result.Deleted)} of {kind.GetCount(result.Total)} {are} deleted."];
        sentences.AddRange(result.Refused
            .GroupBy(item => ErrorTexts.Get(item.Exception), item => item.Row)
            .Select(group => $"{string.Join(", ", group.Select(kind.GetName))}: {group.Key}"));
        if (result.Lost is { } lost)
        {
            sentences.Add($"It is not known whether {kind.GetName(lost.Row)} is deleted: the server or the database was lost.");
        }

        if (result.NotTried > 0)
        {
            sentences.Add(
                (result.Lost is null ? "The list was left, so " : "")
                + $"{Format.Count(result.NotTried)} {(result.NotTried == 1 ? "was" : "were")} not tried.");
        }

        return string.Join(' ', sentences);
    }
}
