using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20261227140702_EnemyWays : Migration
{
    private static readonly string[] Tables = ["trainings", "series", "presets"];

    /// <summary>Only a series on a ready map has no setting of the enemies.</summary>
    private static readonly string[] TablesWithSettingInEveryRow = ["trainings", "presets"];

    /// <inheritdoc />
    /// <remarks>
    /// Without a default in the database, not even for a moment: it could replace a value of the program that was forgotten.
    /// </remarks>
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var table in Tables)
        {
            migrationBuilder.AddColumn<int>(
                name: "enemy_way",
                schema: "simulation",
                table: table,
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "enemy_value",
                schema: "simulation",
                table: table,
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: true);
        }

        // Until now there was only the fixed number (1). The number itself stays where it is.
        migrationBuilder.Sql(
            """
            UPDATE simulation.trainings SET enemy_way = 1, enemy_value = enemy_count;
            UPDATE simulation.presets SET enemy_way = 1, enemy_value = map_enemy_count;
            UPDATE simulation.series SET enemy_way = 1, enemy_value = map_enemy_count WHERE map_enemy_count IS NOT NULL;
            """);

        foreach (var table in TablesWithSettingInEveryRow)
        {
            migrationBuilder.AlterColumn<int>(
                name: "enemy_way",
                schema: "simulation",
                table: table,
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "enemy_value",
                schema: "simulation",
                table: table,
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(4,2)",
                oldPrecision: 4,
                oldScale: 2,
                oldNullable: true);
        }

        migrationBuilder.AlterColumn<int>(
            name: "enemy_count",
            schema: "simulation",
            table: "trainings",
            type: "integer",
            nullable: true,
            oldClrType: typeof(int),
            oldType: "integer");
    }

    /// <inheritdoc />
    /// <remarks>
    /// The version before knows only one number for all stages. A training that was set in another way gets its rounded value, at
    /// least 1 with enemies: a queued one then plays with other numbers.
    /// </remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE simulation.trainings SET enemy_count = CASE WHEN enemy_value = 0 THEN 0 ELSE greatest(1, round(enemy_value)) END
            WHERE enemy_count IS NULL;
            """);

        migrationBuilder.AlterColumn<int>(
            name: "enemy_count",
            schema: "simulation",
            table: "trainings",
            type: "integer",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "integer",
            oldNullable: true);

        foreach (var table in Tables)
        {
            migrationBuilder.DropColumn(
                name: "enemy_value",
                schema: "simulation",
                table: table);

            migrationBuilder.DropColumn(
                name: "enemy_way",
                schema: "simulation",
                table: table);
        }
    }
}
