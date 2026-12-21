using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;

namespace AiSandBox.IntegrationTests;

/// <summary>Result of one run of the real migration runner, started as a process from its own build output.</summary>
internal sealed record MigrationRunner(int ExitCode, string Output)
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(1);

    private static readonly string RunnerPath = typeof(MigrationRunner).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == "MigrationRunnerPath").Value!;

    /// <summary>Output has standard output and standard error, in this order.</summary>
    public static async Task<MigrationRunner> RunAsync(string connectionString, CancellationToken cancellationToken)
    {
        // Without a value the runner would fall back to the developer's user secrets.
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        var start = new ProcessStartInfo("dotnet", [RunnerPath])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            // Not the repository: the runner works from any current directory.
            WorkingDirectory = Path.GetTempPath(),
        };
        // Only in the child's environment.
        start.Environment["ConnectionStrings__AiSandBox"] = connectionString;

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Limit);
        using var process = Process.Start(start)!;
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(limit.Token);
            var error = process.StandardError.ReadToEndAsync(limit.Token);
            await process.WaitForExitAsync(limit.Token);
            return new MigrationRunner(process.ExitCode, await output + await error);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
    }

    /// <summary>Returns the number of applied migrations the runner reports for a context, or null without a report.</summary>
    public int? GetApplied(string context)
    {
        var match = Regex.Match(Output, $@"^{context}: (\d+) migration", RegexOptions.Multiline);
        return match.Success ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : null;
    }
}
