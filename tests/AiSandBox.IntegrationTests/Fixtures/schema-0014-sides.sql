-- The schema of the migration TrainingSides: to be run after schema-0014-enemies.sql.
-- Made with: dotnet ef migrations script Enemies TrainingSides
START TRANSACTION;
ALTER TABLE simulation.trainings ADD COLUMN learns integer;

ALTER TABLE simulation.trainings ADD COLUMN enemy_count integer;

ALTER TABLE simulation.trainings ADD COLUMN enemy_distance integer;

ALTER TABLE simulation.trainings ADD COLUMN enemy_speed integer;

ALTER TABLE simulation.trainings ADD COLUMN enemy_vision_radius integer;

ALTER TABLE simulation.training_stages ADD COLUMN with_enemies boolean;

ALTER TABLE simulation.training_stages ADD COLUMN latest_caught integer;

ALTER TABLE simulation.trained_models ADD COLUMN side integer;

ALTER TABLE simulation.trainings ADD COLUMN actor_brain integer;

ALTER TABLE simulation.trainings ADD COLUMN model_id bigint;

ALTER TABLE simulation.trainings ADD COLUMN enemy_brain integer;

ALTER TABLE simulation.trainings ADD COLUMN enemy_model_id bigint;

ALTER TABLE simulation.trainings ADD COLUMN caught_penalty numeric(5,2);

ALTER TABLE simulation.trainings ADD COLUMN enemy_catch_reward numeric(5,2);

ALTER TABLE simulation.trainings ADD COLUMN enemy_catch_bonus numeric(5,2);

ALTER TABLE simulation.trainings ADD COLUMN enemy_exit_penalty numeric(5,2);

ALTER TABLE simulation.trainings ADD COLUMN enemy_penalty numeric(5,2);

ALTER TABLE simulation.trainings ADD COLUMN hero_learnings integer;

ALTER TABLE simulation.trainings ADD COLUMN enemy_learnings integer;

ALTER TABLE simulation.trainings ADD COLUMN hero_model_stage integer;

ALTER TABLE simulation.trainings ADD COLUMN enemy_model_stage integer;

ALTER TABLE simulation.trainings ADD COLUMN deleted_opponent_name character varying(50);

ALTER TABLE simulation.series ADD COLUMN enemy_model_id bigint;

ALTER TABLE simulation.series ADD COLUMN deleted_enemy_model_name character varying(50);

ALTER TABLE simulation.presets ADD COLUMN enemy_model_id bigint;

ALTER TABLE simulation.trainings ALTER COLUMN exit_reward DROP NOT NULL;

ALTER TABLE simulation.trainings ALTER COLUMN penalty DROP NOT NULL;

ALTER TABLE simulation.trainings ALTER COLUMN threshold_percent DROP NOT NULL;

ALTER TABLE simulation.training_stages ALTER COLUMN steps_per_game DROP NOT NULL;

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

ALTER TABLE simulation.trainings ALTER COLUMN learns SET NOT NULL;

ALTER TABLE simulation.trainings ALTER COLUMN enemy_count SET NOT NULL;

ALTER TABLE simulation.trainings ALTER COLUMN enemy_distance SET NOT NULL;

ALTER TABLE simulation.trainings ALTER COLUMN enemy_speed SET NOT NULL;

ALTER TABLE simulation.trainings ALTER COLUMN enemy_vision_radius SET NOT NULL;

ALTER TABLE simulation.training_stages ALTER COLUMN with_enemies SET NOT NULL;

ALTER TABLE simulation.training_stages ALTER COLUMN latest_caught SET NOT NULL;

ALTER TABLE simulation.trained_models ALTER COLUMN side SET NOT NULL;

ALTER TABLE simulation.trained_models DROP CONSTRAINT "PK_trained_models";

ALTER TABLE simulation.trained_models ADD CONSTRAINT "PK_trained_models" PRIMARY KEY (training_id, side);

INSERT INTO simulation."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261226102655_TrainingSides', '11.0.1');

COMMIT;

