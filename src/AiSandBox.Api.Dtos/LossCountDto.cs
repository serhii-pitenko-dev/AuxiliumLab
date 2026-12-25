namespace AiSandBox.Api.Dtos;

/// <param name="Outcome">TurnLimitReached or Caught.</param>
/// <param name="Episodes">How many episodes ended like this.</param>
public sealed record LossCountDto(string Outcome, int Episodes);
