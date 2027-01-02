-- The schema of the migration MoveProbabilities, the last one before experiments (feature 0022): to be run after
-- schema-0021.sql. Made with: dotnet ef migrations script Collisions MoveProbabilities. Never changed: it is the past.
START TRANSACTION;
ALTER TABLE simulation.training_stages ADD games_with_fewer_enemies bigint;

ALTER TABLE simulation.training_stages ADD typed_enemy_count integer;

INSERT INTO simulation."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20270101123806_StageEnemies', '11.0.1');

COMMIT;

START TRANSACTION;
ALTER TABLE simulation.trainings ADD enemy_wall_penalty numeric(5,4);

ALTER TABLE simulation.trainings ADD wall_penalty numeric(5,4);

UPDATE simulation.trainings
SET wall_penalty = CASE WHEN penalty IS NOT NULL THEN 0 END,
    enemy_wall_penalty = CASE WHEN enemy_penalty IS NOT NULL THEN 0 END;

INSERT INTO simulation."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20270101133744_WallPenalty', '11.0.1');

COMMIT;

START TRANSACTION;
ALTER TABLE simulation.series ADD recording_with_probabilities boolean;

UPDATE simulation.series
SET recording_with_probabilities = false
WHERE recording_maximum IS NOT NULL;

INSERT INTO simulation."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20270101140913_MoveProbabilities', '11.0.1');

COMMIT;
