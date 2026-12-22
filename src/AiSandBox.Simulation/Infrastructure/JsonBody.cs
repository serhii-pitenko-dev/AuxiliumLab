using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal static class JsonBody
{
    /// <summary>
    /// By reference and without a copy: a body never changes after it was created, and it can have many megabytes.
    /// </summary>
    private static readonly ValueComparer<byte[]> SameArray = new(
        (left, right) => ReferenceEquals(left, right),
        bytes => RuntimeHelpers.GetHashCode(bytes),
        bytes => bytes);

    /// <summary>
    /// Maps JSON in UTF-8 to a column <c>jsonb</c>. Converted to a string, because the provider saves and loads a string
    /// in such a column as it is.
    /// </summary>
    public static PropertyBuilder<byte[]> IsJsonBody(this PropertyBuilder<byte[]> property) => property
        .HasColumnName("body")
        .HasColumnType("jsonb")
        .HasConversion(bytes => Encoding.UTF8.GetString(bytes), text => Encoding.UTF8.GetBytes(text), SameArray);
}
