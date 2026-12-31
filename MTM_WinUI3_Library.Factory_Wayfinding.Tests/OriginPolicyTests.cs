using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using Xunit;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Tests;

public sealed class OriginPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Resolve_AcceptsDemoBeaconB14_WithItsAuthoredApproachNode()
    {
        var map = TestMaps.Demo();
        var sample = new PositionSample(
            Source.Beacon,
            "F1",
            74d,
            30d,
            Now,
            Zone: "Aisle 14",
            BeaconId: "b",
            Rssi: -62d);

        var resolution = OriginPolicy.Resolve(map, sample);

        Assert.True(resolution.Accepted);
        Assert.Equal(new Endpoint("F1", "mid"), resolution.Endpoint);
        Assert.Equal("Beacon · B-14 approx. Aisle 14", resolution.SourceLabel);
        Assert.Equal("E", resolution.Position!.Zone);
        Assert.Null(resolution.Rejection);
    }

    [Fact]
    public void Resolve_DerivesManualCoordinatesFromTheApprovedCheckpoint()
    {
        var map = TestMaps.Demo();
        var sample = new PositionSample(Source.Manual, "F1", 10d, 50d, Now, CheckpointId: "d");

        var resolution = OriginPolicy.Resolve(map, sample);

        Assert.True(resolution.Accepted);
        Assert.Equal(new Endpoint("F1", "dock"), resolution.Endpoint);
        Assert.Equal("Manual · D-01 Receiving dock", resolution.SourceLabel);
        Assert.Equal(10d, resolution.Position!.X);
        Assert.Equal(50d, resolution.Position.Y);
        Assert.Equal("W", resolution.Position.Zone);
    }

    [Fact]
    public void Resolve_KeepsSatelliteAccuracyRuleAndNearestNode()
    {
        var map = TestMaps.Demo();
        var fix = new PositionSample(Source.Satellite, "F1", 10d, 50d, Now, Accuracy: 5d);

        var accepted = OriginPolicy.Resolve(map, fix);
        Assert.True(accepted.Accepted);
        Assert.Equal(new Endpoint("F1", "dock"), accepted.Endpoint);
        Assert.StartsWith("Satellite GPS", accepted.SourceLabel);

        var rejected = OriginPolicy.Resolve(map, fix with { Accuracy = 80d });
        Assert.False(rejected.Accepted);
        Assert.StartsWith("Satellite GPS fix rejected: accuracy", rejected.Rejection);
        Assert.Null(rejected.Endpoint);
    }

    [Fact]
    public void Resolve_RejectsFinitePointsOutsideFloorExtents_AndKeepsBoundaryInside()
    {
        var map = TestMaps.Demo();
        PositionSample[] outside =
        [
            new(Source.Beacon, "F1", 174d, 30d, Now, BeaconId: "b"),
            new(Source.Manual, "F1", 10d, -1d, Now, CheckpointId: "d"),
            new(Source.Satellite, "F1", 10d, 61d, Now, Accuracy: 5d),
        ];

        foreach (var sample in outside)
        {
            var resolution = OriginPolicy.Resolve(map, sample);
            Assert.False(resolution.Accepted);
            Assert.Contains("outside the extents of floor", resolution.Rejection);
            Assert.Null(resolution.Endpoint);
            Assert.Null(resolution.Position);
        }

        var onBoundary = OriginPolicy.Resolve(
            map,
            new PositionSample(Source.Satellite, "F1", 100d, 60d, Now, Accuracy: 5d));
        Assert.True(onBoundary.Accepted);
    }

    [Fact]
    public void Resolve_RejectsSuppliedManualCoordinatesThatDisagreeWithTheCheckpoint()
    {
        var map = TestMaps.Demo();
        var offCheckpoint = new PositionSample(Source.Manual, "F1", 40d, 50d, Now, CheckpointId: "d");

        var rejected = OriginPolicy.Resolve(map, offCheckpoint);

        Assert.False(rejected.Accepted);
        Assert.Contains("supplied coordinates disagree with checkpoint 'D-01'", rejected.Rejection);
        Assert.Null(rejected.Position);
        Assert.Null(rejected.Endpoint);

        var noise = new PositionSample(Source.Manual, "F1", 10.25d, 50.3d, Now, CheckpointId: "d");
        var accepted = OriginPolicy.Resolve(map, noise);
        Assert.True(accepted.Accepted);
        Assert.Equal(10d, accepted.Position!.X);
        Assert.Equal(50d, accepted.Position.Y);
        Assert.Equal(new Endpoint("F1", "dock"), accepted.Endpoint);
    }

    [Fact]
    public void Resolve_RejectsUnknownCheckpointAndCheckpointOnAnotherFloor()
    {
        var map = TestMaps.Demo();
        var unknown = OriginPolicy.Resolve(
            map,
            new PositionSample(Source.Manual, "F1", 10d, 50d, Now, CheckpointId: "nope"));
        Assert.False(unknown.Accepted);
        Assert.Contains("checkpoint 'nope' was not found on this floor", unknown.Rejection);

        var rack = OriginPolicy.Resolve(
            map,
            new PositionSample(Source.Manual, "F1", 70d, 10d, Now, CheckpointId: "a12"));
        Assert.False(rack.Accepted);
        Assert.Contains("checkpoint 'a12' was not found on this floor", rack.Rejection);

        var missing = OriginPolicy.Resolve(
            map,
            new PositionSample(Source.Manual, "F1", 10d, 50d, Now));
        Assert.False(missing.Accepted);
        Assert.Contains("checkpoint identifier is missing", missing.Rejection);

        var twoFloors = TestMaps.WithTwoFloors();
        var otherFloor = OriginPolicy.Resolve(
            twoFloors,
            new PositionSample(Source.Manual, "F2", 10d, 50d, Now, CheckpointId: "d"));
        Assert.False(otherFloor.Accepted);
        Assert.Contains("checkpoint 'd' was not found on this floor", otherFloor.Rejection);
    }

    [Fact]
    public void Resolve_RejectsCheckpointWithUnusablePosition_AndKeepsTheNoNodePrompt()
    {
        var map = TestMaps.Demo();
        var moved = map with
        {
            Assets = map.Assets
                .Select(asset => asset.Id == "d" ? asset with { X = -3d } : asset)
                .ToArray(),
        };
        var unusable = OriginPolicy.Resolve(
            moved,
            new PositionSample(Source.Manual, "F1", 10d, 50d, Now, CheckpointId: "d"));
        Assert.False(unusable.Accepted);
        Assert.Contains("has no usable position on this floor", unusable.Rejection);

        var noNode = map with
        {
            Assets = map.Assets
                .Select(asset => asset.Id == "d" ? asset with { Node = string.Empty } : asset)
                .ToArray(),
        };
        var prompt = OriginPolicy.Resolve(
            noNode,
            new PositionSample(Source.Manual, "F1", 10d, 50d, Now, CheckpointId: "d"));
        Assert.True(prompt.Accepted);
        Assert.Null(prompt.Endpoint);
        Assert.Equal("This checkpoint has no walkable approach point; choose another checkpoint.", prompt.Prompt);
    }

    [Fact]
    public void Resolve_RejectsEveryUnboundOrInvalidBeaconOrigin()
    {
        var map = TestMaps.Demo();

        var nonexistent = OriginPolicy.Resolve(
            map,
            new PositionSample(Source.Beacon, "F1", 74d, 30d, Now, BeaconId: "ghost"));
        Assert.False(nonexistent.Accepted);
        Assert.Contains("beacon 'ghost' does not exist in the loaded map", nonexistent.Rejection);
        Assert.Null(nonexistent.Endpoint);

        var rack = OriginPolicy.Resolve(
            map,
            new PositionSample(Source.Beacon, "F1", 70d, 10d, Now, BeaconId: "a12"));
        Assert.False(rack.Accepted);
        Assert.Contains("asset 'a12' is a Rack, not a beacon", rack.Rejection);
        Assert.Null(rack.Endpoint);

        var missing = OriginPolicy.Resolve(map, new PositionSample(Source.Beacon, "F1", 74d, 30d, Now));
        Assert.False(missing.Accepted);
        Assert.Contains("beacon identifier is missing", missing.Rejection);

        var otherFloor = OriginPolicy.Resolve(
            TestMaps.WithTwoFloors(),
            new PositionSample(Source.Beacon, "F2", 74d, 30d, Now, BeaconId: "b"));
        Assert.False(otherFloor.Accepted);
        Assert.Contains("belongs to floor 'F1', not 'F2'", otherFloor.Rejection);
        Assert.Null(otherFloor.Endpoint);

        var unbound = map with { Beacons = [] };
        var noBinding = OriginPolicy.Resolve(
            unbound,
            new PositionSample(Source.Beacon, "F1", 74d, 30d, Now, BeaconId: "b"));
        Assert.False(noBinding.Accepted);
        Assert.Contains("has no advertisement binding", noBinding.Rejection);
        Assert.Null(noBinding.Endpoint);

        var emptyUuid = map with { Beacons = [map.Beacons[0] with { Uuid = Guid.Empty }] };
        var blankBinding = OriginPolicy.Resolve(
            emptyUuid,
            new PositionSample(Source.Beacon, "F1", 74d, 30d, Now, BeaconId: "b"));
        Assert.False(blankBinding.Accepted);
        Assert.Contains("has no advertisement binding", blankBinding.Rejection);

        var zoneMissing = map with { Floors = [map.Floors[0] with { Zones = [new Zone("W", "West cell")] }] };
        var noZone = OriginPolicy.Resolve(
            zoneMissing,
            new PositionSample(Source.Beacon, "F1", 74d, 30d, Now, BeaconId: "b"));
        Assert.False(noZone.Accepted);
        Assert.Contains("has no assigned zone on this floor", noZone.Rejection);
        Assert.Null(noZone.Endpoint);
    }

    [Fact]
    public void RouteService_ReturnsNeedsStartForARejectedOrigin_AndRoutesAgainAfterAValidOne()
    {
        var map = TestMaps.Demo();
        var route = new Service_Route(map);

        var rejected = OriginPolicy.Resolve(
            map,
            new PositionSample(Source.Beacon, "F1", 74d, 30d, Now, BeaconId: "ghost"));
        Assert.False(rejected.Accepted);
        var noRoute = route.FindRouteToAsset(rejected.Endpoint, "a12", CancellationToken.None);
        Assert.False(noRoute.IsSuccess);
        Assert.Equal(RouteStatus.NeedsStart, noRoute.Status);
        Assert.Null(noRoute.Route);

        var valid = OriginPolicy.Resolve(
            map,
            new PositionSample(Source.Beacon, "F1", 74d, 30d, Now, BeaconId: "b"));
        Assert.True(valid.Accepted);
        var routed = route.FindRouteToAsset(valid.Endpoint, "a12", CancellationToken.None);
        Assert.True(routed.IsSuccess);
        Assert.NotNull(routed.Route);
    }

    [Fact]
    public void Resolve_RejectsNullMapNonFiniteValuesAndUnknownFloor()
    {
        var map = TestMaps.Demo();
        var sample = new PositionSample(Source.Manual, "F1", 10d, 50d, Now, CheckpointId: "d");

        Assert.False(OriginPolicy.Resolve(null, sample).Accepted);
        Assert.False(OriginPolicy.Resolve(map, sample with { X = double.NaN }).Accepted);
        Assert.False(OriginPolicy.Resolve(map, sample with { Y = double.PositiveInfinity }).Accepted);
        Assert.False(OriginPolicy.Resolve(map, sample with { FloorId = "F9" }).Accepted);
        Assert.False(OriginPolicy.Resolve(map, sample with { FloorId = " " }).Accepted);
    }

    [Fact]
    public void Resolve_PromptsInsteadOfRouting_WhenTheBeaconNodeIsMissingOrNoAisleIsNear()
    {
        var map = TestMaps.Demo();
        var nodeMissing = map with
        {
            Assets = map.Assets
                .Select(asset => asset.Id == "b" ? asset with { Node = "ghost-node" } : asset)
                .ToArray(),
        };
        var beacon = OriginPolicy.Resolve(
            nodeMissing,
            new PositionSample(Source.Beacon, "F1", 74d, 30d, Now, BeaconId: "b"));
        Assert.True(beacon.Accepted);
        Assert.Null(beacon.Endpoint);
        Assert.Equal("This beacon has no walkable approach point; choose another checkpoint.", beacon.Prompt);

        var far = OriginPolicy.Resolve(
            map,
            new PositionSample(Source.Satellite, "F1", 55d, 55d, Now, Accuracy: 5d));
        Assert.True(far.Accepted);
        Assert.Null(far.Endpoint);
        Assert.Contains("not within", far.Prompt);
    }

    [Fact]
    public void Resolve_ValidatesBeaconEstimateAgainstTheAssignedZoneTolerance()
    {
        var map = TestMaps.Demo();
        var inside = new PositionSample(Source.Beacon, "F1", 85d, 30d, Now, BeaconId: "b");
        var outside = new PositionSample(Source.Beacon, "F1", 86.5d, 30d, Now, BeaconId: "b");

        var accepted = OriginPolicy.Resolve(map, inside);
        Assert.True(accepted.Accepted);
        Assert.Equal(new Endpoint("F1", "mid"), accepted.Endpoint);

        var rejected = OriginPolicy.Resolve(map, outside);
        Assert.False(rejected.Accepted);
        Assert.Contains("outside its assigned zone", rejected.Rejection);
        Assert.Null(rejected.Endpoint);
    }
}
