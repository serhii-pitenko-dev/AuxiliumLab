using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal static class JsonBody
{
    /// <summary>
    /// Maps JSON in UTF-8 to a column <c>jsonb</c>. Converted to a string, because the provider saves and loads a string
    /// in such a column as it is.
    /// </summary>
    public static PropertyBuilder<byte[]> IsJsonBody(this PropertyBuilder<byte[]> property) => property
        .HasColumnName("body")
        .HasColumnType("jsonb")
        .HasConversion(bytes => Encoding.UTF8.GetString(bytes), text => Encoding.UTF8.GetBytes(text));
}
