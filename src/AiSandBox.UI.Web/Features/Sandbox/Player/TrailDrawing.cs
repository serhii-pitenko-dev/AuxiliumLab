using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>The shapes of a <see cref="Trail"/>. They leave the id of the actor free.</summary>
internal static class TrailDrawing
{
    /// <summary>
    /// From the centre of the first cell to the edge of the actor, which is in the last one. Null when nothing has moved.
    /// </summary>
    public static string? GetLine(Trail trail, MapGeometry geometry)
    {
        if (trail.Cells.Count < 2)
        {
            return null;
        }

        var points = trail.Cells.SkipLast(1).Select(geometry.GetCenter).Append(GetTip(trail, geometry, geometry.ArrowSize));
        return "M" + string.Join('L', points.Select(point => MapGeometry.Text($"{point.X:0.####} {point.Y:0.####}")));
    }

    /// <summary>A triangle at the end of the line.</summary>
    public static string GetArrow(Trail trail, MapGeometry geometry)
    {
        var (dx, dy) = GetLastMove(trail, geometry);
        var tip = GetTip(trail, geometry, 0);
        var back = GetTip(trail, geometry, geometry.ArrowSize);
        var half = geometry.ArrowSize / 2;
        return MapGeometry.Text(
            $"M{tip.X:0.####} {tip.Y:0.####}L{back.X - (dy * half):0.####} {back.Y + (dx * half):0.####}L{back.X + (dy * half):0.####} {back.Y - (dx * half):0.####}Z");
    }

    /// <summary>A short line on the side of the cell where the actor was blocked.</summary>
    public static string GetMark(Bump bump, MapGeometry geometry)
    {
        var (x, y) = geometry.GetCenter(bump.Cell);
        var (dx, dy) = MapGeometry.GetDirection(bump.Direction);
        var side = 0.5 - (geometry.TrailWidth / 2);
        var (middleX, middleY) = (x + (dx * side), y + (dy * side));
        return MapGeometry.Text(
            $"M{middleX - (dy * 0.35):0.####} {middleY - (dx * 0.35):0.####}L{middleX + (dy * 0.35):0.####} {middleY + (dx * 0.35):0.####}");
    }

    /// <summary>In the upper right corner of the cell.</summary>
    public static (double X, double Y) GetDot(PositionDto cell, MapGeometry geometry)
    {
        var (x, y) = geometry.GetCenter(cell);
        return (x + 0.5 - (1.5 * geometry.TrailWidth), y - 0.5 + (1.5 * geometry.TrailWidth));
    }

    /// <summary>A point of the last move, this far before the edge of the actor.</summary>
    private static (double X, double Y) GetTip(Trail trail, MapGeometry geometry, double distance)
    {
        var (x, y) = geometry.GetCenter(trail.Cells[^1]);
        var (dx, dy) = GetLastMove(trail, geometry);
        var toCenter = MapGeometry.ArrowEnd + distance;
        return (x - (dx * toCenter), y - (dy * toCenter));
    }

    private static (double X, double Y) GetLastMove(Trail trail, MapGeometry geometry)
    {
        var from = geometry.GetCenter(trail.Cells[^2]);
        var to = geometry.GetCenter(trail.Cells[^1]);
        return (to.X - from.X, to.Y - from.Y);
    }
}
