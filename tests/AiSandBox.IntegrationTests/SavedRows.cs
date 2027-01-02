using System.Globalization;

namespace AiSandBox.IntegrationTests;

/// <summary>A saved result. Without a shortest path: from before feature 0008.</summary>
internal readonly record struct ResultRow(bool Won, int Turns, int Steps, int Blocked, int? ShortestPath);

/// <summary>Writes rows as the program would have saved them.</summary>
internal static class SavedRows
{
    /// <summary>The columns of feature 0021 in the results of episodes. Null in all rows of before.</summary>
    public const string CollisionsOfResults = "walked_into_enemy,enemy_steps_blocked_by_enemy";

    /// <summary>The same in the stages of trainings.</summary>
    public const string CollisionsOfStages =
        "latest_steps,latest_blocked_steps,latest_walked_into_enemy,latest_enemy_steps,latest_enemy_steps_blocked_by_enemy";

    /// <summary>All columns that the stages of trainings got from feature 0021 on. Null in all rows of before.</summary>
    public const string LaterColumnsOfStages = CollisionsOfStages + ",typed_enemy_count,games_with_fewer_enemies";

    /// <summary>
    /// All columns that trainings got from feature 0023 on. The penalties are 0 in the rows of before for a side that learns; all
    /// others are null there.
    /// </summary>
    public const string LaterColumnsOfTrainings = "wall_penalty,enemy_wall_penalty,experiment_id,variant";

    /// <summary>The column of feature 0023 in series. False in the rows of before that record, otherwise null.</summary>
    public const string ProbabilitiesOfSeries = "recording_with_probabilities";

    /// <summary>Saves a series with results from number 1 on and returns its id.</summary>
    /// <param name="state">The number in the database: 3 is Stopped, 5 Completed, 6 Failed.</param>
    /// <param name="recordingMaximum">Null: the series does not record.</param>
    public static async Task<long> InsertSeriesAsync(
        SeriesScenario scenario,
        IReadOnlyList<ResultRow> results,
        int state = 5,
        int failed = 0,
        int left = 0,
        long seed = 1,
        int? recordingMaximum = null)
    {
        var won = results.Count(result => result.Won);
        var id = long.Parse(
            (await scenario.QueryAsync(
                $"""
                INSERT INTO simulation.series (
                    seed, used_threads, state, queue_position, won, lost, failed, running_time, latest_run_episodes,
                    latest_run_time, created, first_started, ended, actor_brain, actor_speed, vision_radius,
                    episodes, max_turns, map_block_share_percent, map_height, map_width,
                    map_enemy_count, map_enemy_distance, enemy_speed, enemy_vision_radius, enemy_brain, enemy_way, enemy_value,
                    recording_maximum, recording_with_probabilities)
                SELECT {seed}, 1, {state}, coalesce(max(queue_position), 0) + 1, {won}, {results.Count - won}, {failed},
                    '1 s', 1, '1 s', now(), now(), {(state is 5 or 6 ? "now()" : "NULL")}, 1, 3, 5,
                    {results.Count + failed + left}, 200, 20, 10, 10, 0, 5, 2, 5, 4, 1, 0, {ToSql(recordingMaximum)}, {(recordingMaximum is null ? "NULL" : "false")}
                FROM simulation.series
                RETURNING id::text
                """)).Single(),
            CultureInfo.InvariantCulture);
        await InsertResultsAsync(scenario, id, 1, results);
        return id;
    }

    public static async Task InsertResultsAsync(
        SeriesScenario scenario, long seriesId, int firstNumber, IReadOnlyList<ResultRow> results)
    {
        if (results.Count > 0)
        {
            await scenario.ExecuteAsync(GetInsertResults(seriesId, firstNumber, results));
        }
    }

    public static string GetInsertResults(long seriesId, int firstNumber, IReadOnlyList<ResultRow> results) =>
        "INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, all_steps, blocked_steps, "
        + "shortest_path) VALUES "
        + string.Join(", ", results.Select((result, index) =>
            $"({seriesId}, {firstNumber + index}, {(result.Won ? 1 : 2)}, {result.Turns}, {result.Steps}, {result.Steps}, "
            + $"{result.Blocked}, {ToSql(result.ShortestPath)})"));

    public static string ReadFixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static string ToSql(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "NULL";
}
