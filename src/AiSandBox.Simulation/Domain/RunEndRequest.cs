namespace AiSandBox.Simulation.Domain;

/// <summary>Who asked a run of a series to end before its episodes were done.</summary>
internal enum RunEndRequest
{
    /// <summary>Nobody: the run ended by itself.</summary>
    None,

    /// <summary>The user, with stop or stop all.</summary>
    Stop,

    /// <summary>The shutdown of Host.</summary>
    Shutdown,
}
