using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>
/// Draws every action from the probabilities that a model gives. The model is shared with other episodes; the memory and the
/// random numbers belong to one actor.
/// </summary>
internal sealed class TrainedModelDecisionMaker(
    long seed, IEnumerable<ActorSetup> actors, TrainedModel model, bool withProbabilities)
    : IDecisionMaker
{
    private readonly Dictionary<ActorId, ActorState> states = actors.ToDictionary(
        actor => actor.Id,
        actor => new ActorState(
            new ModelInput(model.InputVersion, actor.Side, model.VisionRadius, actor.Speed),
            new Pcg32(unchecked((ulong)seed), (ulong)actor.Id.Value)));

    // Used again for every decision of this episode.
    private readonly float[] input = new float[ModelInput.GetSize(model.InputVersion, model.VisionRadius)];

    public IReadOnlyList<ActorDecision> Decide(IReadOnlyList<Observation> observations)
    {
        var decisions = new ActorDecision[observations.Count];
        Span<float> logits = stackalloc float[ActionDraw.ActionCount];
        Span<double> probabilities = stackalloc double[ActionDraw.ActionCount];
        for (var index = 0; index < decisions.Length; index++)
        {
            var observation = observations[index];
            var state = states[observation.ActorId];
            state.Input.Write(observation, input);
            model.Evaluate(input, logits);
            ActionDraw.ToProbabilities(logits, probabilities);

            // Exactly one random number for each decision.
            var action = ActionDraw.Choose(probabilities, state.Generator.Next());
            decisions[index] = new ActorDecision(observation.ActorId, action)
            {
                // After the draw, which needs the exact ones.
                Probabilities = withProbabilities ? ActionDraw.ToPercents(probabilities) : null,
            };
        }

        return decisions;
    }

    private sealed record ActorState(ModelInput Input, Pcg32 Generator);
}
