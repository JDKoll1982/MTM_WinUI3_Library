using System.Text;
using System.Text.Json.Nodes;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using Xunit;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Tests;

public sealed class MapStoreTests
{
    [Fact]
    public void ReadDemo_LoadsFullVersionedMap()
    {
        var map = TestMaps.Demo();

        Assert.Equal(1, map.SchemaVersion);
        Assert.Equal(1, map.Revision);
        Assert.Equal("demo", map.Site);
        Assert.Equal("Training plant", Assert.Single(map.Buildings).Name);
        var floor = Assert.Single(map.Floors);
        Assert.Equal("F1", floor.Id);
        Assert.Equal("NW", floor.Origin);
        Assert.Equal(0d, floor.ClockwiseDegrees);
        Assert.Equal(8, floor.Nodes.Length);
        Assert.Equal(8, floor.Edges.Length);
        Assert.Equal("00112233-4455-4677-8899-aabbccddeeff", Assert.Single(map.Beacons).Uuid.ToString("D"));
        Assert.Equal(8, map.Assets.Length);
        Assert.Equal(2, map.Checkpoints.Length);
    }

    [Fact]
    public async Task LoadAsync_ValidDemo_ReturnsValidatedSnapshot()
    {
        using var temp = new TempDirectory();
        TestMaps.CreateSite(temp.Path, "demo", TestMaps.Demo());
        var store = new Service_FactoryMapStore(temp.Path);

        var map = await store.LoadAsync("demo");

        Assert.Equal(1, map.Revision);
        Assert.Equal("a12", map.Assets[0].Id);
        Assert.Empty(store.Validate(map).Errors);
    }

    [Fact]
    public async Task M1_LoadAsync_MissingSchemaVersion_ReportsFieldIssue()
    {
        using var temp = new TempDirectory();
        var site = TestMaps.CreateSite(temp.Path, "demo");
        var node = JsonNode.Parse(File.ReadAllText(TestMaps.DemoJsonPath))!.AsObject();
        node.Remove("schemaVersion");
        File.WriteAllText(Path.Combine(site, "map.json"), node.ToJsonString(), new UTF8Encoding(false));
        var store = new Service_FactoryMapStore(temp.Path);

        var exception = await Assert.ThrowsAsync<FactoryMapValidationException>(() => store.LoadAsync("demo"));

        var issue = Assert.Single(exception.Issues, item => item.Path == "$.schemaVersion");
        Assert.Equal("JSON_MISSING_PROPERTY", issue.Code);
        Assert.False(string.IsNullOrWhiteSpace(issue.Message));
        Assert.False(string.IsNullOrWhiteSpace(issue.Action));
    }

    [Fact]
    public async Task LoadAsync_UnsupportedSchemaVersion_ReportsFieldIssue()
    {
        using var temp = new TempDirectory();
        var site = TestMaps.CreateSite(temp.Path, "demo");
        var node = JsonNode.Parse(File.ReadAllText(TestMaps.DemoJsonPath))!.AsObject();
        node["schemaVersion"] = 2;
        File.WriteAllText(Path.Combine(site, "map.json"), node.ToJsonString());
        var store = new Service_FactoryMapStore(temp.Path);

        var exception = await Assert.ThrowsAsync<FactoryMapValidationException>(() => store.LoadAsync("demo"));

        var issue = Assert.Single(exception.Issues, item => item.Code == "INVALID_SCHEMA_VERSION");
        Assert.Equal("$.schemaVersion", issue.Path);
        Assert.False(string.IsNullOrWhiteSpace(issue.Action));
    }

