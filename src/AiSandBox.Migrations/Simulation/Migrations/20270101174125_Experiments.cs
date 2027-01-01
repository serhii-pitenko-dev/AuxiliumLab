using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20270101174125_Experiments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "experiment_id",
            schema: "simulation",
            table: "trainings",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "variant",
            schema: "simulation",
            table: "trainings",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "experiments",
            schema: "simulation",
            columns: table => new
            {
                id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                request_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                name = table.Column<string>(type: "character varying(46)", maxLength: 46, nullable: false),
                normalized_name = table.Column<string>(type: "character varying(46)", maxLength: 46, nullable: false),
                variant_count = table.Column<int>(type: "integer", nullable: false),
                varying_settings = table.Column<string[]>(type: "text[]", nullable: false),
                created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_experiments", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_trainings_experiment_id_variant",
            schema: "simulation",
            table: "trainings",
            columns: new[] { "experiment_id", "variant" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_experiments_normalized_name",
            schema: "simulation",
            table: "experiments",
            column: "normalized_name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_experiments_request_key",
            schema: "simulation",
            table: "experiments",
            column: "request_key",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_trainings_experiments_experiment_id",
            schema: "simulation",
            table: "trainings",
            column: "experiment_id",
            principalSchema: "simulation",
            principalTable: "experiments",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_trainings_experiments_experiment_id",
            schema: "simulation",
            table: "trainings");

        migrationBuilder.DropTable(
            name: "experiments",
            schema: "simulation");

        migrationBuilder.DropIndex(
            name: "IX_trainings_experiment_id_variant",
            schema: "simulation",
            table: "trainings");

        migrationBuilder.DropColumn(
            name: "experiment_id",
            schema: "simulation",
            table: "trainings");

        migrationBuilder.DropColumn(
            name: "variant",
            schema: "simulation",
            table: "trainings");
    }
}
