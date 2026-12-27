using System.Linq.Expressions;
using AiSandBox.Host.Series;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>How the number of the enemies is set, in a start and in the query of a proposal.</summary>
internal static class EnemyAmountRules
{
    /// <summary>
    /// Accepts an omitted way: a fixed number, also an omitted one. Whether a value gives too many enemies is a question of the map,
    /// see <see cref="GetErrorOfNumber"/>.
    /// </summary>
    /// <param name="validator">Of the request.</param>
    /// <param name="way">One of <see cref="EnemyWay"/>.</param>
    /// <param name="count">Only of a fixed number.</param>
    /// <param name="value">Only of the other ways.</param>
    public static void AmountMustFit<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string?>> way,
        Expression<Func<T, int?>> count,
        Expression<Func<T, decimal?>> value)
    {
        var getWay = way.Compile();
        validator.RuleFor(way)
            .Must(name => TryGetWay(name, out _))
            .WithMessage($"Must be one of: {string.Join(", ", Enum.GetNames<EnemyWay>())}.");
        validator.RuleFor(count).InclusiveBetween(EpisodeLimits.MinEnemies, EpisodeLimits.MaxEnemies);
        validator.RuleFor(count)
            .NotNull()
            .When(dto => getWay(dto) is not null && IsFixed(dto) is true)
            .WithMessage($"Must be given with the way {nameof(EnemyWay.FixedNumber)}.");
        validator.RuleFor(count)
            .Null()
            .When(dto => IsFixed(dto) is false)
            .WithMessage($"Must be omitted without the way {nameof(EnemyWay.FixedNumber)}.");
        validator.RuleFor(value)
            .InclusiveBetween(0, EnemyAmount.MaxValue)
            .Must(number => DecimalRules.HasAtMost(number, EnemyAmount.MaxDecimals))
            .WithMessage(DecimalRules.GetMessage(EnemyAmount.MaxDecimals));
        validator.RuleFor(value).NotNull().When(dto => IsFixed(dto) is false).WithMessage("Must be given with this way.");
        validator.RuleFor(value)
            .Null()
            .When(dto => IsFixed(dto) is true)
            .WithMessage($"Must be omitted with the way {nameof(EnemyWay.FixedNumber)}, which has the number in another field.");

        // Null: the way is not known, so nobody knows which field belongs to it.
        bool? IsFixed(T dto) => TryGetWay(getWay(dto), out var given) ? given == EnemyWay.FixedNumber : null;
    }

    /// <summary>What was set. Null when a rule of <see cref="AmountMustFit"/> refuses it.</summary>
    public static EnemyAmount? Find(string? way, int? count, decimal? value)
    {
        if (!TryGetWay(way, out var given))
        {
            return null;
        }

        var isValid = given == EnemyWay.FixedNumber
            ? value is null && (count is null ? way is null : count is >= EpisodeLimits.MinEnemies and <= EpisodeLimits.MaxEnemies)
            : count is null
                && value is >= 0 and <= EnemyAmount.MaxValue
                && DecimalRules.HasAtMost(value, EnemyAmount.MaxDecimals);
        return isValid ? EpisodeSettingsMapping.ToAmount(way, count, value) : null;
    }

    /// <summary>What is wrong with a valid setting on a map of this size. Null: nothing.</summary>
    /// <param name="amount">The setting.</param>
    /// <param name="width">Within the limits.</param>
    /// <param name="height">Within the limits.</param>
    /// <param name="map">What the message calls the map.</param>
    public static string? GetErrorOfNumber(EnemyAmount amount, int width, int height, string map) =>
        amount.GetCount(width, height) is var count and > EpisodeLimits.MaxEnemies
            ? FormattableString.Invariant(
                $"Gives {count} enemies on {map} with {width}x{height}, but at most {EpisodeLimits.MaxEnemies} are possible. ")
                + FormattableString.Invariant($"The largest value there is {amount.GetLargestValue(width, height):0.##}.")
            : null;

    /// <summary>Only names, no numbers. An omitted one is a fixed number.</summary>
    private static bool TryGetWay(string? name, out EnemyWay way)
    {
        way = EnemyWay.FixedNumber;
        return name is null
            || (Enum.GetNames<EnemyWay>().Contains(name, StringComparer.OrdinalIgnoreCase)
                && Enum.TryParse(name, ignoreCase: true, out way));
    }
}