    [Fact]
    public async Task LoadAsync_UnknownPropertyAndMissingProperty_ReportJsonPaths()
    {
        using var temp = new TempDirectory();
        var site = TestMaps.CreateSite(temp.Path, "demo");
        var node = JsonNode.Parse(File.ReadAllText(TestMaps.DemoJsonPath))!.AsObject();
        node["assets"]![0]!["unexpected"] = "value";
        node["assets"]![0]!.AsObject().Remove("zoneId");
        File.WriteAllText(Path.Combine(site, "map.json"), node.ToJsonString());
        var store = new Service_FactoryMapStore(temp.Path);

        var exception = await Assert.ThrowsAsync<FactoryMapValidationException>(() => store.LoadAsync("demo"));

        var unknown = Assert.Single(exception.Issues, item => item.Code == "JSON_UNKNOWN_PROPERTY");
        Assert.Equal("$.assets[0].unexpected", unknown.Path);
        Assert.Equal("a12", unknown.RecordId);
        var missing = Assert.Single(exception.Issues, item => item.Code == "JSON_MISSING_PROPERTY");
        Assert.Equal("$.assets[0].zoneId", missing.Path);
        Assert.Equal("a12", missing.RecordId);
    }

    [Fact]
    public async Task LoadAsync_NonFiniteJsonNumber_ReportsFieldIssue()
    {
        using var temp = new TempDirectory();
        var site = TestMaps.CreateSite(temp.Path, "demo");
        var text = File.ReadAllText(TestMaps.DemoJsonPath).Replace("\"width\": 100", "\"width\": 1e400", StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(site, "map.json"), text);
        var store = new Service_FactoryMapStore(temp.Path);

        var exception = await Assert.ThrowsAsync<FactoryMapValidationException>(() => store.LoadAsync("demo"));

        var issue = Assert.Single(exception.Issues, item => item.Path == "$.floors[0].width");
        Assert.Equal("F1", issue.RecordId);
        Assert.False(string.IsNullOrWhiteSpace(issue.Action));
    }

    [Fact]
    public void M1_DuplicateIds_ReportFieldIssues()
    {
        var map = TestMaps.Demo();
        map = map with { Assets = [.. map.Assets, map.Assets[0]] };
        var result = ValidateModel(map);
        var issue = Assert.Single(result.Errors, item => item.Path == "$.assets[8].id");
        Assert.Equal("DUPLICATE_ID", issue.Code);
        Assert.Equal("a12", issue.RecordId);

        var floors = TestMaps.Demo();
        floors = floors with { Floors = [.. floors.Floors, floors.Floors[0]] };
        var floorResult = ValidateModel(floors);
        var floorIssue = Assert.Single(floorResult.Errors, item => item.Path == "$.floors[1].id");
        Assert.Equal("DUPLICATE_ID", floorIssue.Code);
        Assert.Equal("F1", floorIssue.RecordId);

        var checkpoints = TestMaps.Demo();
        var checkpointArray = checkpoints.Checkpoints.ToArray();
        checkpointArray[1] = checkpointArray[1] with { Token = checkpointArray[0].Token };
        var checkpointResult = ValidateModel(checkpoints with { Checkpoints = checkpointArray });
        var tokenIssue = Assert.Single(checkpointResult.Errors, item => item.Path == "$.checkpoints[1].token");
        Assert.Equal("DUPLICATE_ID", tokenIssue.Code);
        Assert.Equal("g", tokenIssue.RecordId);

        var duplicateFloorNodes = TestMaps.Demo();
        var floor = duplicateFloorNodes.Floors[0];
        var nodes = floor.Nodes.ToArray();
        nodes[1] = nodes[1] with { Id = nodes[0].Id };
        var nodeResult = ValidateModel(duplicateFloorNodes with { Floors = [floor with { Nodes = nodes }] });
        Assert.Contains(nodeResult.Errors, item => item.Code == "DUPLICATE_ID" && item.Path == "$.floors[0].nodes[1].id");

        var duplicateEdges = TestMaps.Demo();
        var edgeFloor = duplicateEdges.Floors[0];
        var edges = edgeFloor.Edges.ToArray();
        edges[1] = edges[1] with { A = edges[0].B, B = edges[0].A };
        var edgeResult = ValidateModel(duplicateEdges with { Floors = [edgeFloor with { Edges = edges }] });
        Assert.Contains(edgeResult.Errors, item => item.Code == "DUPLICATE_ID" && item.Path == "$.floors[0].edges[1]");
    }

