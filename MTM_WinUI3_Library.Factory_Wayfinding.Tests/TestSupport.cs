using System.Text;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Tests;

internal static class TestMaps
{
    private const double MetresPerDegreeLatitude = 6371008.8 * Math.PI / 180d;

    public static string DemoJsonPath => Path.Combine(AppContext.BaseDirectory, "demo.json");

    public static string FloorSvgPath => Path.Combine(AppContext.BaseDirectory, "floor.svg");

    public static string ImportCsvPath => Path.Combine(AppContext.BaseDirectory, "import.csv");

    public static FactoryMap Demo()
    {
        using var stream = File.OpenRead(DemoJsonPath);
        return FactoryMap.ReadDemo(stream);
    }

    public static string CreateSite(string root, string site = "demo", FactoryMap? map = null, string? floorSvg = null)
    {
        var directory = Path.Combine(root, site);
        Directory.CreateDirectory(directory);
        File.WriteAllText(
            Path.Combine(directory, "floor.svg"),
            floorSvg ?? File.ReadAllText(FloorSvgPath),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        if (map is not null)
        {
            File.WriteAllText(
                Path.Combine(directory, "map.json"),
                FactoryMapJson.Serialize(map),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        return directory;
    }

    public static FactoryMap WithTwoFloors()
    {
        var map = Demo();
        var main = map.Floors[0];
        var second = main with { Id = "F2", Name = "Floor 2" };
        var extra = map.Assets[0] with
        {
            Id = "a13-f2",
            FloorId = "F2",
            Code = "Rack B-01",
            Name = "Second floor rack",
        };
        return map with
        {
            Floors = [.. map.Floors, second],
            Assets = [.. map.Assets, extra],
        };
    }

    public static FactoryMap ValidRichMap()
    {
        var map = Demo();
        var floor = map.Floors[0];
        const double rotation = 30d;
        var controls = new ControlPoint[]
        {
            SurveyControl(0d, 0d, rotation),
            SurveyControl(100d, 0d, rotation),
            SurveyControl(0d, 50d, rotation),
        };
        var richFloor = floor with { ClockwiseDegrees = rotation, ControlPoints = controls };
        var assets = map.Assets.ToArray();
        var index = Array.FindIndex(assets, asset => asset.Id == "a12");
        assets[index] = assets[index] with
        {
            Notes = "Keep press clearance clear.",
            Polygon =
            [
                new MapPoint(60d, 4d),
                new MapPoint(68d, 4d),
                new MapPoint(68d, 8d),
                new MapPoint(60d, 8d),
            ],
        };

        return map with { Floors = [richFloor], Assets = assets };
    }

    public static ControlPoint SurveyControl(double x, double y, double clockwiseDegrees)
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

    public static FactoryMap MinimalCustomMap(
        Floor floor,
        Asset[] assets,
        Beacon[]? beacons = null,
        Checkpoint[]? checkpoints = null,
        Building[]? buildings = null) =>
        new(
            FactoryMap.CurrentSchemaVersion,
            1,
            "demo",
            buildings ?? [new Building("B1", "Test plant")],
            [floor],
            assets,
            beacons ?? [],
            checkpoints ?? []);

    public static Floor CustomFloor(
        AisleNode[] nodes,
        AisleEdge[] edges,
        double width = 100d,
        double height = 100d,
        string id = "F1",
        double clockwiseDegrees = 0d,
        Aisle[]? aisles = null) =>
        new(
            id,
            "B1",
            "Floor 1",
            "floor.svg",
            width,
            height,
            "NW",
            clockwiseDegrees,
            [new Zone("Z", "Zone")],
            aisles ?? [new Aisle("A1", "Z")],
            nodes,
            edges);

    public static Asset CustomAsset(
        string id,
        string code,
        string floorId,
        string node,
        double x,
        double y,
        string type = AssetTypes.Rack,
        string? name = null,
        string? location = null,
        string[]? keywords = null,
        string? erpId = null,
        string? aisleId = null) =>
        new(
            id,
            type,
            name ?? $"Asset {id}",
            code,
            location ?? "Test zone",
            floorId,
            node,
            x,
            y,
            keywords ?? [],
            "Z",
            erpId,
            aisleId);
}

internal sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"factory-wayfinding-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
