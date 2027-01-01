using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20270101123806_StageEnemies : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "games_with_fewer_enemies",
            schema: "simulation",
            table: "training_stages",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "typed_enemy_count",
            schema: "simulation",
            table: "training_stages",
            type: "integer",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "games_with_fewer_enemies",
            schema: "simulation",
            table: "training_stages");

        migrationBuilder.DropColumn(
            name: "typed_enemy_count",
            schema: "simulation",
            table: "training_stages");
    }
}