    [Theory]
    [InlineData("../floor.svg")]
    [InlineData("https://example.com/floor.svg")]
    [InlineData(@"C:\floor.svg")]
    [InlineData("floor.gif")]
    public void M1_ExternalOrUnsupportedPlan_ReportsFieldIssue(string plan)
    {
        var map = TestMaps.Demo();
        var floor = map.Floors[0] with { Plan = plan };
        var result = ValidateModel(map with { Floors = [floor] });

        var issue = Assert.Single(result.Errors, item => item.Path == "$.floors[0].plan");
        Assert.Equal("EXTERNAL_PLAN", issue.Code);
        Assert.Equal("F1", issue.RecordId);
        Assert.False(string.IsNullOrWhiteSpace(issue.Action));
    }

    [Fact]
    public void Validate_MissingOrUnsafePlan_ReportsFieldIssue()
    {
        var missing = TestMaps.Demo();
        missing = missing with { Floors = [missing.Floors[0] with { Plan = "missing.svg" }] };
        var missingResult = ValidateModel(missing);
        Assert.Contains(missingResult.Errors, item => item.Code == "MISSING_PLAN" && item.Path == "$.floors[0].plan" && item.RecordId == "F1");

        using var temp = new TempDirectory();
        var site = TestMaps.CreateSite(temp.Path, "demo", map: null, floorSvg: "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>");
        var store = new Service_FactoryMapStore(temp.Path);
        var unsafeResult = store.ValidateInDirectory(TestMaps.Demo(), site);
        Assert.Contains(unsafeResult.Errors, item => item.Code == "UNSAFE_PLAN" && item.Path == "$.floors[0].plan" && item.RecordId == "F1");
    }

    [Fact]
    public void M1_InvalidFloorAndReferences_ReportFieldIssues()
    {
        var map = TestMaps.Demo();
        var assets = map.Assets.ToArray();
        assets[0] = assets[0] with { FloorId = "F9" };
        var floorResult = ValidateModel(map with { Assets = assets });
        var floorIssue = Assert.Single(floorResult.Errors, item => item.Path == "$.assets[0].floorId");
        Assert.Equal("UNKNOWN_FLOOR", floorIssue.Code);
        Assert.Equal("a12", floorIssue.RecordId);

        var badNode = TestMaps.Demo();
        var badNodeAssets = badNode.Assets.ToArray();
        badNodeAssets[0] = badNodeAssets[0] with { Node = "nowhere" };
        var nodeResult = ValidateModel(badNode with { Assets = badNodeAssets });
        Assert.Contains(nodeResult.Errors, item => item.Code == "UNKNOWN_NODE" && item.Path == "$.assets[0].node" && item.RecordId == "a12");

        var badZone = TestMaps.Demo();
        var badZoneAssets = badZone.Assets.ToArray();
        badZoneAssets[0] = badZoneAssets[0] with { ZoneId = "Z9" };
        var zoneResult = ValidateModel(badZone with { Assets = badZoneAssets });
        Assert.Contains(zoneResult.Errors, item => item.Code == "UNKNOWN_ZONE" && item.Path == "$.assets[0].zoneId" && item.RecordId == "a12");

        var badAisle = TestMaps.Demo();
        var badAisleAssets = badAisle.Assets.ToArray();
        var pressIndex = Array.FindIndex(badAisleAssets, asset => asset.Id == "p4");
        badAisleAssets[pressIndex] = badAisleAssets[pressIndex] with { AisleId = "14" };
        var aisleResult = ValidateModel(badAisle with { Assets = badAisleAssets });
        Assert.Contains(aisleResult.Errors, item => item.Code == "INVALID_AISLE" && item.Path == $"$.assets[{pressIndex}].aisleId" && item.RecordId == "p4");

        var badBuilding = TestMaps.Demo();
        badBuilding = badBuilding with { Floors = [badBuilding.Floors[0] with { BuildingId = "B9" }] };
        var buildingResult = ValidateModel(badBuilding);
        Assert.Contains(buildingResult.Errors, item => item.Code == "UNKNOWN_BUILDING" && item.Path == "$.floors[0].buildingId" && item.RecordId == "F1");
    }

