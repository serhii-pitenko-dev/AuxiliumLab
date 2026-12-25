using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20261224125707_Vision : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The actors of the series that exist saw the whole map (feature 0009). Presets get the default of that feature.
        AddRequiredColumn(migrationBuilder, "series", valueOfExistingRows: -1);
        AddRequiredColumn(migrationBuilder, "presets", valueOfExistingRows: 5);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "vision_radius",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "vision_radius",
            schema: "simulation",
            table: "presets");
    }

    /// <summary>
    /// Without a default in the database, not even for a moment: it could replace a value of the program that was forgotten.
    /// </summary>
    private static void AddRequiredColumn(MigrationBuilder migrationBuilder, string table, int valueOfExistingRows)
    {
        migrationBuilder.AddColumn<int>(
            name: "vision_radius",
            schema: "simulation",
            table: table,
            type: "integer",
            nullable: true);

        migrationBuilder.Sql($"UPDATE simulation.{table} SET vision_radius = {valueOfExistingRows};");

        migrationBuilder.AlterColumn<int>(
            name: "vision_radius",
            schema: "simulation",
            table: table,
            type: "integer",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "integer",
            oldNullable: true);
    }
}
