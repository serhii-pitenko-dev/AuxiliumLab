using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiSandBox.Migrations.Simulation.Migrations;

/// <inheritdoc />
public partial class _20261226102655_TrainingSides : Migration
{
    /// <summary>The new columns that must have a value in every row.</summary>
    private static readonly (string Table, string Column, string Type)[] RequiredColumns =
    [
        ("trainings", "learns", "integer"),
        ("trainings", "enemy_count", "integer"),
        ("trainings", "enemy_distance", "integer"),
        ("trainings", "enemy_speed", "integer"),
        ("trainings", "enemy_vision_radius", "integer"),
        ("training_stages", "with_enemies", "boolean"),
        ("training_stages", "latest_caught", "integer"),
        ("trained_models", "side", "integer"),
    ];

    /// <summary>The others: null when they have no meaning, and what was not known until now.</summary>
    private static readonly (string Table, string Column, string Type)[] OptionalColumns =
    [
        ("trainings", "actor_brain", "integer"),
        ("trainings", "model_id", "bigint"),
        ("trainings", "enemy_brain", "integer"),
        ("trainings", "enemy_model_id", "bigint"),
        ("trainings", "caught_penalty", "numeric(5,2)"),
        ("trainings", "enemy_catch_reward", "numeric(5,2)"),
        ("trainings", "enemy_catch_bonus", "numeric(5,2)"),
        ("trainings", "enemy_exit_penalty", "numeric(5,2)"),
        ("trainings", "enemy_penalty", "numeric(5,2)"),
        ("trainings", "hero_learnings", "integer"),
        ("trainings", "enemy_learnings", "integer"),
        ("trainings", "hero_model_stage", "integer"),
        ("trainings", "enemy_model_stage", "integer"),
        ("trainings", "deleted_opponent_name", "character varying(50)"),
        ("series", "enemy_model_id", "bigint"),
        ("series", "deleted_enemy_model_name", "character varying(50)"),
        ("presets", "enemy_model_id", "bigint"),
    ];

    /// <summary>The old columns that are null from now on when they have no meaning.</summary>
    private static readonly (string Table, string Column, string Type)[] LoosenedColumns =
    [
        ("trainings", "exit_reward", "numeric(5,2)"),
        ("trainings", "penalty", "numeric(5,2)"),
        ("trainings", "threshold_percent", "integer"),
        ("training_stages", "steps_per_game", "integer"),
    ];

    /// <inheritdoc />
    /// <remarks>
    /// Without a default in the database, not even for a moment: it could replace a value of the program that was forgotten.
    /// </remarks>
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, column, type) in RequiredColumns.Concat(OptionalColumns))
        {
            Execute(migrationBuilder, table, $"ADD COLUMN {column} {type}");
        }

        foreach (var (table, column, _) in LoosenedColumns)
        {
            Execute(migrationBuilder, table, $"ALTER COLUMN {column} DROP NOT NULL");
        }

        // Until now only the hero has learned (1), without enemies; their settings are the defaults. Every finished stage
        // (3: reached, 4: not reached) has saved a model. How often the hero has learned was not counted, so that stays null.
        migrationBuilder.Sql(
            """
            UPDATE simulation.trainings
            SET learns = 1,
                enemy_count = 0,
                enemy_distance = 5,
                enemy_speed = 2,
                enemy_vision_radius = 5,
                hero_model_stage = (
                    SELECT max(stage.number)
                    FROM simulation.training_stages AS stage
                    WHERE stage.training_id = trainings.id AND stage.state IN (3, 4));
            UPDATE simulation.training_stages SET with_enemies = false, latest_caught = 0;
            UPDATE simulation.trained_models SET side = 1;
            """);

        foreach (var (table, column, _) in RequiredColumns)
        {
            Execute(migrationBuilder, table, $"ALTER COLUMN {column} SET NOT NULL");
        }

        migrationBuilder.DropPrimaryKey(
            name: "PK_trained_models",
            schema: "simulation",
            table: "trained_models");
        migrationBuilder.AddPrimaryKey(
            name: "PK_trained_models",
            schema: "simulation",
            table: "trained_models",
            columns: ["training_id", "side"]);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Trainings in which only the enemies learn are deleted, and all models of enemies: the version before has no place for
    /// them. Trainings of the hero with enemies stay, but look as if they had none. Their models stay too, and series and presets
    /// with a model of the enemies keep a brain that the version before does not know for them.
    /// </remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The stages and models of a training go with it. The filled numbers only stand for "has no meaning".
        migrationBuilder.Sql(
            """
            DELETE FROM simulation.trainings WHERE learns = 2;
            DELETE FROM simulation.trained_models WHERE side = 2;
            UPDATE simulation.trainings
            SET exit_reward = coalesce(exit_reward, 1),
                penalty = coalesce(penalty, -1),
                threshold_percent = coalesce(threshold_percent, 80);
            UPDATE simulation.training_stages SET steps_per_game = 1024 WHERE steps_per_game IS NULL;
            """);
        migrationBuilder.DropPrimaryKey(
            name: "PK_trained_models",
            schema: "simulation",
            table: "trained_models");
        foreach (var (table, column, _) in LoosenedColumns)
        {
            Execute(migrationBuilder, table, $"ALTER COLUMN {column} SET NOT NULL");
        }

        foreach (var (table, column, _) in RequiredColumns.Concat(OptionalColumns))
        {
            Execute(migrationBuilder, table, $"DROP COLUMN {column}");
        }

        migrationBuilder.AddPrimaryKey(
            name: "PK_trained_models",
            schema: "simulation",
            table: "trained_models",
            column: "training_id");
    }

    private static void Execute(MigrationBuilder migrationBuilder, string table, string change) =>
        migrationBuilder.Sql($"ALTER TABLE simulation.{table} {change};");
}
