using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiSandBox.Migrations.Statistics.Migrations;

/// <inheritdoc />
public partial class _20261221160841_Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Written by hand: EF generates nothing for a model without tables.
        migrationBuilder.EnsureSchema("statistics");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The schema stays: it also holds this context's migrations history table.
    }
}
