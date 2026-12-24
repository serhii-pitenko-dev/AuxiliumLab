using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>The rules of a name that the user gives to something saved.</summary>
internal static class UserGivenName
{
    /// <param name="name">Checked as it is, not changed.</param>
    /// <param name="setting">Of the exception, see <see cref="InvalidEpisodeSetupException.Setting"/>.</param>
    /// <param name="owner">What has the name, for the message.</param>
    /// <param name="minLength">The fewest characters.</param>
    /// <param name="maxLength">The most characters.</param>
    /// <exception cref="InvalidEpisodeSetupException">The name is not valid.</exception>
    public static void Check(string name, string setting, string owner, int minLength, int maxLength)
    {
        if (name.Length < minLength || name.Length > maxLength)
        {
            throw Invalid($"has {name.Length} characters, but must have from {minLength} to {maxLength}");
        }

        if (char.IsWhiteSpace(name[0]) || char.IsWhiteSpace(name[^1]))
        {
            throw Invalid("has a space at one of its ends");
        }

        // PostgreSQL has no text with it, and its refusal would look like a lost database.
        if (name.Contains('\0', StringComparison.Ordinal))
        {
            throw Invalid("has a character with the code 0");
        }

        InvalidEpisodeSetupException Invalid(string problem) => new(setting, $"The name of the {owner} {problem}.");
    }

    /// <summary>Equal for names that differ only in case. Keeps the length: every character is replaced by one.</summary>
    public static string Normalize(string name) => name.ToUpperInvariant();
}
