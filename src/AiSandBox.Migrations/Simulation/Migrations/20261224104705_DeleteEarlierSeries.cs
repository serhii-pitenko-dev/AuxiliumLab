using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20261224104705_DeleteEarlierSeries : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // They were played without diagonal moves, and nothing in a row tells them from new ones (feature 0011). Results,
        // recordings and ready maps go with their series: their foreign keys cascade.
        migrationBuilder.Sql("DELETE FROM simulation.series;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Deleted data does not come back.
    }
}
