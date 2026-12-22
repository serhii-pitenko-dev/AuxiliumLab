using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20261222154434_Results : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<int>(
            name: "map_width",
            schema: "simulation",
            table: "series",
            type: "integer",
            nullable: true,
            oldClrType: typeof(int),
            oldType: "integer");

        migrationBuilder.AlterColumn<int>(
            name: "map_height",
            schema: "simulation",
            table: "series",
            type: "integer",
            nullable: true,
            oldClrType: typeof(int),
            oldType: "integer");

        migrationBuilder.AlterColumn<int>(
            name: "map_block_share_percent",
            schema: "simulation",
            table: "series",
            type: "integer",
            nullable: true,
            oldClrType: typeof(int),
            oldType: "integer");

        migrationBuilder.AddColumn<int>(
            name: "ready_map_episode",
            schema: "simulation",
            table: "series",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ready_map_height",
            schema: "simulation",
            table: "series",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "ready_map_series_id",
            schema: "simulation",
            table: "series",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ready_map_step",
            schema: "simulation",
            table: "series",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ready_map_width",
            schema: "simulation",
            table: "series",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "recording_maximum",
            schema: "simulation",
            table: "series",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "recording_outcome",
            schema: "simulation",
            table: "series",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "recording_path_from",
            schema: "simulation",
            table: "series",
            type: "numeric(8,2)",
            precision: 8,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "recording_path_to",
            schema: "simulation",
            table: "series",
            type: "numeric(8,2)",
            precision: 8,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "recording_steps_from",
            schema: "simulation",
            table: "series",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "recording_steps_to",
            schema: "simulation",
            table: "series",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "shortest_path",
            schema: "simulation",
            table: "episode_results",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "ready_maps",
            schema: "simulation",
            columns: table => new
            {
                series_id = table.Column<long>(type: "bigint", nullable: false),
                format_version = table.Column<int>(type: "integer", nullable: false),
                body = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ready_maps", x => x.series_id);
                table.ForeignKey(
                    name: "FK_ready_maps_series_series_id",
                    column: x => x.series_id,
                    principalSchema: "simulation",
                    principalTable: "series",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "recordings",
            schema: "simulation",
            columns: table => new
            {
                series_id = table.Column<long>(type: "bigint", nullable: false),
                number = table.Column<int>(type: "integer", nullable: false),
                format_version = table.Column<int>(type: "integer", nullable: false),
                saved = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                body = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_recordings", x => new { x.series_id, x.number });
                table.ForeignKey(
                    name: "FK_recordings_episode_results_series_id_number",
                    columns: x => new { x.series_id, x.number },
                    principalSchema: "simulation",
                    principalTable: "episode_results",
                    principalColumns: new[] { "series_id", "number" },
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ready_maps",
            schema: "simulation");

        migrationBuilder.DropTable(
            name: "recordings",
            schema: "simulation");

        migrationBuilder.DropColumn(
            name: "ready_map_episode",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "ready_map_height",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "ready_map_series_id",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "ready_map_step",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "ready_map_width",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "recording_maximum",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "recording_outcome",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "recording_path_from",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "recording_path_to",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "recording_steps_from",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "recording_steps_to",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "shortest_path",
            schema: "simulation",
            table: "episode_results");

        migrationBuilder.AlterColumn<int>(
            name: "map_width",
            schema: "simulation",
            table: "series",
            type: "integer",
            nullable: false,
            defaultValue: 0,
            oldClrType: typeof(int),
            oldType: "integer",
            oldNullable: true);

        migrationBuilder.AlterColumn<int>(
            name: "map_height",
            schema: "simulation",
            table: "series",
            type: "integer",
            nullable: false,
            defaultValue: 0,
            oldClrType: typeof(int),
            oldType: "integer",
            oldNullable: true);

        migrationBuilder.AlterColumn<int>(
            name: "map_block_share_percent",
            schema: "simulation",
            table: "series",
            type: "integer",
            nullable: false,
            defaultValue: 0,
            oldClrType: typeof(int),
            oldType: "integer",
            oldNullable: true);
    }
}
