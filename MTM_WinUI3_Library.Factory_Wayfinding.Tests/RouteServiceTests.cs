using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using Xunit;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Tests;

public sealed class RouteServiceTests
{
    [Fact]
    public void R1_DockToRackA12_Returns100MetresWithTurnTextAndApproachEndpoint()
    {
        var map = TestMaps.Demo();
        var service = new Service_Route(map);
        var start = map.Assets.Single(asset => asset.Code == "D-01");
        var target = map.Assets.Single(asset => asset.Id == "a12");

        var result = service.FindRouteToAsset(new Endpoint(start.FloorId, start.Node), target.Id);

        Assert.Equal(RouteStatus.Success, result.Status);
        Assert.True(result.IsSuccess);
        var route = Assert.IsType<Route>(result.Route);
        Assert.Equal(100d, route.Metres, 6);
        Assert.Equal(["dock", "bend", "mid", "rack"], route.Polyline.Select(node => node.Id));
        Assert.Equal(70d, route.Polyline[^1].X, 6);
        Assert.Equal(10d, route.Polyline[^1].Y, 6);

        Assert.Equal(3, route.Steps.Count);
        Assert.Equal("Head east", route.Steps[0].Instruction);
        Assert.Equal("Walk 60 m", route.Steps[0].Detail);
        Assert.Equal(60d, route.Steps[0].Metres, 6);
        Assert.Equal("Turn left toward north", route.Steps[1].Instruction);
        Assert.Equal("Walk 40 m along Aisle 14", route.Steps[1].Detail);
        Assert.Equal(40d, route.Steps[1].Metres, 6);
        Assert.Equal(-90d, route.Steps[1].TurnDegrees, 6);
        Assert.Equal("Approach point", route.Steps[2].Instruction);
        Assert.Equal("Rack A-12 · Aisle 14 · Bay 3 · Floor 1", route.Steps[2].Detail);
        Assert.Equal("Rack A-12 · Aisle 14 · Bay 3 · Floor 1", route.ArrivalText);
        Assert.InRange(route.DirectDistanceMetres, 70.4d, 70.5d);

        var pinDistance = WayfindingGeometry.DirectDistanceMetres(start.X, start.Y, target.X, target.Y);
        Assert.Equal(pinDistance, route.DirectDistanceMetres, 6);

        var endpointRoute = service.FindRoute(new Endpoint("F1", "dock"), new Endpoint("F1", "rack"));
        Assert.Equal(72.11102550927978d, endpointRoute.Route!.DirectDistanceMetres, 6);
    }

