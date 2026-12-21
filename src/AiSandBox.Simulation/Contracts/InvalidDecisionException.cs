using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

public sealed class InvalidDecisionException(string message) : AppException(ErrorCodes.InvalidDecision, message);
