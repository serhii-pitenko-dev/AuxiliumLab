using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// Settings in memory; keys as in <c>Series:Threads</c>. The real builder is in a package that this project does not have.
/// </summary>
internal sealed class TestConfiguration(Dictionary<string, string?> values, string path = "") : IConfigurationSection
{
    public string Key => Path[(Path.LastIndexOf(':') + 1)..];

    public string Path { get; } = path;

    public string? Value
    {
        get => values.GetValueOrDefault(Path);
        set => values[Path] = value;
    }

    public string? this[string key]
    {
        get => values.GetValueOrDefault(FullPath(key));
        set => values[FullPath(key)] = value;
    }

    public IConfigurationSection GetSection(string key) => new TestConfiguration(values, FullPath(key));

    public IEnumerable<IConfigurationSection> GetChildren() => throw new NotSupportedException();

    public IChangeToken GetReloadToken() => throw new NotSupportedException();

    private string FullPath(string key) => Path.Length == 0 ? key : $"{Path}:{key}";
}
