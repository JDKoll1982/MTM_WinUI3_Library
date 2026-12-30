namespace MTM_WinUI3_Library.Factory_Wayfinding.Core;

public static class WayfindingGeometry
{
    public static double DirectDistanceMetres(double fromX, double fromY, double toX, double toY)
    {
        var dx = toX - fromX;
        var dy = toY - fromY;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    /// <summary>Normalizes an angle difference to (-180, 180].</summary>
    public static double NormalizeSignedDegrees(double degrees)
    {
        if (!double.IsFinite(degrees))
        {
            return double.NaN;
        }

        var value = degrees % 360d;
        if (value > 180d)
        {
            value -= 360d;
        }
        else if (value <= -180d)
        {
            value += 360d;
        }

        return value;
    }

    /// <summary>Normalizes a heading to [0, 360).</summary>
    public static double NormalizeHeading(double degrees)
    {
        if (!double.IsFinite(degrees))
        {
            return double.NaN;
        }

        var value = degrees % 360d;
        if (value < 0d)
        {
            value += 360d;
        }

        return value == -0d ? 0d : value;
    }

    /// <summary>
    /// Heading clockwise from plan up using atan2(dx, -dy). X grows right and Y grows down.
    /// </summary>
    public static double PlanHeadingDegrees(double dx, double dy)
    {
        if (!double.IsFinite(dx) || !double.IsFinite(dy) || (dx == 0d && dy == 0d))
        {
            return double.NaN;
        }

        return NormalizeHeading(Math.Atan2(dx, -dy) * 180d / Math.PI);
    }

    public static string CompassPoint(double headingDegrees)
    {
        if (!double.IsFinite(headingDegrees))
        {
            return "ahead";
        }

        ReadOnlySpan<string> names =
        [
            "north",
            "northeast",
            "east",
            "southeast",
            "south",
            "southwest",
            "west",
            "northwest",
        ];
        var normalized = NormalizeHeading(headingDegrees);
        var index = (int)Math.Floor(((normalized + 22.5d) % 360d) / 45d);
        return names[index];
    }

    public static string FormatMetres(double metres)
    {
        if (!double.IsFinite(metres))
        {
            return "0";
        }

        return Math.Round(metres, 1).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    }
}
