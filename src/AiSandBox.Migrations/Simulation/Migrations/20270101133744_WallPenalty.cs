using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20270101133744_WallPenalty : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "enemy_wall_penalty",
            schema: "simulation",
            table: "trainings",
            type: "numeric(5,4)",
            precision: 5,
            scale: 4,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "wall_penalty",
            schema: "simulation",
            table: "trainings",
            type: "numeric(5,4)",
            precision: 5,
            scale: 4,
            nullable: true);

        // Until now a hit had no price, which is 0 for a side that learns. For the other side its rewards are missing, and so is
        // this one: with a value it would have rewards, and without one a side that learns would seem to have none.
        migrationBuilder.Sql(
            """
            UPDATE simulation.trainings
            SET wall_penalty = CASE WHEN penalty IS NOT NULL THEN 0 END,
                enemy_wall_penalty = CASE WHEN enemy_penalty IS NOT NULL THEN 0 END;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "enemy_wall_penalty",
            schema: "simulation",
            table: "trainings");

        migrationBuilder.DropColumn(
            name: "wall_penalty",
            schema: "simulation",
            table: "trainings");
    }
}
