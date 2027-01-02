using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using Xunit;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Tests;

public sealed class PositionPolicyTests
{
    [Theory]
    [InlineData(false, 1d, false)]
    [InlineData(false, 97d, false)]
    [InlineData(true, 49.9d, true)]
    [InlineData(true, 50d, true)]
    [InlineData(true, 50.1d, false)]
    [InlineData(true, double.NaN, false)]
    [InlineData(true, double.PositiveInfinity, false)]
    [InlineData(true, -1d, false)]
    public void AcceptFix_AcceptsOnlySatelliteWithinAccuracy(bool satellite, double metres, bool expected)
    {
        Assert.Equal(expected, PositionPolicy.AcceptFix(satellite, metres));
    }

    [Fact]
    public void Resolve_PrefersSatelliteThenBeaconThenManual_AndAppliesExpiryAndOverride()
    {
        var now = DateTimeOffset.UnixEpoch;
        PositionSample gps = new(Source.Satellite, "F1", 10d, 50d, now, 5d);
        PositionSample manual = new(Source.Manual, "F1", 10d, 50d, now, CheckpointId: "d");
        PositionSample ble = new(Source.Beacon, "F1", 70d, 30d, now, BeaconId: "b");

        Assert.Equal(gps, PositionPolicy.Resolve([manual, ble, gps], now));
        Assert.Equal(ble, PositionPolicy.Resolve([manual, ble], now));
        Assert.Equal(manual, PositionPolicy.Resolve([manual, ble], now.AddSeconds(9)));
        Assert.Null(PositionPolicy.Resolve([manual, ble], now.AddSeconds(9), Source.Beacon));
        Assert.Equal(manual, PositionPolicy.Resolve([manual, gps], now, Source.Manual));
    }

    [Fact]
    public void SourceEnum_ContainsOnlyApprovedSources()
    {
        Assert.Equal(["Manual", "Beacon", "Satellite"], Enum.GetNames<Source>());
    }

    [Theory]
    [InlineData(Source.Satellite, 15d)]
    [InlineData(Source.Beacon, 8d)]
    public void MaximumAge_ReturnsTheExistingLimitForEachSensor(Source source, double seconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(seconds), PositionPolicy.MaximumAge(source));
    }

    [Fact]
    public void MaximumAge_ReturnsNullForManualCheckIn()
    {
        Assert.Null(PositionPolicy.MaximumAge(Source.Manual));
    }

    [Fact]
    public void MaximumAge_ReturnsNullForAnUndefinedSource_AndResolveStillRejectsIt()
    {
        var now = DateTimeOffset.UnixEpoch;
        PositionSample undefined = new((Source)42, "F1", 10d, 50d, now, CheckpointId: "d");

        Assert.Null(PositionPolicy.MaximumAge((Source)42));
        Assert.Null(PositionPolicy.Resolve([undefined], now));
    }
}
