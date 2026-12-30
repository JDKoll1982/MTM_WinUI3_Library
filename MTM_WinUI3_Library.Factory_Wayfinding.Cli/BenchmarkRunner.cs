using System.Diagnostics;
using System.Globalization;
using System.Text;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Cli;

internal static class BenchmarkRunner
{
    private const int Seed = 161;
    private const double TargetLoadMs = 1000d;
    private const double TargetSearchMs = 100d;
    private const double TargetRouteMs = 50d;

    public static int Run(int assetCount, int nodeCount, int iterations, TextWriter stdout, TextWriter stderr)
    {
        var map = CreateMap(assetCount, nodeCount, out var startNodeId, out var endNodeId);

        var search = new Service_AssetSearch(map);
        var routeService = new Service_Route(map);
        var queries = BuildQueries(assetCount);

        var warmup = Math.Min(20, iterations);
        for (var i = 0; i < warmup; i++)
        {
            search.Search(queries[i % queries.Length], new SearchOptions(Limit: 50));
            _ = routeService.FindRoute(new Endpoint("F1", startNodeId), new Endpoint("F1", endNodeId));
        }

        var searchSamples = new List<double>(iterations);
        var searchStartAllocated = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < iterations; i++)
        {
            var query = queries[i % queries.Length];
            var started = Stopwatch.GetTimestamp();
            _ = search.Search(query, new SearchOptions(Limit: 50));
            searchSamples.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }

        var searchAllocatedPerOp = (GC.GetAllocatedBytesForCurrentThread() - searchStartAllocated) / (double)iterations;

