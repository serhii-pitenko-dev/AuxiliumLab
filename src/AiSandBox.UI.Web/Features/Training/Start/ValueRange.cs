namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>A calculated value of several trainings: the lowest and the highest. Both are equal for one training.</summary>
internal readonly record struct ValueRange<T>(T Min, T Max)
    where T : struct, IComparable<T>
{
    public bool IsOne => Min.CompareTo(Max) == 0;

    /// <summary><c>3 to 9</c>, or one text when both would have the same. Below 0 the smaller loss is first: <c>-0.5 to -1</c>.</summary>
    public string ToText(Func<T, string> show)
    {
        var (first, last) = Max.CompareTo(default) <= 0 ? (show(Max), show(Min)) : (show(Min), show(Max));
        return first == last ? first : $"{first} to {last}";
    }
}

internal static class ValueRange
{
    /// <summary>Null when it is not known for one of them: the others are then not the lowest or the highest.</summary>
    public static ValueRange<T>? Of<T>(IEnumerable<T?> values)
        where T : struct, IComparable<T>
    {
        var all = values.ToList();
        return all.Count > 0 && all.TrueForAll(value => value is not null)
            ? new ValueRange<T>(all.Min()!.Value, all.Max()!.Value)
            : null;
    }
}
