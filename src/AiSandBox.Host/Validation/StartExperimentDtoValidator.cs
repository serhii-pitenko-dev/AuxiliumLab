using AiSandBox.Api.Dtos;
using AiSandBox.Host.Trainings;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>
/// First the rows of the settings that vary, then every variant as the request of an ordinary training, by the validator of that.
/// As there, what a repeated start could be refused for later is only checked by Simulation: the room for the enemies, and whether
/// turns that were omitted fit every variant.
/// </summary>
internal sealed class StartExperimentDtoValidator : AbstractValidator<StartExperimentDto>
{
    private const string MustBeGiven = "Must be given.";

    private static readonly string[] SettingNames = Enum.GetNames<VaryingSetting>();

    public StartExperimentDtoValidator(IValidator<StartTrainingDto> ofTraining)
    {
        RuleFor(dto => dto.Name).MustBeAName(ExperimentLimits.MinNameLength, ExperimentLimits.MaxNameLength);
        RuleFor(dto => dto.Variants)
            .NotNull()
            .InclusiveBetween(ExperimentLimits.MinVariants, ExperimentLimits.MaxVariants);
        RuleFor(dto => dto.Training!.Name)
            .Null()
            .When(dto => dto.Training is not null)
            .WithMessage("Must be omitted: every training is called like the experiment, with the number of its variant.");
        RuleFor(dto => dto).Custom((dto, context) =>
        {
            var errors = new Rows(dto).Check();
            if (errors.Count == 0 && IsCount(dto.Variants))
            {
                errors =
                [
                    .. ExperimentErrors.Get(
                        [
                            .. dto.ToVariants().Select(variant => ofTraining.Validate(variant).Errors
                                .Select(error => (error.PropertyName, error.ErrorMessage)).ToList()),
                        ],
                        [.. dto.Settings!.Select(row => ExperimentMapping.ToSetting(row!.Setting!))]),
                ];
            }

            foreach (var (path, message) in errors)
            {
                context.AddFailure(path, message);
            }
        });
    }

    private static bool IsCount(int? variants) => variants is >= ExperimentLimits.MinVariants and <= ExperimentLimits.MaxVariants;

    /// <summary>The check of the rows of one request.</summary>
    private sealed class Rows(StartExperimentDto dto)
    {
        private readonly StartTrainingDto training = dto.Training ?? new StartTrainingDto();
        private readonly List<(string Path, string Message)> errors = [];

        /// <summary>Without the rows whose setting is not known or stands in an earlier one.</summary>
        private readonly Dictionary<VaryingSetting, VaryingSettingDto> rows = [];

        public List<(string Path, string Message)> Check()
        {
            if (dto.Settings is not { Count: > 0 } given)
            {
                errors.Add((nameof(dto.Settings), "Must have at least one setting that varies."));
                return errors;
            }

            // Checked first, so a long list is one error.
            if (given.Count > SettingNames.Length)
            {
                errors.Add((nameof(dto.Settings), $"Must have at most {SettingNames.Length} settings."));
                return errors;
            }

            var found = new List<(int Index, VaryingSetting Setting)>();
            for (var index = 0; index < given.Count; index++)
            {
                if (FindSetting(given[index], index) is { } setting)
                {
                    found.Add((index, setting));
                }
            }

            var possible = FindPossible();
            foreach (var (index, setting) in found)
            {
                CheckRow(ExperimentErrors.GetPathOfRow(index), setting, possible);
            }

            return errors;
        }

        private VaryingSetting? FindSetting(VaryingSettingDto? row, int index)
        {
            var path = ExperimentErrors.GetPathOfRow(index);
            if (row is null)
            {
                errors.Add((path, MustBeGiven));
                return null;
            }

            // Only names, no numbers.
            if (!SettingNames.Contains(row.Setting, StringComparer.OrdinalIgnoreCase))
            {
                errors.Add((GetPathOfSetting(path), $"Must be one of: {string.Join(", ", SettingNames)}."));
                return null;
            }

            var setting = ExperimentMapping.ToSetting(row.Setting!);
            if (!rows.TryAdd(setting, row))
            {
                errors.Add((GetPathOfSetting(path), "Is already in another row."));
                return null;
            }

            return setting;
        }

        /// <summary>Null when it is not known because who learns or the number of the enemies is not valid. That is an error of its own.</summary>
        private IReadOnlyList<VaryingSetting>? FindPossible()
        {
            if (!TrainingRules.TryGetMode(training.Learns, out var mode))
            {
                return null;
            }

            // A value of the enemies that varies is above 0 in every variant.
            var hasEnemies = mode.NeedsEnemies() || rows.ContainsKey(VaryingSetting.EnemyValue)
                ? true
                : EnemyAmountRules.Find(training.Enemies?.Way, training.Enemies?.Count, training.Enemies?.Value)?.Value > 0;
            return hasEnemies is { } known ? VaryingSettings.GetAll(mode, known) : null;
        }

