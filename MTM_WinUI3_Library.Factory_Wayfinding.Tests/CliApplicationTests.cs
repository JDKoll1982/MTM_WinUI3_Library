using System.Text;
using MTM_WinUI3_Library.Factory_Wayfinding.Cli;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using Xunit;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Tests;

public sealed class CliApplicationTests
{
    [Fact]
    public void Validate_ReportsValidAndInvalidMaps()
    {
        using var temp = new TempDirectory();
        var site = TestMaps.CreateSite(temp.Path, "demo", TestMaps.Demo());
        var mapPath = Path.Combine(site, "map.json");

        var valid = Run("validate", mapPath);
        Assert.Equal(0, valid.Code);
        Assert.Contains("Valid map", valid.Out, StringComparison.Ordinal);
        Assert.Contains("revision 1", valid.Out, StringComparison.Ordinal);

        var invalidText = File.ReadAllText(mapPath).Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal);
        File.WriteAllText(mapPath, invalidText, new UTF8Encoding(false));
        var invalid = Run("validate", mapPath);
        Assert.Equal(1, invalid.Code);
        Assert.Contains("$.schemaVersion", invalid.Err, StringComparison.Ordinal);
        Assert.Contains("INVALID_SCHEMA_VERSION", invalid.Err, StringComparison.Ordinal);
        Assert.Contains("Action:", invalid.Err, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateWithRoute_PrintsRouteAndTurns()
    {
        using var temp = new TempDirectory();
        var site = TestMaps.CreateSite(temp.Path, "demo", TestMaps.Demo());
        var mapPath = Path.Combine(site, "map.json");

        var result = Run("validate", mapPath, "F1", "dock", "rack");

        Assert.Equal(0, result.Code);
        Assert.Contains("100 m  dock > bend > mid > rack", result.Out, StringComparison.Ordinal);
        Assert.Contains("01 Head east — Walk 60 m", result.Out, StringComparison.Ordinal);
        Assert.Contains("02 Turn left toward north — Walk 40 m along Aisle 14", result.Out, StringComparison.Ordinal);
    }

    [Fact]
    public void Search_PrintsResultsAndHonoursOptions()
    {
        using var temp = new TempDirectory();
        var site = TestMaps.CreateSite(temp.Path, "demo", TestMaps.Demo());
        var mapPath = Path.Combine(site, "map.json");

        var results = Run("search", mapPath, "Rack");
        Assert.Equal(0, results.Code);
        Assert.Contains("a12  Rack A-12 · Aisle 14 · Bay 3 · Floor 1  [Rack] Die storage", results.Out, StringComparison.Ordinal);
        Assert.Contains("a13  Rack A-13 · Aisle 14 · Bay 4 · Floor 1  [Rack] Spare tooling", results.Out, StringComparison.Ordinal);

        var fromDock = Run("search", mapPath, "Rack A-12", "--from", "d");
        Assert.Equal(0, fromDock.Code);
        Assert.Contains("70.4 m direct", fromDock.Out, StringComparison.Ordinal);

        var limited = Run("search", mapPath, "Rack", "--limit", "1");
        Assert.Equal(0, limited.Code);
        Assert.Contains("a12", limited.Out, StringComparison.Ordinal);
        Assert.DoesNotContain("a13", limited.Out, StringComparison.Ordinal);

        var noFloorMatch = Run("search", mapPath, "Rack", "--floor", "F2");
        Assert.Equal(0, noFloorMatch.Code);
        Assert.Contains("0 results", noFloorMatch.Out, StringComparison.Ordinal);
    }

    [Fact]
    public void Walk_PrintsDirectionsAndSupportsClosuresAndOverrides()
    {
        using var temp = new TempDirectory();
        var site = TestMaps.CreateSite(temp.Path, "demo", TestMaps.Demo());
        var mapPath = Path.Combine(site, "map.json");

        var walk = Run("walk", mapPath, "a12");
        Assert.Equal(0, walk.Code);
        Assert.Contains("100 m  dock > bend > mid > rack", walk.Out, StringComparison.Ordinal);
        Assert.Contains("01 Head east — Walk 60 m", walk.Out, StringComparison.Ordinal);
        Assert.Contains("02 Turn left toward north — Walk 40 m along Aisle 14", walk.Out, StringComparison.Ordinal);
        Assert.Contains("03 Approach point — Rack A-12 · Aisle 14 · Bay 3 · Floor 1", walk.Out, StringComparison.Ordinal);

        var closed = Run("walk", mapPath, "a12", "--close", "mid:bend");
        Assert.Equal(0, closed.Code);
        Assert.Contains("140 m  dock > bend > gate > east > rack", closed.Out, StringComparison.Ordinal);

        var fromNode = Run("walk", mapPath, "a12", "--from-node", "F1:dock");
        Assert.Equal(0, fromNode.Code);
        Assert.Contains("100 m", fromNode.Out, StringComparison.Ordinal);

        var fromGate = Run("walk", mapPath, "a12", "--from", "g");
        Assert.Equal(0, fromGate.Code);
        Assert.Contains("60 m  gate > east > rack", fromGate.Out, StringComparison.Ordinal);

        var missing = Run("walk", mapPath, "missing");
        Assert.Equal(1, missing.Code);
        Assert.Contains("not found", missing.Err, StringComparison.Ordinal);
    }

    [Fact]
    public void Walk_CrossFloor_ReportsWrongFloorWithoutRoute()
    {
        using var temp = new TempDirectory();
        var site = TestMaps.CreateSite(temp.Path, "demo", TestMaps.WithTwoFloors());
        var mapPath = Path.Combine(site, "map.json");

        var result = Run("walk", mapPath, "a13-f2");

        Assert.Equal(1, result.Code);
        Assert.Contains("WrongFloor", result.Err, StringComparison.Ordinal);
        Assert.Contains("Floor 2", result.Err, StringComparison.Ordinal);
        Assert.Equal(string.Empty, result.Out);
    }

    [Fact]
    public void Import_AppendsRowsToNewDraftAndProtectsExistingOutput()
    {
        using var temp = new TempDirectory();
        var site = TestMaps.CreateSite(temp.Path, "demo", TestMaps.Demo());
        var sourcePath = Path.Combine(site, "map.json");
        var rowsPath = Path.Combine(site, "import.csv");
        File.Copy(TestMaps.ImportCsvPath, rowsPath);
        var outputPath = Path.Combine(site, "draft.json");

        var imported = Run("import", sourcePath, rowsPath, outputPath);

        Assert.Equal(0, imported.Code);
        Assert.Contains("Wrote", imported.Out, StringComparison.Ordinal);
        Assert.Contains("revision 2", imported.Out, StringComparison.Ordinal);
        Assert.Contains("9 assets", imported.Out, StringComparison.Ordinal);
        Assert.True(File.Exists(outputPath));
        var draft = FactoryMapJson.Deserialize(File.ReadAllText(outputPath));
        Assert.Equal(2, draft.Revision);
        var added = draft.Assets.Single(asset => asset.Id == "a14");
        Assert.Equal(AssetTypes.Rack, added.Type);
        Assert.Equal("Spare dies", added.Name);
        Assert.Equal("Rack A-14", added.Code);
        Assert.Equal("Aisle 14 · Bay 5", added.Location);
        Assert.Equal("F1", added.FloorId);
        Assert.Equal("mid", added.Node);
        Assert.Equal(65d, added.X, 6);
        Assert.Equal(35d, added.Y, 6);
        Assert.Equal("E", added.ZoneId);
        Assert.Equal("14", added.AisleId);
        Assert.Equal("ERP-A14", added.ErpId);
        Assert.Equal(["dies", "spares"], added.Keywords);
        Assert.Equal(0, Run("validate", outputPath).Code);

        var repeated = Run("import", sourcePath, rowsPath, outputPath);
        Assert.Equal(1, repeated.Code);
        Assert.Contains("already exists", repeated.Err, StringComparison.Ordinal);

        var otherDirectory = Path.Combine(temp.Path, "other");
        Directory.CreateDirectory(otherDirectory);
        var elsewhere = Run("import", sourcePath, rowsPath, Path.Combine(otherDirectory, "draft.json"));
        Assert.Equal(1, elsewhere.Code);
        Assert.Contains("beside", elsewhere.Err, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(otherDirectory, "draft.json")));
    }