        var routeSamples = new List<double>(iterations);
        var routeStartAllocated = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < iterations; i++)
        {
            var started = Stopwatch.GetTimestamp();
            var result = routeService.FindRoute(new Endpoint("F1", startNodeId), new Endpoint("F1", endNodeId));
            routeSamples.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            if (!result.IsSuccess)
            {
                stderr.WriteLine($"Benchmark route failed: {result.Status} {result.Message}");
                return 1;
            }
        }

        var routeAllocatedPerOp = (GC.GetAllocatedBytesForCurrentThread() - routeStartAllocated) / (double)iterations;

        var tempRoot = Path.Combine(Path.GetTempPath(), $"factory-wayfinding-benchmark-{Guid.NewGuid():N}");
        var siteRoot = tempRoot;
        var siteDirectory = Path.Combine(siteRoot, "benchmark");
        try
        {
            Directory.CreateDirectory(siteDirectory);
            File.WriteAllText(
                Path.Combine(siteDirectory, "floor.svg"),
                "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 100 100\"><rect width=\"100\" height=\"100\" fill=\"#ffffff\"/></svg>",
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            var validation = FactoryMapValidator.Validate(map, siteDirectory);
            if (!validation.IsValid)
            {
                foreach (var issue in validation.Errors)
                {
                    stderr.WriteLine($"Benchmark map invalid: {issue.Code} {issue.Path} {issue.Message}");
                }

                return 1;
            }

            File.WriteAllText(
                Path.Combine(siteDirectory, "map.json"),
                FactoryMapJson.Serialize(map),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            var store = new Service_FactoryMapStore(siteRoot);
            for (var i = 0; i < Math.Min(3, iterations); i++)
            {
                _ = store.LoadAsync("benchmark").GetAwaiter().GetResult();
            }

            var loadSamplesCount = Math.Min(iterations, 20);
            var loadSamples = new List<double>(loadSamplesCount);
            var loadStartAllocated = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < loadSamplesCount; i++)
            {
                var started = Stopwatch.GetTimestamp();
                _ = store.LoadAsync("benchmark").GetAwaiter().GetResult();
                loadSamples.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }

            var loadAllocatedPerOp = (GC.GetAllocatedBytesForCurrentThread() - loadStartAllocated) / (double)loadSamplesCount;

            stdout.WriteLine(
                $"Benchmark data: {assetCount} assets, {nodeCount} nodes, seed {Seed}, iterations {iterations}, load samples {loadSamplesCount}.");
            var loadStats = Stats(loadSamples);
            var searchStats = Stats(searchSamples);
            var routeStats = Stats(routeSamples);
            var loadPass = loadStats.P95 < TargetLoadMs;
            var searchPass = searchStats.P95 < TargetSearchMs;
            var routePass = routeStats.P95 < TargetRouteMs;
            stdout.WriteLine(FormatLine("Load", loadStats, loadAllocatedPerOp, TargetLoadMs, loadPass));
            stdout.WriteLine(FormatLine("Search", searchStats, searchAllocatedPerOp, TargetSearchMs, searchPass));
            stdout.WriteLine(FormatLine("Route", routeStats, routeAllocatedPerOp, TargetRouteMs, routePass));
            if (!loadPass)
            {
                stderr.WriteLine($"Load p95 {loadStats.P95.ToString("0.0", CultureInfo.InvariantCulture)} ms exceeds {TargetLoadMs} ms.");
            }

            if (!searchPass)
            {
                stderr.WriteLine($"Search p95 {searchStats.P95.ToString("0.0", CultureInfo.InvariantCulture)} ms exceeds {TargetSearchMs} ms.");
            }

            if (!routePass)
            {
                stderr.WriteLine($"Route p95 {routeStats.P95.ToString("0.0", CultureInfo.InvariantCulture)} ms exceeds {TargetRouteMs} ms.");
            }

            return loadPass && searchPass && routePass ? 0 : 1;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, recursive: true);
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

    private static FactoryMap CreateMap(
        int assetCount,
        int nodeCount,
        out string startNodeId,
        out string endNodeId)
    {
        const int columns = 25;
        var rows = (int)Math.Ceiling(nodeCount / (double)columns);
        var totalNodes = columns * rows;
        const double spacing = 4d;
        var width = columns * spacing;
        var height = rows * spacing;

        var nodes = new AisleNode[totalNodes];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var index = (row * columns) + column;
                nodes[index] = new AisleNode(
                    $"n{column}_{row}",
                    (column * spacing) + (spacing / 2d),
                    (row * spacing) + (spacing / 2d));
            }
        }

        var edges = new List<AisleEdge>((rows * (columns - 1)) + ((rows - 1) * columns));
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                if (column + 1 < columns)
                {
                    edges.Add(new AisleEdge($"n{column}_{row}", $"n{column + 1}_{row}", spacing, Open: true));
                }

                if (row + 1 < rows)
                {
                    edges.Add(new AisleEdge($"n{column}_{row}", $"n{column}_{row + 1}", spacing, Open: true));
                }
            }
        }

        var assets = new Asset[assetCount];
        var types = new[] { AssetTypes.Rack, AssetTypes.Press, AssetTypes.Equipment };
        for (var i = 0; i < assetCount; i++)
        {
            var type = types[i % types.Length];
            var node = nodes[i % nodes.Length];
            var keywords = i == Math.Min(5000, assetCount - 1)
                ? new[] { $"group-{i % 100}", "needle-xyz" }
                : new[] { $"group-{i % 100}" };
            assets[i] = new Asset(
                $"a{i:00000}",
                type,
                $"Benchmark asset {i}",
                $"{type} A-{i}",
                $"Aisle {(i % 14) + 1} · Bay {(i % 20) + 1}",
                "F1",
                node.Id,
                node.X,
                node.Y,
                keywords,
                "Z",
                $"ERP-{i}",
                "A1");
        }

        var floor = new Floor(
            "F1",
            "B1",
            "Benchmark floor",
            "floor.svg",
            width,
            height,
            "NW",
            0d,
            [new Zone("Z", "Benchmark zone")],
            [new Aisle("A1", "Z")],
            nodes,
            edges.ToArray());

        startNodeId = nodes[0].Id;
        endNodeId = nodes[totalNodes - 1].Id;

        return new FactoryMap(
            FactoryMap.CurrentSchemaVersion,
            1,
            "benchmark",
            [new Building("B1", "Benchmark plant")],
            [floor],
            assets,
            [],
            []);
    }

    private static string[] BuildQueries(int assetCount)
    {
        var exactIndex = Math.Min(5000, assetCount - 1);
        return
        [
            string.Empty,
            "needle-xyz",
            "Aisle 14",
            $"ERP-{exactIndex}",
            "Rack A-50",
            "group-42",
        ];
    }

    private readonly record struct Percentiles(double P50, double P95, double Maximum);

    private static Percentiles Stats(List<double> samples)
    {
        var sorted = samples.OrderBy(value => value).ToArray();
        if (sorted.Length == 0)
        {
            return new Percentiles(0d, 0d, 0d);
        }

        double Percentile(double percentile)
        {
            var index = (int)Math.Ceiling(percentile * sorted.Length) - 1;
            index = Math.Clamp(index, 0, sorted.Length - 1);
            return sorted[index];
        }

        return new Percentiles(Percentile(0.50), Percentile(0.95), sorted[^1]);
    }

    private static string FormatLine(string name, Percentiles stats, double allocatedPerOp, double target, bool pass)
    {
        var invariant = CultureInfo.InvariantCulture;
        return string.Format(
            invariant,
            "{0,-7} p50 {1,8:0.00} ms  p95 {2,8:0.00} ms  max {3,8:0.00} ms  alloc {4,8:0.0} KB/op  target <{5} ms  {6}",
            name,
            stats.P50,
            stats.P95,
            stats.Maximum,
            allocatedPerOp / 1024d,
            target,
            pass ? "PASS" : "FAIL");
    }
}
