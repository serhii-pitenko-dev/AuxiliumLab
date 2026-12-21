namespace AiSandBox.Simulation.Contracts;

public enum StepResult
{
    Moved = 1,

    /// <summary>The target cell cannot be entered or is outside the grid; the actor is where it was.</summary>
    Blocked = 2,

    Stayed = 3,
}
