using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application;

internal interface ISeriesUnitOfWorkFactory
{
    /// <summary>Does not connect to the database yet.</summary>
    /// <exception cref="DatabaseLostException">The connection string is missing or malformed.</exception>
    ISeriesUnitOfWork Create();
}
