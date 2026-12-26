namespace AiSandBox.Api.Dtos;

/// <summary>A side that learns in one point of a training.</summary>
/// <param name="Side"><see cref="ActorSides.Hero"/> or <see cref="ActorSides.Enemy"/>.</param>
/// <param name="RewardSum">
/// The rewards of the side in the episodes of the point, not discounted. For the enemies that of an episode is the average of all
/// that were placed in it.
/// </param>
/// <param name="RewardEpisodes">How many episodes are in this sum. Can be fewer than those of the point, also 0.</param>
/// <param name="Randomness">1: all actions are equally likely; 0: always one certain action. Null: no value.</param>
/// <param name="Prediction">
/// The share of the variance of the returns that the model explains: at most 1, and below 0 when it is worse than none. Null: no
/// value.
/// </param>
public sealed record TrainingPointSideDto(
    string Side, double RewardSum, long RewardEpisodes, double? Randomness, double? Prediction);
