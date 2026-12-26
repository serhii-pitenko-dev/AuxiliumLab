using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20261226160334_TrainingPoints : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "training_points",
            schema: "simulation",
            columns: table => new
            {
                training_id = table.Column<long>(type: "bigint", nullable: false),
                number = table.Column<int>(type: "integer", nullable: false),
                stage = table.Column<int>(type: "integer", nullable: false),
                running_ms = table.Column<long>(type: "bigint", nullable: false),
                total_episodes = table.Column<long>(type: "bigint", nullable: false),
                total_steps = table.Column<long>(type: "bigint", nullable: false),
                episodes = table.Column<long>(type: "bigint", nullable: false),
                exits = table.Column<long>(type: "bigint", nullable: false),
                catches = table.Column<long>(type: "bigint", nullable: false),
                turn_limits = table.Column<long>(type: "bigint", nullable: false),
                steps = table.Column<long>(type: "bigint", nullable: false),
                enemy_prediction = table.Column<double>(type: "double precision", nullable: true),
                enemy_randomness = table.Column<double>(type: "double precision", nullable: true),
                enemy_reward_episodes = table.Column<long>(type: "bigint", nullable: true),
                enemy_reward_sum = table.Column<double>(type: "double precision", nullable: true),
                hero_prediction = table.Column<double>(type: "double precision", nullable: true),
                hero_randomness = table.Column<double>(type: "double precision", nullable: true),
                hero_reward_episodes = table.Column<long>(type: "bigint", nullable: true),
                hero_reward_sum = table.Column<double>(type: "double precision", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_training_points", x => new { x.training_id, x.number });
                table.ForeignKey(
                    name: "FK_training_points_trainings_training_id",
                    column: x => x.training_id,
                    principalSchema: "simulation",
                    principalTable: "trainings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "training_points",
            schema: "simulation");
    }
}