    [Fact]
    public void R2_ClosingBendToMid_Yields140Metres_AndClosingGateToBendLeavesNoPath()
    {
        var map = TestMaps.Demo();
        var service = new Service_Route(map);
        var start = new Endpoint("F1", "dock");
        var target = new Endpoint("F1", "rack");
        Assert.Equal(100d, service.FindRoute(start, target).Route!.Metres, 6);

        var edges = map.Floors[0].Edges;
        var bendMid = Array.FindIndex(edges, edge =>
            (edge.A == "bend" && edge.B == "mid") || (edge.A == "mid" && edge.B == "bend"));
        Assert.True(bendMid >= 0);
        edges[bendMid] = edges[bendMid] with { Open = false };

        var detour = service.FindRoute(start, target);
        Assert.Equal(RouteStatus.Success, detour.Status);
        var route = detour.Route!;
        Assert.Equal(140d, route.Metres, 6);
        Assert.Equal(["dock", "bend", "gate", "east", "rack"], route.Polyline.Select(node => node.Id));
        Assert.Equal("Head east", route.Steps[0].Instruction);
        Assert.Equal("Walk 80 m", route.Steps[0].Detail);
        Assert.Equal("Turn left toward north", route.Steps[1].Instruction);
        Assert.Equal("Walk 40 m", route.Steps[1].Detail);
        Assert.Equal("Turn left toward west", route.Steps[2].Instruction);
        Assert.Equal("Walk 20 m along Aisle 14", route.Steps[2].Detail);

        var gateBend = Array.FindIndex(edges, edge =>
            (edge.A == "gate" && edge.B == "bend") || (edge.A == "bend" && edge.B == "gate"));
        Assert.True(gateBend >= 0);
        edges[gateBend] = edges[gateBend] with { Open = false };

        var unreachable = service.FindRoute(start, target);
        Assert.Equal(RouteStatus.Unreachable, unreachable.Status);
        Assert.Null(unreachable.Route);
        Assert.Contains("No open path", unreachable.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void R3_NoStart_SameNode_WrongFloor_AndInvalidTarget_AreDistinct()
    {
        var map = TestMaps.WithTwoFloors();
        var service = new Service_Route(map);

        var noStart = service.FindRoute(null, new Endpoint("F1", "rack"));
        Assert.Equal(RouteStatus.NeedsStart, noStart.Status);
        Assert.Null(noStart.Route);
        Assert.Contains("checkpoint", noStart.Message, StringComparison.OrdinalIgnoreCase);

        var sameNode = service.FindRoute(new Endpoint("F1", "dock"), new Endpoint("F1", "dock"));
        Assert.Equal(RouteStatus.Success, sameNode.Status);
        Assert.Equal(0d, sameNode.Route!.Metres, 6);
        Assert.Equal("dock", Assert.Single(sameNode.Route.Polyline).Id);
        var arrival = Assert.Single(sameNode.Route.Steps);
        Assert.Equal("Arrive", arrival.Kind);
        Assert.Contains("already at", sameNode.Route.ArrivalText, StringComparison.OrdinalIgnoreCase);

        var wrongFloor = service.FindRoute(new Endpoint("F1", "dock"), new Endpoint("F2", "rack"));
        Assert.Equal(RouteStatus.WrongFloor, wrongFloor.Status);
        Assert.Null(wrongFloor.Route);
        Assert.Contains("Floor 2", wrongFloor.Message, StringComparison.Ordinal);

        var invalidTarget = service.FindRoute(new Endpoint("F1", "dock"), new Endpoint("F1", "missing"));
        Assert.Equal(RouteStatus.InvalidTarget, invalidTarget.Status);
        Assert.Null(invalidTarget.Route);
        var unknownFloor = service.FindRoute(new Endpoint("F1", "dock"), new Endpoint("F9", "rack"));
        Assert.Equal(RouteStatus.InvalidTarget, unknownFloor.Status);
        var unknownAsset = service.FindRouteToAsset(new Endpoint("F1", "dock"), "missing");
        Assert.Equal(RouteStatus.InvalidTarget, unknownAsset.Status);
        var invalidStart = service.FindRoute(new Endpoint("F1", "missing"), new Endpoint("F1", "rack"));
        Assert.Equal(RouteStatus.NeedsStart, invalidStart.Status);
    }

    [Fact]
    public void Route_MergesNearCollinearLegs_CallsOutReversal_AndAppliesSurveyOrientation()
    {
        var floor = TestMaps.CustomFloor(
            [new AisleNode("a", 0d, 10d), new AisleNode("b", 10d, 10d), new AisleNode("c", 20d, 9d)],
            [new AisleEdge("a", "b", 10d, true), new AisleEdge("b", "c", 11d, true)],
            width: 30d,
            height: 20d);
        var map = TestMaps.MinimalCustomMap(floor, [TestMaps.CustomAsset("a1", "A1", "F1", "a", 0d, 10d)]);
        var merged = new Service_Route(map).FindRoute(new Endpoint("F1", "a"), new Endpoint("F1", "c"));

        Assert.Equal(RouteStatus.Success, merged.Status);
        Assert.Equal(21d, merged.Route!.Metres, 6);
        Assert.Equal(2, merged.Route.Steps.Count);
        Assert.Equal("Head east", merged.Route.Steps[0].Instruction);
        Assert.Equal("Walk 21 m", merged.Route.Steps[0].Detail);

        var rightFloor = TestMaps.CustomFloor(
            [new AisleNode("a", 0d, 0d), new AisleNode("b", 10d, 0d), new AisleNode("c", 10d, 10d)],
            [new AisleEdge("a", "b", 10d, true), new AisleEdge("b", "c", 10d, true)],
            width: 20d,
            height: 20d);
        var rightMap = TestMaps.MinimalCustomMap(rightFloor, [TestMaps.CustomAsset("a1", "A1", "F1", "a", 0d, 0d)]);
        var right = new Service_Route(rightMap).FindRoute(new Endpoint("F1", "a"), new Endpoint("F1", "c"));
        Assert.Equal("Turn right toward south", right.Route!.Steps[1].Instruction);

        var reversalFloor = TestMaps.CustomFloor(
            [new AisleNode("a", 0d, 10d), new AisleNode("b", 10d, 10d), new AisleNode("c", 9d, 10d)],
            [new AisleEdge("a", "b", 10d, true), new AisleEdge("b", "c", 1d, true)],
            width: 20d,
            height: 20d);
        var reversalMap = TestMaps.MinimalCustomMap(reversalFloor, [TestMaps.CustomAsset("a1", "A1", "F1", "a", 0d, 10d)]);
        var reversal = new Service_Route(reversalMap).FindRoute(new Endpoint("F1", "a"), new Endpoint("F1", "c"));
        Assert.Equal("Turn around toward west", reversal.Route!.Steps[1].Instruction);

        var rotated = TestMaps.Demo();
        rotated = rotated with { Floors = [rotated.Floors[0] with { ClockwiseDegrees = 90d }] };
        var rotatedRoute = new Service_Route(rotated).FindRoute(new Endpoint("F1", "dock"), new Endpoint("F1", "rack"));
        Assert.Equal("Head south", rotatedRoute.Route!.Steps[0].Instruction);
        Assert.Equal(180d, rotatedRoute.Route.Steps[0].HeadingDegrees, 6);
    }

    [Fact]
    public void Route_CancelledToken_Throws()
    {
        var service = new Service_Route(TestMaps.Demo());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(
            () => service.FindRoute(new Endpoint("F1", "dock"), new Endpoint("F1", "rack"), cancellation.Token));
    }
}
