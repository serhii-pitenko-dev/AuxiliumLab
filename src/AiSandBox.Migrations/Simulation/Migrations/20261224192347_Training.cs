using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20261224192347_Training : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "deleted_model_name",
            schema: "simulation",
            table: "series",
            type: "character varying(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "model_id",
            schema: "simulation",
            table: "series",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "model_id",
            schema: "simulation",
            table: "presets",
            type: "bigint",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "trainings",
            schema: "simulation",
            columns: table => new
            {
                id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                revision = table.Column<long>(type: "bigint", nullable: false),
                request_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                normalized_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                seed = table.Column<long>(type: "bigint", nullable: false),
                state = table.Column<int>(type: "integer", nullable: false),
                queue_position = table.Column<long>(type: "bigint", nullable: false),
                trainer = table.Column<string>(type: "jsonb", nullable: true),
                created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                started = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ended = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                threshold_not_reached = table.Column<bool>(type: "boolean", nullable: false),
                failure_episodes = table.Column<long>(type: "bigint", nullable: true),
                failure_reason = table.Column<int>(type: "integer", nullable: true),
                failure_stage = table.Column<int>(type: "integer", nullable: true),
                failure_time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                failure_trace_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                failure_trainer_text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                actor_speed = table.Column<int>(type: "integer", nullable: false),
                block_share_percent = table.Column<int>(type: "integer", nullable: false),
                exit_reward = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                largest_map = table.Column<int>(type: "integer", nullable: false),
                penalty = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                threshold_percent = table.Column<int>(type: "integer", nullable: false),
                vision_radius = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_trainings", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "trained_models",
            schema: "simulation",
            columns: table => new
            {
                training_id = table.Column<long>(type: "bigint", nullable: false),
                stage = table.Column<int>(type: "integer", nullable: false),
                input_version = table.Column<int>(type: "integer", nullable: false),
                onnx = table.Column<byte[]>(type: "bytea", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_trained_models", x => x.training_id);
                table.ForeignKey(
                    name: "FK_trained_models_trainings_training_id",
                    column: x => x.training_id,
                    principalSchema: "simulation",
                    principalTable: "trainings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "training_stages",
            schema: "simulation",
            columns: table => new
            {
                training_id = table.Column<long>(type: "bigint", nullable: false),
                number = table.Column<int>(type: "integer", nullable: false),
                games = table.Column<int>(type: "integer", nullable: false),
                steps_per_game = table.Column<int>(type: "integer", nullable: false),
                state = table.Column<int>(type: "integer", nullable: false),
                episodes = table.Column<long>(type: "bigint", nullable: false),
                latest_episodes = table.Column<int>(type: "integer", nullable: false),
                latest_won = table.Column<int>(type: "integer", nullable: false),
                latest_won_steps = table.Column<long>(type: "bigint", nullable: false),
                running_time = table.Column<TimeSpan>(type: "interval", nullable: false),
                wanted_episodes = table.Column<int>(type: "integer", nullable: false),
                max_turns = table.Column<int>(type: "integer", nullable: false),
                side = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_training_stages", x => new { x.training_id, x.number });
                table.ForeignKey(
                    name: "FK_training_stages_trainings_training_id",
                    column: x => x.training_id,
                    principalSchema: "simulation",
                    principalTable: "trainings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_trainings_normalized_name",
            schema: "simulation",
            table: "trainings",
            column: "normalized_name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_trainings_request_key",
            schema: "simulation",
            table: "trainings",
            column: "request_key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_trainings_state_queue_position",
            schema: "simulation",
            table: "trainings",
            columns: new[] { "state", "queue_position" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "trained_models",
            schema: "simulation");

        migrationBuilder.DropTable(
            name: "training_stages",
            schema: "simulation");

        migrationBuilder.DropTable(
            name: "trainings",
            schema: "simulation");

        migrationBuilder.DropColumn(
            name: "deleted_model_name",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "model_id",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "model_id",
            schema: "simulation",
            table: "presets");
    }
}
