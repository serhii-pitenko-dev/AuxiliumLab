namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>The variants of an experiment in words, as Host names them in its errors.</summary>
internal static class VariantTexts
{
    /// <summary><c>Variant 2</c>, <c>Variants 2, 3 and 4</c></summary>
    /// <param name="variants">At least one, from 1.</param>
    public static string GetNames(IReadOnlyList<int> variants) =>
        $"{(variants.Count == 1 ? "Variant" : "Variants")} {Join([.. variants.Select(variant => $"{variant}")])}";

    /// <summary><c>1</c>, <c>1, 2 and 3</c></summary>
    public static string Join(IReadOnlyList<string> parts) =>
        parts.Count == 1 ? parts[0] : $"{string.Join(", ", parts.SkipLast(1))} and {parts[^1]}";

    /// <summary>
    /// One text for the errors that the variants have at the same place. An error that all have is one of the common settings, so it
    /// names none. Null: no variant has one.
    /// </summary>
    /// <param name="errors">Of every variant, in their order.</param>
    public static string? Combine(IReadOnlyList<string?> errors)
    {
        var groups = errors.Index().Where(item => item.Item is not null)
            .GroupBy(item => item.Item!, item => item.Index + 1)
            .Select(group => (Text: group.Key, Variants: group.ToList()))
            .ToList();
        return groups.Count == 0 ? null
            : string.Join(' ', groups.Select(group => group.Variants.Count == errors.Count
                ? group.Text
                : $"{GetNames(group.Variants)}: {group.Text}"));
    }
}
