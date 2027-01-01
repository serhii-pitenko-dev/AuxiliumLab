-- The schema of the migration TrainingPoints, the last one before the ways to set the enemies (feature 0021): to be run after
-- schema-0014-phases.sql. Made with: dotnet ef migrations script TrainingPhases TrainingPoints. Never changed: it is the past.
START TRANSACTION;
CREATE TABLE simulation.training_points (
    training_id bigint NOT NULL,
    number integer NOT NULL,
    stage integer NOT NULL,
    running_ms bigint NOT NULL,
    total_episodes bigint NOT NULL,
    total_steps bigint NOT NULL,
    episodes bigint NOT NULL,
    exits bigint NOT NULL,
    catches bigint NOT NULL,
    turn_limits bigint NOT NULL,
    steps bigint NOT NULL,
    enemy_prediction double precision,
    enemy_randomness double precision,
    enemy_reward_episodes bigint,
    enemy_reward_sum double precision,
    hero_prediction double precision,
    hero_randomness double precision,
    hero_reward_episodes bigint,
    hero_reward_sum double precision,
    CONSTRAINT "PK_training_points" PRIMARY KEY (training_id, number),
    CONSTRAINT "FK_training_points_trainings_training_id" FOREIGN KEY (training_id) REFERENCES simulation.trainings (id) ON DELETE CASCADE
);

INSERT INTO simulation."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261226160334_TrainingPoints', '11.0.1');

COMMIT;

