namespace AiSandBox.SharedKernel;

/// <summary>A cell of the grid. Zero-based: X grows from left to right, Y from bottom to top.</summary>
public readonly record struct Position(int X, int Y);
