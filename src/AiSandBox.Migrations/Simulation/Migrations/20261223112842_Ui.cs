using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20261223112842_Ui : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "request_key",
            schema: "simulation",
            table: "series",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "presets",
            schema: "simulation",
            columns: table => new
            {
                id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                normalized_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                actor_brain = table.Column<int>(type: "integer", nullable: false),
                actor_speed = table.Column<int>(type: "integer", nullable: false),
                max_turns = table.Column<int>(type: "integer", nullable: false),
                map_block_share_percent = table.Column<int>(type: "integer", nullable: false),
                map_height = table.Column<int>(type: "integer", nullable: false),
                map_width = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_presets", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_series_request_key",
            schema: "simulation",
            table: "series",
            column: "request_key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_presets_normalized_name",
            schema: "simulation",
            table: "presets",
            column: "normalized_name",
            unique: true);

        // The defaults of feature 0004. Without an id, and not HasData, which needs one: the identity would then give the
        // same id to the first preset of the user.
        migrationBuilder.Sql(
            """
            INSERT INTO simulation.presets (name, normalized_name, map_width, map_height, map_block_share_percent,
                max_turns, actor_speed, actor_brain)
            VALUES ('Default', 'DEFAULT', 10, 10, 20, 200, 3, 1);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "presets",
            schema: "simulation");

        migrationBuilder.DropIndex(
            name: "IX_series_request_key",
            schema: "simulation",
            table: "series");

        migrationBuilder.DropColumn(
            name: "request_key",
            schema: "simulation",
            table: "series");
    }
}
