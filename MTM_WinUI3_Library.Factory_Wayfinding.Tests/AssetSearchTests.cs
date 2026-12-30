using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using Xunit;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Tests;

public sealed class AssetSearchTests
{
    [Theory]
    [InlineData("Rack A-12", "a12")]
    [InlineData("Die storage", "a12")]
    [InlineData("Equipment", "eq")]
    [InlineData("Zone", "z")]
    [InlineData("Bay 4", "a13")]
    [InlineData("stamping", "a12")]
    [InlineData("BAY 3", "a12")]
    [InlineData("erp-A12", "a12")]
    [InlineData("maintenance", "eq")]
    public void S1_SearchMatchesEverySupportedFieldIndependently(string term, string expectedId)
    {
        var results = new Service_AssetSearch(TestMaps.Demo()).Search(term);

        Assert.Equal(expectedId, Assert.Single(results).Id);
    }

    [Fact]
    public void S1_TypeFieldRanksExactBeforeNamePrefixBeforeSubstring()
    {
        var results = new Service_AssetSearch(TestMaps.Demo()).Search("Press");

        Assert.Equal(["p4", "z", "eq"], results.Select(result => result.Id));
    }

    [Fact]
    public void S1_SearchDoesNotMatchAcrossFieldBoundaries()
    {
        var results = new Service_AssetSearch(TestMaps.Demo()).Search("RackAisle");

        Assert.Empty(results);
    }

    [Fact]
    public void S1_RanksExactBeforePrefixBeforeSubstring_AndTiesByCodeThenId()
    {
        var floor = TestMaps.CustomFloor(
            [new AisleNode("n", 5d, 5d)],
            []);
        var assets = new Asset[]
        {
            TestMaps.CustomAsset("contains", "x-alpha", "F1", "n", 5d, 5d, name: "Substring"),
            TestMaps.CustomAsset("prefix2", "alpha-b", "F1", "n", 5d, 5d, name: "Prefix b"),
            TestMaps.CustomAsset("exact", "alpha", "F1", "n", 5d, 5d, name: "Exact"),
            TestMaps.CustomAsset("prefix1", "alpha-a", "F1", "n", 5d, 5d, name: "Prefix a"),
        };
        var map = TestMaps.MinimalCustomMap(floor, assets);

        var results = new Service_AssetSearch(map).Search("alpha");

        Assert.Equal(["exact", "prefix1", "prefix2", "contains"], results.Select(result => result.Id));

        var tieFloor = TestMaps.CustomFloor([new AisleNode("n", 5d, 5d)], []);
        var tieAssets = new Asset[]
        {
            TestMaps.CustomAsset("b-id", "Same Code", "F1", "n", 5d, 5d),
            TestMaps.CustomAsset("a-id", "Same Code", "F1", "n", 5d, 5d),
        };
        var tieResults = new Service_AssetSearch(TestMaps.MinimalCustomMap(tieFloor, tieAssets)).Search("Same Code");
        Assert.Equal(["a-id", "b-id"], tieResults.Select(result => result.Id));
    }

    [Fact]
    public void S1_FloorFilterAndLimitRestrictResults()
    {
        var map = TestMaps.WithTwoFloors();
        var service = new Service_AssetSearch(map);

        var all = service.Search("Rack");
        Assert.Equal(["a12", "a13", "a13-f2"], all.Select(result => result.Id));

        var floor2 = service.Search("Rack", new SearchOptions(FloorId: "F2"));
        Assert.Equal("a13-f2", Assert.Single(floor2).Id);
        Assert.Equal("Floor 2", floor2[0].FloorName);

        var limited = service.Search("Rack", new SearchOptions(Limit: 1));
        Assert.Equal("a12", Assert.Single(limited).Id);

        Assert.Empty(service.Search("Rack", new SearchOptions(Limit: 0)));
    }

    [Fact]
    public void S1_ResultsDeriveLocationTextTypeFloorNameAndSameFloorDistance()
    {
        var map = TestMaps.Demo();
        var service = new Service_AssetSearch(map);
        var origin = new PositionSample(
            Source.Manual,
            "F1",
            10d,
            50d,
            DateTimeOffset.UnixEpoch,
            CheckpointId: "d");

        var result = Assert.Single(service.Search("Rack A-12", new SearchOptions(Origin: origin)));

        Assert.Equal("Rack", result.Type);
        Assert.Equal("Floor 1", result.FloorName);
        Assert.Equal("Rack A-12 · Aisle 14 · Bay 3 · Floor 1", result.LocationText.ToString());
        Assert.NotNull(result.DistanceMetres);
        Assert.InRange(result.DistanceMetres!.Value, 70.35d, 70.50d);

        var twoFloors = new Service_AssetSearch(TestMaps.WithTwoFloors());
        var wrongFloorOrigin = origin with { FloorId = "F2" };
        var noDistance = Assert.Single(twoFloors.Search("Rack A-12", new SearchOptions(Origin: wrongFloorOrigin)));
        Assert.Null(noDistance.DistanceMetres);

        var noOrigin = Assert.Single(service.Search("Rack A-12"));
        Assert.Null(noOrigin.DistanceMetres);
    }

    [Fact]
    public void Search_EmptyQuery_ReturnsEmpty()
    {
        var service = new Service_AssetSearch(TestMaps.Demo());

        Assert.Empty(service.Search(string.Empty));
        Assert.Empty(service.Search("   "));
    }

    [Fact]
    public void Search_CancelledToken_Throws()
    {
        var service = new Service_AssetSearch(TestMaps.Demo());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() => service.Search("Rack", cancellationToken: cancellation.Token));
    }
}