    [Fact]
    public void M1_NonFiniteMeasurements_EachReportFieldIssue()
    {
        var widthMap = TestMaps.Demo();
        widthMap = widthMap with { Floors = [widthMap.Floors[0] with { Width = double.NaN }] };
        var widthIssue = Assert.Single(ValidateModel(widthMap).Errors, item => item.Path == "$.floors[0].width");
        Assert.Equal("NON_FINITE_NUMBER", widthIssue.Code);
        Assert.Equal("F1", widthIssue.RecordId);

        var heightMap = TestMaps.Demo();
        heightMap = heightMap with { Floors = [heightMap.Floors[0] with { Height = double.PositiveInfinity }] };
        Assert.Contains(ValidateModel(heightMap).Errors, item => item.Code == "NON_FINITE_NUMBER" && item.Path == "$.floors[0].height");

        var edgeMap = TestMaps.Demo();
        var edgeFloor = edgeMap.Floors[0];
        var edges = edgeFloor.Edges.ToArray();
        edges[0] = edges[0] with { Metres = double.NaN };
        var edgeIssue = Assert.Single(ValidateModel(edgeMap with { Floors = [edgeFloor with { Edges = edges }] }).Errors, item => item.Path == "$.floors[0].edges[0].metres");
        Assert.Equal("NON_FINITE_NUMBER", edgeIssue.Code);
        Assert.Equal("dock-bend", edgeIssue.RecordId);

        var nodeMap = TestMaps.Demo();
        var nodeFloor = nodeMap.Floors[0];
        var nodes = nodeFloor.Nodes.ToArray();
        nodes[0] = nodes[0] with { X = double.PositiveInfinity };
        var nodeIssue = Assert.Single(ValidateModel(nodeMap with { Floors = [nodeFloor with { Nodes = nodes }] }).Errors, item => item.Path == "$.floors[0].nodes[0].x");
        Assert.Equal("NON_FINITE_NUMBER", nodeIssue.Code);
        Assert.Equal("dock", nodeIssue.RecordId);

        var assetMap = TestMaps.Demo();
        var assets = assetMap.Assets.ToArray();
        assets[0] = assets[0] with { X = double.NaN };
        var assetIssue = Assert.Single(ValidateModel(assetMap with { Assets = assets }).Errors, item => item.Path == "$.assets[0].x");
        Assert.Equal("NON_FINITE_NUMBER", assetIssue.Code);
        Assert.Equal("a12", assetIssue.RecordId);

        var orientationMap = TestMaps.Demo();
        orientationMap = orientationMap with { Floors = [orientationMap.Floors[0] with { ClockwiseDegrees = double.NaN }] };
        Assert.Contains(ValidateModel(orientationMap).Errors, item => item.Code == "NON_FINITE_NUMBER" && item.Path == "$.floors[0].clockwiseDegrees");
    }

    [Fact]
    public void Validate_GeometryAndBoundsErrors_ReportFieldIssues()
    {
        var map = TestMaps.Demo();
        var assets = map.Assets.ToArray();
        assets[0] = assets[0] with { X = 101d };
        var bounds = ValidateModel(map with { Assets = assets });
        Assert.Contains(bounds.Errors, item => item.Code == "OUT_OF_BOUNDS" && item.Path == "$.assets[0]" && item.RecordId == "a12");

        var floor = map.Floors[0];
        var shortEdges = floor.Edges.ToArray();
        shortEdges[0] = shortEdges[0] with { Metres = 1d };
        var shortResult = ValidateModel(map with { Floors = [floor with { Edges = shortEdges }] });
        var shortIssue = Assert.Single(shortResult.Errors, item => item.Code == "EDGE_TOO_SHORT");
        Assert.Equal("$.floors[0].edges[0].metres", shortIssue.Path);
        Assert.Equal("dock-bend", shortIssue.RecordId);

        var selfEdges = floor.Edges.ToArray();
        selfEdges[0] = selfEdges[0] with { B = selfEdges[0].A };
        Assert.Contains(ValidateModel(map with { Floors = [floor with { Edges = selfEdges }] }).Errors, item => item.Code == "INVALID_EDGE" && item.Path == "$.floors[0].edges[0]");

        var unknownEdges = floor.Edges.ToArray();
        unknownEdges[0] = unknownEdges[0] with { A = "missing" };
        Assert.Contains(ValidateModel(map with { Floors = [floor with { Edges = unknownEdges }] }).Errors, item => item.Code == "UNKNOWN_NODE" && item.Path == "$.floors[0].edges[0].a");
    }

