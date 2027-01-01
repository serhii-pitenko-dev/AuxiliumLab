using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20270101140913_MoveProbabilities : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "recording_with_probabilities",
            schema: "simulation",
            table: "series",
            type: "boolean",
            nullable: true);

        // Nothing was recorded with them until now. A series that does not record has no settings of recordings: all their columns
        // stay null, and with a value here it would seem to have some.
        migrationBuilder.Sql(
            """
            UPDATE simulation.series
            SET recording_with_probabilities = false
            WHERE recording_maximum IS NOT NULL;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "recording_with_probabilities",
            schema: "simulation",
            table: "series");
    }
}
