using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20261225204249_Enemies : Migration
{
    /// <summary>The columns that must have a value in every row.</summary>
    private static readonly (string Table, string Column)[] RequiredColumns =
    [
        ("series", "enemy_brain"),
        ("series", "enemy_speed"),
        ("series", "enemy_vision_radius"),
        ("presets", "enemy_brain"),
        ("presets", "enemy_speed"),
        ("presets", "enemy_vision_radius"),
        ("presets", "map_enemy_count"),
        ("presets", "map_enemy_distance"),
        ("episode_results", "all_steps"),
    ];

    /// <summary>The others: null without a generated map, without a ready map, and when no enemy has caught the hero.</summary>
    private static readonly (string Table, string Column)[] OptionalColumns =
    [
        ("series", "map_enemy_count"),
        ("series", "map_enemy_distance"),
        ("series", "ready_map_enemy_count"),
        ("episode_results", "caught_by"),
    ];

    /// <inheritdoc />
    /// <remarks>
    /// Without a default in the database, not even for a moment: it could replace a value of the program that was forgotten.
    /// </remarks>
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, column) in RequiredColumns.Concat(OptionalColumns))
        {
            migrationBuilder.AddColumn<int>(
                name: column,
                schema: "simulation",
                table: table,
                type: "integer",
                nullable: true);
        }

        // Nobody had enemies until now. Their other settings are the defaults of feature 0014, as for every series and preset
        // without enemies; brain 4 is the Chaser. All steps were those of the hero.
        migrationBuilder.Sql(
            """
            UPDATE simulation.series
            SET enemy_brain = 4,
                enemy_speed = 2,
                enemy_vision_radius = 5,
                map_enemy_count = CASE WHEN map_width IS NOT NULL THEN 0 END,
                map_enemy_distance = CASE WHEN map_width IS NOT NULL THEN 5 END,
                ready_map_enemy_count = CASE WHEN ready_map_width IS NOT NULL THEN 0 END;
            UPDATE simulation.presets
            SET enemy_brain = 4, enemy_speed = 2, enemy_vision_radius = 5, map_enemy_count = 0, map_enemy_distance = 5;
            UPDATE simulation.episode_results SET all_steps = steps;
            """);

        foreach (var (table, column) in RequiredColumns)
        {
            migrationBuilder.AlterColumn<int>(
                name: column,
                schema: "simulation",
                table: table,
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// The enemies are lost. Recordings and ready maps that were saved since then have a format that the version before cannot
    /// read, and it does not know the outcome <c>Caught</c>.
    /// </remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, column) in RequiredColumns.Concat(OptionalColumns))
        {
            migrationBuilder.DropColumn(
                name: column,
                schema: "simulation",
                table: table);
        }
    }
}
