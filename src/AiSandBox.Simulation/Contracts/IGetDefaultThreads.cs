namespace AiSandBox.Simulation.Contracts;

public interface IGetDefaultThreads
{
    /// <summary>
    /// Returns the threads that a series without a number of its own would get now: the configured number, brought within the
    /// limits of this computer. Needs no database.
    /// </summary>
    int Execute();
}
