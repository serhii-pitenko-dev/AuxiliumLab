using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>
/// Where one actor has last seen each of the others in one episode, and how fresh that is (spec 0014, requirement 13).
/// </summary>
/// <param name="side">Of the actor itself.</param>
/// <param name="actorSpeed">Of the actor itself. A turn begins with so many steps left; it is counted here.</param>
internal sealed class SeenActors(ActorSide side, int actorSpeed)
{
    /// <summary>In so many turns the freshness goes from 1 to 0.</summary>
    private const int FreshTurns = 10;

    private readonly GridObjectKind opponent = side == ActorSide.Hero ? GridObjectKind.Enemy : GridObjectKind.Actor;
    private readonly Dictionary<ActorId, Sighting> sightings = [];
    private int turn;

    /// <param name="visible">For every cell of the window, whether it is visible now (1). No other cell is visible.</param>
    public void Add(Observation observation, InputWindow window, ReadOnlySpan<float> visible)
    {
        if (observation.StepsLeftInTurn == actorSpeed)
        {
            turn++;
        }

        // Whoever is still there is added again below. A dictionary can lose entries while it is read.
        foreach (var (id, sighting) in sightings)
        {
            if (window.IndexOf(sighting.Position) is >= 0 and var cell && visible[cell] == 1)
            {
                sightings.Remove(id);
            }
        }

        var visibleCells = observation.VisibleCells;
        for (var index = 0; index < visibleCells.Count; index++)
        {
            var (position, objects) = visibleCells[index];
            for (var item = 0; item < objects.Count; item++)
            {
                if (objects[item] is { Kind: GridObjectKind.Actor or GridObjectKind.Enemy, Id: var id } actor
                    && id != observation.ActorId)
                {
                    sightings[id ?? throw new ArgumentException("A visible actor has no id.", nameof(observation))] =
                        new Sighting(actor.Kind, position, turn);
                }
            }
        }
    }

    /// <summary>Writes the freshness into the cells of the last sightings. Both groups are zeros before.</summary>
    public void Write(InputWindow window, Span<float> opponents, Span<float> mates)
    {
        foreach (var (kind, position, seenIn) in sightings.Values)
        {
            if (window.IndexOf(position) is >= 0 and var cell)
            {
                var group = kind == opponent ? opponents : mates;
                var freshness = Math.Max(FreshTurns - (turn - seenIn), 0) / (float)FreshTurns;
                group[cell] = Math.Max(group[cell], freshness);
            }
        }
    }

    private readonly record struct Sighting(GridObjectKind Kind, Position Position, int Turn);
}