    [Fact]
    public void Validate_AssetShapeAndPolygonErrors_ReportFieldIssues()
    {
        var map = TestMaps.Demo();
        var assets = map.Assets.ToArray();
        assets[0] = assets[0] with { Type = "Forklift" };
        Assert.Contains(ValidateModel(map with { Assets = assets }).Errors, item => item.Code == "INVALID_ASSET_TYPE" && item.Path == "$.assets[0].type");

        assets[0] = map.Assets[0] with { Keywords = null! };
        Assert.Contains(ValidateModel(map with { Assets = assets }).Errors, item => item.Code == "MISSING_ARRAY" && item.Path == "$.assets[0].keywords");

        assets[0] = map.Assets[0] with
        {
            Polygon =
            [
                new MapPoint(60d, 4d),
                new MapPoint(68d, 8d),
                new MapPoint(60d, 8d),
                new MapPoint(68d, 4d),
            ],
        };
        var polygonResult = ValidateModel(map with { Assets = assets });
        Assert.Contains(polygonResult.Errors, item => item.Code == "INVALID_POLYGON" && item.Path == "$.assets[0].polygon" && item.RecordId == "a12");

        var floor = map.Floors[0] with { Origin = "NE" };
        Assert.Contains(ValidateModel(map with { Floors = [floor] }).Errors, item => item.Code == "INVALID_ORIGIN" && item.Path == "$.floors[0].origin");

        var oneControl = map.Floors[0] with { ControlPoints = [new ControlPoint(0d, 0d, 44d, -88d)] };
        Assert.Contains(ValidateModel(map with { Floors = [oneControl] }).Errors, item => item.Code == "INVALID_CALIBRATION" && item.Path == "$.floors[0].controlPoints");
    }

    [Fact]
    public void Validate_Bindings_ReportFieldIssues()
    {
        var map = TestMaps.Demo();
        var missingBeacon = ValidateModel(map with { Beacons = [] });
        Assert.Contains(missingBeacon.Errors, item => item.Code == "MISSING_BINDING" && item.RecordId == "b");

        var wrongBeacon = ValidateModel(map with { Beacons = [map.Beacons[0] with { AssetId = "d" }] });
        Assert.Contains(wrongBeacon.Errors, item => item.Code == "INVALID_BINDING" && item.Path == "$.beacons[0].assetId" && item.RecordId == "d");

        var emptyUuid = ValidateModel(map with { Beacons = [map.Beacons[0] with { Uuid = Guid.Empty }] });
        Assert.Contains(emptyUuid.Errors, item => item.Code == "INVALID_BINDING" && item.Path == "$.beacons[0].uuid" && item.RecordId == "b");

        var missingCheckpoint = ValidateModel(map with { Checkpoints = [map.Checkpoints[0]] });
        Assert.Contains(missingCheckpoint.Errors, item => item.Code == "MISSING_BINDING" && item.RecordId == "g");
    }

