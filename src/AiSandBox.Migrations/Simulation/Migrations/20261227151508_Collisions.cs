using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20261227151508_Collisions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "latest_blocked_steps",
            schema: "simulation",
            table: "training_stages",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "latest_enemy_steps",
            schema: "simulation",
            table: "training_stages",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "latest_enemy_steps_blocked_by_enemy",
            schema: "simulation",
            table: "training_stages",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "latest_steps",
            schema: "simulation",
            table: "training_stages",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "latest_walked_into_enemy",
            schema: "simulation",
            table: "training_stages",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "blocked_steps",
            schema: "simulation",
            table: "training_points",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "enemy_steps",
            schema: "simulation",
            table: "training_points",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "enemy_steps_blocked_by_enemy",
            schema: "simulation",
            table: "training_points",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "walked_into_enemy",
            schema: "simulation",
            table: "training_points",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "enemy_steps_blocked_by_enemy",
            schema: "simulation",
            table: "episode_results",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "walked_into_enemy",
            schema: "simulation",
            table: "episode_results",
            type: "boolean",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "latest_blocked_steps",
            schema: "simulation",
            table: "training_stages");

        migrationBuilder.DropColumn(
            name: "latest_enemy_steps",
            schema: "simulation",
            table: "training_stages");

        migrationBuilder.DropColumn(
            name: "latest_enemy_steps_blocked_by_enemy",
            schema: "simulation",
            table: "training_stages");

        migrationBuilder.DropColumn(
            name: "latest_steps",
            schema: "simulation",
            table: "training_stages");

        migrationBuilder.DropColumn(
            name: "latest_walked_into_enemy",
            schema: "simulation",
            table: "training_stages");

        migrationBuilder.DropColumn(
            name: "blocked_steps",
            schema: "simulation",
            table: "training_points");

        migrationBuilder.DropColumn(
            name: "enemy_steps",
            schema: "simulation",
            table: "training_points");

        migrationBuilder.DropColumn(
            name: "enemy_steps_blocked_by_enemy",
            schema: "simulation",
            table: "training_points");

        migrationBuilder.DropColumn(
            name: "walked_into_enemy",
            schema: "simulation",
            table: "training_points");

        migrationBuilder.DropColumn(
            name: "enemy_steps_blocked_by_enemy",
            schema: "simulation",
            table: "episode_results");

        migrationBuilder.DropColumn(
            name: "walked_into_enemy",
            schema: "simulation",
            table: "episode_results");
    }
}
