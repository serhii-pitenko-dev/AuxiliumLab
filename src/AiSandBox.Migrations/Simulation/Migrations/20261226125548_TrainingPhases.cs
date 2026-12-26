using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20261226125548_TrainingPhases : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "learnings_per_phase",
            schema: "simulation",
            table: "trainings",
            type: "integer",
            nullable: true);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Trainings in which both sides learn, in turns (3) or at the same time (4), are deleted with their stages and models: the
    /// version before cannot play them, and does not know the state of their finished stages.
    /// </remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DELETE FROM simulation.trainings WHERE learns IN (3, 4);");
        migrationBuilder.DropColumn(
            name: "learnings_per_phase",
            schema: "simulation",
            table: "trainings");
    }
}
