using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Domain;

/// <summary>The size of a grid. Its cells are numbered row by row from (0, 0), so they can be kept in an array.</summary>
internal readonly record struct GridSize(int Width, int Height)
{
    public int CellCount => Width * Height;

    public bool Contains(Position position) =>
        position.X >= 0 && position.X < Width && position.Y >= 0 && position.Y < Height;

    public int IndexOf(Position position) => (position.Y * Width) + position.X;

    public Position PositionAt(int index) => new(index % Width, index / Width);
}
