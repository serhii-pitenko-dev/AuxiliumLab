-- The schema of the migration TrainingPhases, the last one before the points of a training (feature 0019): to be run after
-- schema-0014-sides.sql. Made with: dotnet ef migrations script TrainingSides TrainingPhases. Never changed: it is the past.
START TRANSACTION;
ALTER TABLE simulation.trainings ADD learnings_per_phase integer;

INSERT INTO simulation."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261226125548_TrainingPhases', '11.0.1');

COMMIT;