        private void CheckRow(string path, VaryingSetting setting, IReadOnlyList<VaryingSetting>? possible)
        {
            if (possible?.Contains(setting) is false)
            {
                errors.Add((GetPathOfSetting(path), "Has no meaning in this training and must be omitted."));
                return;
            }

            foreach (var (field, get) in VaryingField.Of(setting).Common)
            {
                if (get(training) is not null)
                {
                    errors.Add((ExperimentErrors.GetPathOfTraining(field), "Must be omitted, because it varies."));
                }
            }

            var row = rows[setting];
            var (numbers, brains) = ($"{path}.{nameof(row.Numbers)}", $"{path}.{nameof(row.Brains)}");
            if (VaryingField.IsBrain(setting))
            {
                CheckIsOmitted(numbers, row.Numbers, "Must be omitted for a brain.");
                CheckValues(brains, row.Brains, (brain, _) => brain?.Brain is null ? MustBeGiven : null);
                return;
            }

            CheckIsOmitted(brains, row.Brains, "Must be omitted for a setting that is no brain.");
            if (setting is VaryingSetting.VisionRadius or VaryingSetting.EnemyVisionRadius)
            {
                CheckRadius(path, numbers, setting, row.Numbers);
                return;
            }

            CheckValues(numbers, row.Numbers, (number, _) => number is { } value ? GetError(setting, value) : MustBeGiven);
        }

        /// <summary>A model has its own radius, so the row has none for it.</summary>
        private void CheckRadius(string path, string field, VaryingSetting setting, IReadOnlyList<decimal?>? numbers)
        {
            if (IsCount(dto.Variants)
                && Enumerable.Range(0, dto.Variants!.Value).All(variant => PlaysWithModel(setting, variant) is true))
            {
                errors.Add((GetPathOfSetting(path), "Has no meaning, because every variant plays with the radius of its model."));
                return;
            }

            CheckValues(field, numbers, (number, variant) => (number, PlaysWithModel(setting, variant)) switch
            {
                (null, false) => MustBeGiven,
                ({ }, true) => "Must be null, because the variant plays with the radius of its model.",
                ({ } value, _) => GetError(setting, value),
                _ => null,
            });
        }

        /// <summary>Null when it is not known, because the row of the brain has an error.</summary>
        private bool? PlaysWithModel(VaryingSetting radius, int variant)
        {
            var isOfHero = radius == VaryingSetting.VisionRadius;
            if (!rows.TryGetValue(isOfHero ? VaryingSetting.ActorBrain : VaryingSetting.EnemyBrain, out var row))
            {
                return BrainRules.IsTrainedModel(isOfHero ? training.Brain : training.Enemies?.Brain);
            }

            return row.Brains is { } brains && variant < brains.Count && brains[variant]?.Brain is { } brain
                ? BrainRules.IsTrainedModel(brain)
                : null;
        }

        private string? GetError(VaryingSetting setting, decimal value) =>
            VaryingField.Of(setting).IsWhole(training) && decimal.Truncate(value) != value ? "Must be a whole number."
            : setting == VaryingSetting.EnemyValue && value <= 0 ? "Must be above 0 in every variant."
            : null;

        private void CheckIsOmitted(string path, object? values, string message)
        {
            if (values is not null)
            {
                errors.Add((path, message));
            }
        }

        /// <param name="path">Of the whole list.</param>
        /// <param name="values">One for each variant.</param>
        /// <param name="getError">Of a value and the place of its variant, from 0. Null: nothing is wrong.</param>
        private void CheckValues<T>(string path, IReadOnlyList<T>? values, Func<T, int, string?> getError)
        {
            if (values is null)
            {
                errors.Add((path, MustBeGiven));
                return;
            }

            if (!IsCount(dto.Variants))
            {
                // The number of the variants has an error, so nobody knows how many values are right.
                return;
            }

            if (values.Count != dto.Variants)
            {
                errors.Add((path, $"Must have one value for each of the {dto.Variants} variants, but has {values.Count}."));
                return;
            }

            for (var variant = 0; variant < values.Count; variant++)
            {
                if (getError(values[variant], variant) is { } message)
                {
                    errors.Add(($"{path}[{variant}]", message));
                }
            }
        }

        private static string GetPathOfSetting(string path) => $"{path}.{nameof(VaryingSettingDto.Setting)}";
    }
}