    [Fact]
    public void Validate_SurveyControls_ReportOrientationWarningAndAmbiguousResiduals()
    {
        var rotated = TestMaps.ValidRichMap();
        var floor = rotated.Floors[0] with { ClockwiseDegrees = 0d };
        var warningResult = ValidateModel(rotated with { Floors = [floor] });
        Assert.True(warningResult.IsValid);
        var warning = Assert.Single(warningResult.Issues, item => item.Code == "CALIBRATION_ORIENTATION");
        Assert.Equal(FactoryMapIssueSeverity.Warning, warning.Severity);
        Assert.Equal("$.floors[0].clockwiseDegrees", warning.Path);
        Assert.Equal("F1", warning.RecordId);

        var controls = floor.ControlPoints!.ToArray();
        controls[2] = controls[2] with { Lat = controls[2].Lat + 0.0005d };
        var inconsistentResult = ValidateModel(rotated with { Floors = [floor with { ControlPoints = controls }] });
        Assert.False(inconsistentResult.IsValid);
        var ambiguous = Assert.Single(inconsistentResult.Errors, item => item.Code == "CALIBRATION_AMBIGUOUS");
        Assert.Equal("$.floors[0].controlPoints", ambiguous.Path);
        Assert.Equal("F1", ambiguous.RecordId);
    }

    [Fact]
    public async Task SaveAsync_RoundTripsAllSupportedFieldsAndRetainsPreviousRevision()
    {
        using var temp = new TempDirectory();
        TestMaps.CreateSite(temp.Path, "demo");
        var store = new Service_FactoryMapStore(temp.Path);
        var map = TestMaps.ValidRichMap();

        var saved = await store.SaveAsync(map, expectedRevision: 0);

        Assert.Equal(1, saved.Revision);
        var mapPath = Path.Combine(temp.Path, "demo", "map.json");
        var backupPath = Path.Combine(temp.Path, "demo", "map.previous.json");
        Assert.True(File.Exists(mapPath));
        Assert.False(File.Exists(backupPath));

        var loaded = await store.LoadAsync("demo");
        var serialized = FactoryMapJson.Serialize(loaded);
        Assert.Equal(FactoryMapJson.Serialize(map), serialized);
        Assert.Contains("\"aisleId\": null", serialized, StringComparison.Ordinal);
        var floor = loaded.Floors[0];
        Assert.Equal(30d, floor.ClockwiseDegrees, 6);
        Assert.NotNull(floor.ControlPoints);
        Assert.Equal(3, floor.ControlPoints!.Length);
        Assert.Equal(50d, floor.ControlPoints[2].Y);
        Assert.Equal(30d, Calibration.Fit(floor, 0.5d).ClockwiseDegrees, 6);
        var asset = loaded.Assets.Single(item => item.Id == "a12");
        Assert.Equal("Keep press clearance clear.", asset.Notes);
        Assert.Equal("ERP-A12", asset.ErpId);
        Assert.NotNull(asset.Polygon);
        Assert.Equal(4, asset.Polygon!.Length);
        Assert.Equal(60d, asset.Polygon[0].X);
        Assert.Equal("14", asset.AisleId);
        Assert.Null(loaded.Assets.Single(item => item.Id == "p4").AisleId);

        var second = loaded with { Revision = 2 };
        await store.SaveAsync(second, expectedRevision: 1);
        Assert.True(File.Exists(backupPath));
        var backup = FactoryMapJson.Deserialize(File.ReadAllText(backupPath));
        Assert.Equal(1, backup.Revision);
        Assert.Equal(FactoryMapJson.Serialize(loaded), FactoryMapJson.Serialize(backup));
        Assert.Equal(2, (await store.LoadAsync("demo")).Revision);

        var third = second with { Revision = 3 };
        await store.SaveAsync(third, expectedRevision: 2);
        var backupAfterThird = FactoryMapJson.Deserialize(File.ReadAllText(backupPath));
        Assert.Equal(2, backupAfterThird.Revision);
        Assert.Equal(3, (await store.LoadAsync("demo")).Revision);
    }

