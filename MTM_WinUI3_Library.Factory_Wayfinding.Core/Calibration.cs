namespace MTM_WinUI3_Library.Factory_Wayfinding.Core;

public readonly record struct Anchor(double X, double Y, double Lat, double Lon);

public sealed record CalibrationResidual(double X, double Y, double Lat, double Lon, double ResidualMetres);

public sealed record CalibrationReport(
    Calibration Calibration,
    double Scale,
    double ClockwiseDegrees,
    IReadOnlyList<CalibrationResidual> Residuals,
    double MaximumResidualMetres,
    double ToleranceMetres,
    bool WithinTolerance);

/// <summary>
/// Small-site two-control similarity fit between local floor metres (X east, Y south) and
/// WGS84 latitude/longitude. The fitted rotation is already the drawing-up heading clockwise
/// from true north, so callers must not apply the floor's recorded orientation a second time.
/// </summary>
public sealed class Calibration
{
    private const double MetresPerDegreeLatitude = 6371008.8 * Math.PI / 180d;
    private readonly Anchor origin;
    private readonly double eastFactor;
    private readonly double a;
    private readonly double b;

    public Calibration(Anchor first, Anchor second)
    {
        if (!IsFinite(first) || !IsFinite(second))
        {
            throw new ArgumentException("Survey controls must contain finite local and WGS84 coordinates.");
        }

        origin = first;
        eastFactor = MetresPerDegreeLatitude * Math.Cos(first.Lat * Math.PI / 180d);
        var x = second.X - first.X;
        var y = first.Y - second.Y;
        var east = (second.Lon - first.Lon) * eastFactor;
        var north = (second.Lat - first.Lat) * MetresPerDegreeLatitude;
        var d = (x * x) + (y * y);
        if (!double.IsFinite(d + east + north) ||
            d < 1d ||
            (east * east) + (north * north) < 1d ||
            Math.Abs(first.Lat) >= 89d ||
            Math.Abs(second.Lat) >= 89d ||
            Math.Abs(first.Lon) > 180d ||
            Math.Abs(second.Lon) > 180d ||
            Math.Abs(second.Lon - first.Lon) > 180d)
        {
            throw new ArgumentException("Use distinct local controls away from poles and dateline.");
        }

        a = ((east * x) + (north * y)) / d;
        b = ((north * x) - (east * y)) / d;
    }

    /// <summary>Fitted metres per local unit (normally close to 1 when both controls use metres).</summary>
    public double Scale => Math.Sqrt((a * a) + (b * b));

    /// <summary>Drawing-up heading clockwise from true north implied by the fitted rotation.</summary>
    public double ClockwiseDegrees =>
        WayfindingGeometry.NormalizeHeading(-Math.Atan2(b, a) * 180d / Math.PI);

    public (double Lat, double Lon) ToGeo(double x, double y)
    {
        var u = x - origin.X;
        var v = origin.Y - y;
        var latitude = origin.Lat + (((b * u) + (a * v)) / MetresPerDegreeLatitude);
        var longitude = origin.Lon + (((a * u) - (b * v)) / eastFactor);
        return (latitude, longitude);
    }

    public (double X, double Y) ToLocal(double lat, double lon)
    {
        var east = (lon - origin.Lon) * eastFactor;
        var north = (lat - origin.Lat) * MetresPerDegreeLatitude;
        var d = (a * a) + (b * b);
        return (
            origin.X + (((a * east) + (b * north)) / d),
            origin.Y - (((a * north) - (b * east)) / d));
    }

    /// <summary>
    /// Projects every control with the fitted transform and records its residual in metres.
    /// Independent third and fourth controls expose survey inconsistency.
    /// </summary>
    public IReadOnlyList<CalibrationResidual> ComputeResiduals(IEnumerable<Anchor> controls)
    {
        ArgumentNullException.ThrowIfNull(controls);
        var residuals = new List<CalibrationResidual>();
        foreach (var control in controls)
        {
            if (!IsFinite(control))
            {
                throw new ArgumentException("Survey controls must contain finite local and WGS84 coordinates.", nameof(controls));
            }

            var (latitude, longitude) = ToGeo(control.X, control.Y);
            var east = (longitude - control.Lon) * eastFactor;
            var north = (latitude - control.Lat) * MetresPerDegreeLatitude;
            residuals.Add(new CalibrationResidual(
                control.X,
                control.Y,
                control.Lat,
                control.Lon,
                Math.Sqrt((east * east) + (north * north))));
        }

        return residuals;
    }

    public static CalibrationReport Fit(IReadOnlyList<ControlPoint> controls, double toleranceMetres = 5d)
    {
        ArgumentNullException.ThrowIfNull(controls);
        if (controls.Count < 2)
        {
            throw new ArgumentException("At least two survey controls are required.", nameof(controls));
        }

        if (!double.IsFinite(toleranceMetres) || toleranceMetres <= 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(toleranceMetres), "Tolerance must be a positive finite number of metres.");
        }

        var anchors = new Anchor[controls.Count];
        for (var i = 0; i < controls.Count; i++)
        {
            var point = controls[i];
            if (point is null)
            {
                throw new ArgumentException("Survey controls must not contain null entries.", nameof(controls));
            }

            anchors[i] = new Anchor(point.X, point.Y, point.Lat, point.Lon);
        }

        var calibration = new Calibration(anchors[0], anchors[1]);
        var residuals = calibration.ComputeResiduals(anchors);
        var maximum = residuals.Count == 0 ? 0d : residuals.Max(residual => residual.ResidualMetres);
        return new CalibrationReport(
            calibration,
            calibration.Scale,
            calibration.ClockwiseDegrees,
            residuals,
            maximum,
            toleranceMetres,
            maximum <= toleranceMetres);
    }

    public static CalibrationReport Fit(Floor floor, double toleranceMetres = 5d)
    {
        ArgumentNullException.ThrowIfNull(floor);
        if (floor.ControlPoints is null || floor.ControlPoints.Length == 0)
        {
            throw new ArgumentException("Floor has no survey control points.", nameof(floor));
        }

        return Fit(floor.ControlPoints, toleranceMetres);
    }

    private static bool IsFinite(Anchor anchor) =>
        double.IsFinite(anchor.X) &&
        double.IsFinite(anchor.Y) &&
        double.IsFinite(anchor.Lat) &&
        double.IsFinite(anchor.Lon);
}
