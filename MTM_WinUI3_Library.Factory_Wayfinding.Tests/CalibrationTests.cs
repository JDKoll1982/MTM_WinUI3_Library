using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using Xunit;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Tests;

public sealed class CalibrationTests
{
    private const double MetresPerDegreeLatitude = 6371008.8 * Math.PI / 180d;

    [Fact]
    public void RotatedFloorRoundTrip_ReturnsOriginalLocalCoordinate()
    {
        var calibration = new Calibration(new Anchor(0d, 0d, 44d, -88d), new Anchor(100d, 0d, 44.0009d, -88d));

        var geo = calibration.ToGeo(20d, 10d);
        Assert.True(geo.Lat > 44d && geo.Lon > -88d);
        var local = calibration.ToLocal(geo.Lat, geo.Lon);
        Assert.Equal(20d, local.X, 6);
        Assert.Equal(10d, local.Y, 6);
    }

    [Fact]
    public void RejectDuplicateAndNonFiniteControls()
    {
        Assert.Throws<ArgumentException>(() => new Calibration(new Anchor(0d, 0d, 44d, -88d), new Anchor(0d, 0d, 44d, -88d)));
        Assert.Throws<ArgumentException>(() => new Calibration(new Anchor(double.NaN, 0d, 44d, -88d), new Anchor(100d, 0d, 44.0009d, -88d)));
        Assert.Throws<ArgumentException>(() => new Calibration(new Anchor(0d, 0d, 44d, -88d), new Anchor(100d, 0d, double.PositiveInfinity, -88d)));
    }

    [Fact]
    public void M3_FitReportsScaleRotationAndIndependentResiduals()
    {
        const double clockwiseDegrees = 30d;
        var controls = new[]
        {
            GeoControl(0d, 0d, clockwiseDegrees),
            GeoControl(100d, 0d, clockwiseDegrees),
            GeoControl(0d, 80d, clockwiseDegrees),
            GeoControl(100d, 80d, clockwiseDegrees),
        };

        var report = Calibration.Fit(controls, toleranceMetres: 0.5d);

        Assert.Equal(1d, report.Scale, 6);
        Assert.Equal(clockwiseDegrees, report.ClockwiseDegrees, 6);
        Assert.Equal(4, report.Residuals.Count);
        Assert.True(report.MaximumResidualMetres < 1e-3d);
        Assert.True(report.WithinTolerance);

        for (var i = 0; i < controls.Length; i++)
        {
            var local = report.Calibration.ToLocal(controls[i].Lat, controls[i].Lon);
            Assert.Equal(controls[i].X, local.X, 6);
            Assert.Equal(controls[i].Y, local.Y, 6);
        }

        var floor = TestMaps.CustomFloor(
            [new AisleNode("n", 5d, 5d)],
            [],
            clockwiseDegrees: clockwiseDegrees);
        var floorWithControls = floor with { ControlPoints = controls };
        var fromFloor = Calibration.Fit(floorWithControls, toleranceMetres: 0.5d);
        Assert.Equal(clockwiseDegrees, fromFloor.ClockwiseDegrees, 6);
        Assert.Equal(4, fromFloor.Residuals.Count);
        Assert.Equal(floorWithControls.ClockwiseDegrees, fromFloor.ClockwiseDegrees, 6);
    }

    [Fact]
    public void M3_IndependentControlResidual_RejectsInconsistentFit()
    {
        const double clockwiseDegrees = 30d;
        var controls = new[]
        {
            GeoControl(0d, 0d, clockwiseDegrees),
            GeoControl(100d, 0d, clockwiseDegrees),
            GeoControl(0d, 80d, clockwiseDegrees),
            GeoControl(100d, 80d, clockwiseDegrees),
        };
        var perturbed = controls.ToArray();
        perturbed[3] = perturbed[3] with { Lat = perturbed[3].Lat + (50d / MetresPerDegreeLatitude) };

        var report = Calibration.Fit(perturbed, toleranceMetres: 5d);

        Assert.False(report.WithinTolerance);
        Assert.True(report.MaximumResidualMetres > 40d);
        Assert.True(report.Residuals[3].ResidualMetres > 40d);
        Assert.True(report.Residuals[0].ResidualMetres < 1e-3d);
        Assert.True(report.Residuals[1].ResidualMetres < 1e-3d);
        Assert.True(report.Residuals[2].ResidualMetres < 1e-3d);
    }

    [Fact]
    public void Fit_RejectsTooFewControls()
    {
        Assert.Throws<ArgumentException>(() => Calibration.Fit([GeoControl(0d, 0d, 0d)]));
    }

    private static ControlPoint GeoControl(double x, double y, double clockwiseDegrees)
    {
        const double latitude = 44d;
        const double longitude = -88d;
        var eastFactor = MetresPerDegreeLatitude * Math.Cos(latitude * Math.PI / 180d);
        var theta = clockwiseDegrees * Math.PI / 180d;
        var u = x;
        var v = -y;
        var east = (Math.Cos(theta) * u) + (Math.Sin(theta) * v);
        var north = (-Math.Sin(theta) * u) + (Math.Cos(theta) * v);
        return new ControlPoint(
            x,
            y,
            latitude + (north / MetresPerDegreeLatitude),
            longitude + (east / eastFactor));
    }
}