    [Fact]
    public void Import_RejectsUnsupportedTypeAndDuplicateIdsWithoutWriting()
    {
        using var temp = new TempDirectory();
        var site = TestMaps.CreateSite(temp.Path, "demo", TestMaps.Demo());
        var sourcePath = Path.Combine(site, "map.json");
        var csvText = File.ReadAllText(TestMaps.ImportCsvPath);

        var badTypeRows = Path.Combine(site, "bad-type.csv");
        File.WriteAllText(badTypeRows, csvText.Replace(",Rack,", ",Forklift,", StringComparison.Ordinal), new UTF8Encoding(false));
        var badTypeOutput = Path.Combine(site, "bad-type.json");
        var badType = Run("import", sourcePath, badTypeRows, badTypeOutput);
        Assert.Equal(1, badType.Code);
        Assert.Contains("Rack, Press or Equipment", badType.Err, StringComparison.Ordinal);
        Assert.False(File.Exists(badTypeOutput));

        var duplicateRows = Path.Combine(site, "duplicate.csv");
        File.WriteAllText(duplicateRows, csvText.Replace("a14,", "a12,", StringComparison.Ordinal), new UTF8Encoding(false));
        var duplicateOutput = Path.Combine(site, "duplicate.json");
        var duplicate = Run("import", sourcePath, duplicateRows, duplicateOutput);
        Assert.Equal(1, duplicate.Code);
        Assert.Contains("DUPLICATE_ID", duplicate.Err, StringComparison.Ordinal);
        Assert.False(File.Exists(duplicateOutput));
    }

    [Fact]
    public void Benchmark_SmallDeterministicRun_Passes()
    {
        var result = Run("benchmark", "--assets", "200", "--nodes", "50", "--iterations", "10");

        Assert.Equal(0, result.Code);
        Assert.Contains("Search", result.Out, StringComparison.Ordinal);
        Assert.Contains("Route", result.Out, StringComparison.Ordinal);
        Assert.Contains("PASS", result.Out, StringComparison.Ordinal);
    }

    [Fact]
    public void HelpAndUnknownCommands_ReturnExpectedExitCodes()
    {
        var help = Run("help");
        Assert.Equal(0, help.Code);
        Assert.Contains("factory-map", help.Out, StringComparison.Ordinal);

        var empty = Run();
        Assert.Equal(1, empty.Code);

        var unknown = Run("nonsense");
        Assert.Equal(2, unknown.Code);
        Assert.Contains("Unknown command", unknown.Err, StringComparison.Ordinal);
    }

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var code = CliApplication.Run(args, stdout, stderr);
        return (code, stdout.ToString(), stderr.ToString());
    }
}