    [Fact]
    public async Task M4_FailedSave_LeavesPreviousRevisionReadableAndUnchanged()
    {
        using var temp = new TempDirectory();
        TestMaps.CreateSite(temp.Path, "demo");
        var store = new Service_FactoryMapStore(temp.Path);
        await store.SaveAsync(TestMaps.Demo(), expectedRevision: 0);
        var mapPath = Path.Combine(temp.Path, "demo", "map.json");
        var originalBytes = File.ReadAllBytes(mapPath);

        var invalid = TestMaps.Demo() with { Revision = 2 };
        var assets = invalid.Assets.ToArray();
        assets[0] = assets[0] with { FloorId = "F9" };
        invalid = invalid with { Assets = assets };

        var exception = await Assert.ThrowsAsync<FactoryMapValidationException>(
            () => store.SaveAsync(invalid, expectedRevision: 1));

        Assert.Contains(exception.Issues, issue => issue.Code == "UNKNOWN_FLOOR");
        Assert.Equal(originalBytes, File.ReadAllBytes(mapPath));
        Assert.Empty(Directory.GetFiles(Path.Combine(temp.Path, "demo"), ".map.*.tmp"));
        var loaded = await store.LoadAsync("demo");
        Assert.Equal(1, loaded.Revision);
        Assert.Equal("a12", loaded.Assets[0].Id);
    }

    [Fact]
    public async Task M4_StaleRevision_ThrowsConflictBeforeReplacingFile()
    {
        using var temp = new TempDirectory();
        TestMaps.CreateSite(temp.Path, "demo");
        var store = new Service_FactoryMapStore(temp.Path);
        await store.SaveAsync(TestMaps.Demo(), expectedRevision: 0);
        await store.SaveAsync(TestMaps.Demo() with { Revision = 2 }, expectedRevision: 1);
        var mapPath = Path.Combine(temp.Path, "demo", "map.json");
        var before = File.ReadAllBytes(mapPath);

        var exception = await Assert.ThrowsAsync<FactoryMapRevisionConflictException>(
            () => store.SaveAsync(TestMaps.Demo() with { Revision = 3 }, expectedRevision: 1));

        Assert.Equal(1, exception.ExpectedRevision);
        Assert.Equal(2, exception.ActualRevision);
        Assert.Equal(before, File.ReadAllBytes(mapPath));
        Assert.Equal(2, (await store.LoadAsync("demo")).Revision);
    }

    [Fact]
    public async Task SaveAsync_RevisionSequenceMismatch_RejectedWithoutWriting()
    {
        using var temp = new TempDirectory();
        TestMaps.CreateSite(temp.Path, "demo");
        var store = new Service_FactoryMapStore(temp.Path);
        await store.SaveAsync(TestMaps.Demo(), expectedRevision: 0);
        var mapPath = Path.Combine(temp.Path, "demo", "map.json");
        var before = File.ReadAllBytes(mapPath);

        var exception = await Assert.ThrowsAsync<FactoryMapValidationException>(
            () => store.SaveAsync(TestMaps.Demo() with { Revision = 5 }, expectedRevision: 1));

        Assert.Contains(exception.Issues, issue => issue.Code == "REVISION_SEQUENCE" && issue.Path == "$.revision");
        Assert.Equal(before, File.ReadAllBytes(mapPath));
    }

    [Fact]
    public async Task SaveAsync_Cancelled_LeavesPreviousRevisionUnchanged()
    {
        using var temp = new TempDirectory();
        TestMaps.CreateSite(temp.Path, "demo");
        var store = new Service_FactoryMapStore(temp.Path);
        await store.SaveAsync(TestMaps.Demo(), expectedRevision: 0);
        var mapPath = Path.Combine(temp.Path, "demo", "map.json");
        var before = File.ReadAllBytes(mapPath);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => store.SaveAsync(TestMaps.Demo() with { Revision = 2 }, expectedRevision: 1, cancellation.Token));

        Assert.Equal(before, File.ReadAllBytes(mapPath));
        Assert.Empty(Directory.GetFiles(Path.Combine(temp.Path, "demo"), ".map.*.tmp"));
    }

    private static FactoryMapValidationResult ValidateModel(FactoryMap map)
    {
        using var temp = new TempDirectory();
        var site = TestMaps.CreateSite(temp.Path, "demo", map: null);
        var store = new Service_FactoryMapStore(temp.Path);
        return store.ValidateInDirectory(map, site);
    }
}
