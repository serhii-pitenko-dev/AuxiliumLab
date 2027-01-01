-- The schema of the migration Collisions, the last one before the settings of a training by stage (feature 0023): to be run after
-- schema-0019.sql. Made with: dotnet ef migrations script TrainingPoints Collisions. Never changed: it is the past.
START TRANSACTION;
ALTER TABLE simulation.trainings ADD enemy_way integer;

ALTER TABLE simulation.trainings ADD enemy_value numeric(4,2);

ALTER TABLE simulation.series ADD enemy_way integer;

ALTER TABLE simulation.series ADD enemy_value numeric(4,2);

ALTER TABLE simulation.presets ADD enemy_way integer;

ALTER TABLE simulation.presets ADD enemy_value numeric(4,2);

UPDATE simulation.trainings SET enemy_way = 1, enemy_value = enemy_count;
UPDATE simulation.presets SET enemy_way = 1, enemy_value = map_enemy_count;
UPDATE simulation.series SET enemy_way = 1, enemy_value = map_enemy_count WHERE map_enemy_count IS NOT NULL;

ALTER TABLE simulation.trainings ALTER COLUMN enemy_way SET NOT NULL;

ALTER TABLE simulation.trainings ALTER COLUMN enemy_value SET NOT NULL;

ALTER TABLE simulation.presets ALTER COLUMN enemy_way SET NOT NULL;

ALTER TABLE simulation.presets ALTER COLUMN enemy_value SET NOT NULL;

ALTER TABLE simulation.trainings ALTER COLUMN enemy_count DROP NOT NULL;

INSERT INTO simulation."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261227140702_EnemyWays', '11.0.1');

COMMIT;

START TRANSACTION;
ALTER TABLE simulation.training_stages ADD latest_blocked_steps bigint;

ALTER TABLE simulation.training_stages ADD latest_enemy_steps bigint;

ALTER TABLE simulation.training_stages ADD latest_enemy_steps_blocked_by_enemy bigint;

ALTER TABLE simulation.training_stages ADD latest_steps bigint;

ALTER TABLE simulation.training_stages ADD latest_walked_into_enemy bigint;

ALTER TABLE simulation.training_points ADD blocked_steps bigint;

ALTER TABLE simulation.training_points ADD enemy_steps bigint;

ALTER TABLE simulation.training_points ADD enemy_steps_blocked_by_enemy bigint;

ALTER TABLE simulation.training_points ADD walked_into_enemy bigint;

ALTER TABLE simulation.episode_results ADD enemy_steps_blocked_by_enemy integer;

ALTER TABLE simulation.episode_results ADD walked_into_enemy boolean;

INSERT INTO simulation."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261227151508_Collisions', '11.0.1');

COMMIT;

