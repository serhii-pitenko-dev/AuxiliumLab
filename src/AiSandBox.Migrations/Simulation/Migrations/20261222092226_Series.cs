using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20261222092226_Series : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "simulation");

        migrationBuilder.CreateTable(
            name: "series",
            schema: "simulation",
            columns: table => new
            {
                id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                seed = table.Column<long>(type: "bigint", nullable: false),
                requested_threads = table.Column<int>(type: "integer", nullable: true),
                used_threads = table.Column<int>(type: "integer", nullable: true),
                state = table.Column<int>(type: "integer", nullable: false),
                queue_position = table.Column<long>(type: "bigint", nullable: false),
                won = table.Column<int>(type: "integer", nullable: false),
                lost = table.Column<int>(type: "integer", nullable: false),
                failed = table.Column<int>(type: "integer", nullable: false),
                running_time = table.Column<TimeSpan>(type: "interval", nullable: false),
                latest_run_episodes = table.Column<int>(type: "integer", nullable: false),
                latest_run_time = table.Column<TimeSpan>(type: "interval", nullable: false),
                created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                first_started = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ended = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                failure_reason = table.Column<int>(type: "integer", nullable: true),
                last_error_code = table.Column<string>(type: "text", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                actor_brain = table.Column<int>(type: "integer", nullable: false),
                actor_speed = table.Column<int>(type: "integer", nullable: false),
                episodes = table.Column<int>(type: "integer", nullable: false),
                max_turns = table.Column<int>(type: "integer", nullable: false),
                map_block_share_percent = table.Column<int>(type: "integer", nullable: false),
                map_height = table.Column<int>(type: "integer", nullable: false),
                map_width = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_series", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "episode_results",
            schema: "simulation",
            columns: table => new
            {
                series_id = table.Column<long>(type: "bigint", nullable: false),
                number = table.Column<int>(type: "integer", nullable: false),
                outcome = table.Column<int>(type: "integer", nullable: false),
                turns = table.Column<int>(type: "integer", nullable: false),
                steps = table.Column<int>(type: "integer", nullable: false),
                blocked_steps = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_episode_results", x => new { x.series_id, x.number });
                table.ForeignKey(
                    name: "FK_episode_results_series_series_id",
                    column: x => x.series_id,
                    principalSchema: "simulation",
                    principalTable: "series",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_series_state_queue_position",
            schema: "simulation",
            table: "series",
            columns: new[] { "state", "queue_position" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "episode_results",
            schema: "simulation");

        migrationBuilder.DropTable(
            name: "series",
            schema: "simulation");
    }
}
