using System.Globalization;
using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>What the user has chosen in the player: one actor, by its number as in the journal, or all of them.</summary>
public readonly record struct ActorChoice
{
    private const int HeroNumber = 0;

    /// <summary>0 for the hero, null for all.</summary>
    private readonly int? number;

    private ActorChoice(int? number) => this.number = number;

    internal static ActorChoice All { get; } = new(null);

    internal static ActorChoice Hero { get; } = new(HeroNumber);

    /// <summary>From 1. Null for the hero and for all.</summary>
    internal int? EnemyNumber => number == HeroNumber ? null : number;

    /// <param name="number">From 1.</param>
    internal static ActorChoice Enemy(int number) => new(number);

    internal static ActorChoice Of(ViewedActorDto actor) => actor.Number is { } number ? Enemy(number) : Hero;

    /// <summary>The list to choose from: the actors in their order, then all.</summary>
    internal static IEnumerable<ActorChoice> GetList(IEnumerable<ViewedActorDto> actors) => [.. actors.Select(Of), All];

    /// <summary><c>Hero</c>, <c>Enemy 2</c> or <c>All</c></summary>
    public override string ToString() =>
        this == All ? "All"
        : EnemyNumber is { } enemy ? string.Create(CultureInfo.InvariantCulture, $"Enemy {enemy}")
        : "Hero";
}
