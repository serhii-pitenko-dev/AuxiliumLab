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

    /// <summary>
    /// Output has standard output and standard error, in this order. A run over the limit is stopped and has the exit code -1.
    /// </summary>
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

        // Without a token: both end with the process, and what a stopped run has written is still needed.
        var output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var error = process.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            await process.WaitForExitAsync(limit.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            cancellationToken.ThrowIfCancellationRequested();
            return new MigrationRunner(-1, $"{await output}{await error}Stopped after {Limit}.");
        }

        return new MigrationRunner(process.ExitCode, await output + await error);
    }

    /// <summary>Returns the number of applied migrations the runner reports for a context, or null without a report.</summary>
    public int? GetApplied(string context)
    {
        var match = Regex.Match(Output, $@"^{context}: (\d+) migration", RegexOptions.Multiline);
        return match.Success ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : null;
    }
}
