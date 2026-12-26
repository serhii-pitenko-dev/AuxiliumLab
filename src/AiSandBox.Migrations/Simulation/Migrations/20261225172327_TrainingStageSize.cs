using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20261225172327_TrainingStageSize : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Every map was a square until now: its side is the width and the height.
        migrationBuilder.RenameColumn(
            name: "side",
            schema: "simulation",
            table: "training_stages",
            newName: "width");

        AddRequiredColumn(
            migrationBuilder,
            "training_stages",
            "height",
            "UPDATE simulation.training_stages SET height = width;");

        migrationBuilder.DropColumn(
            name: "largest_map",
            schema: "simulation",
            table: "trainings");
    }

    /// <inheritdoc />
    /// <remarks>
    /// The heights are lost: a stage becomes the square of its width. The largest map is that of the widest stage, also when the
    /// stages are not those that the version before would make for it.
    /// </remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        AddRequiredColumn(
            migrationBuilder,
            "trainings",
            "largest_map",
            """
            UPDATE simulation.trainings AS training
            SET largest_map = (
                SELECT max(stage.width) FROM simulation.training_stages AS stage WHERE stage.training_id = training.id);
            """);

        migrationBuilder.DropColumn(
            name: "height",
            schema: "simulation",
            table: "training_stages");

        migrationBuilder.RenameColumn(
            name: "width",
            schema: "simulation",
            table: "training_stages",
            newName: "side");
    }

    /// <summary>
    /// Without a default in the database, not even for a moment: it could replace a value of the program that was forgotten.
    /// </summary>
    /// <param name="migrationBuilder">Of this migration.</param>
    /// <param name="table">Can have rows.</param>
    /// <param name="column">The new one, a whole number.</param>
    /// <param name="setValues">The SQL that gives a value to every row.</param>
    private static void AddRequiredColumn(
        MigrationBuilder migrationBuilder, string table, string column, string setValues)
    {
        migrationBuilder.AddColumn<int>(
            name: column,
            schema: "simulation",
            table: table,
            type: "integer",
            nullable: true);

        migrationBuilder.Sql(setValues);

        migrationBuilder.AlterColumn<int>(
            name: column,
            schema: "simulation",
            table: table,
            type: "integer",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "integer",
            oldNullable: true);
    }
}
