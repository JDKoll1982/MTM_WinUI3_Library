using System.Globalization;
using System.Text;
using System.Text.Json;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Cli;

public static class CliApplication
{
    private const string HelpText = """
        factory-map - offline factory wayfinding map tools.

        Commands:
          validate <map.json> [floorId startNode endNode]
              Validates a map file and optionally inspects a node route.

          search <map.json> <query> [--floor <floorId>] [--limit <n>] [--origin <floorId:x:y>] [--from <assetId>]
              Searches name, code, type, location, keywords and ERP id.

          walk <map.json> <targetAssetId> [--from <assetId>] [--from-node <floorId:nodeId>] [--close <nodeA>:<nodeB>]...
              Prints a same-floor route and turn directions. The default start is checkpoint D-01.

          import <sourceMap.json> <rows.csv> <outputMap.json>
              Appends rack, press or equipment rows into a new draft beside the plan.

          benchmark [--assets 10000] [--nodes 1000] [--iterations 200]
              Runs reproducible timings with generated data and a temporary local site.

          help
              Shows this text.
        """;

    private static readonly string[] ImportColumns =
    [
        "id",
        "type",
        "name",
        "code",
        "location",
        "floorId",
        "node",
        "x",
        "y",
        "zoneId",
        "aisleId",
        "keywords",
        "erpId",
    ];

    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        args ??= Array.Empty<string>();
        stdout ??= TextWriter.Null;
        stderr ??= TextWriter.Null;

        if (args.Length == 0)
        {
            stdout.WriteLine(HelpText);
            return 1;
        }

        var command = args[0].Trim().ToLowerInvariant();
        try
        {
            return command switch
            {
                "help" or "--help" or "-h" or "/?" => WriteHelp(stdout),
                "validate" => ValidateCommand(args.Skip(1).ToArray(), stdout, stderr),
                "search" => SearchCommand(args.Skip(1).ToArray(), stdout, stderr),
                "walk" => WalkCommand(args.Skip(1).ToArray(), stdout, stderr),
                "import" => ImportCommand(args.Skip(1).ToArray(), stdout, stderr),
                "benchmark" => BenchmarkCommand(args.Skip(1).ToArray(), stdout, stderr),
                _ => UnknownCommand(command, stderr),
            };
        }
        catch (FactoryMapValidationException ex)
        {
            PrintIssues(ex.Issues, stderr);
            return 1;
        }
        catch (FactoryMapRevisionConflictException ex)
        {
            stderr.WriteLine(ex.Message);
            return 1;
        }
        catch (FileNotFoundException ex)
        {
            stderr.WriteLine(ex.Message);
            return 1;
        }
        catch (JsonException ex)
        {
            stderr.WriteLine($"Invalid map JSON: {ex.Message}");
            return 1;
        }
        catch (OperationCanceledException)
        {
            stderr.WriteLine("Operation cancelled.");
            return 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or FormatException or OverflowException)
        {
            stderr.WriteLine(ex.Message);
            return 1;
        }
    }

    private static int WriteHelp(TextWriter stdout)
    {
        stdout.WriteLine(HelpText);
        return 0;
    }

    private static int UnknownCommand(string command, TextWriter stderr)
    {
        stderr.WriteLine($"Unknown command '{command}'. Run 'factory-map help'.");
        return 2;
    }

    private static int ValidateCommand(string[] args, TextWriter stdout, TextWriter stderr)
    {
        var parsed = Parse(args);
        if (!parsed.IsValid)
        {
            stderr.WriteLine(parsed.Error);
            return 2;
        }

        var positionals = parsed.Positionals;
        if (positionals.Count != 1 && positionals.Count != 4)
        {
            stderr.WriteLine("Usage: factory-map validate <map.json> [floorId startNode endNode]");
            return 2;
        }

        var map = LoadMap(positionals[0]);
        stdout.WriteLine($"Valid map: {positionals[0]} (revision {map.Revision}, site {map.Site})");
        if (positionals.Count == 1)
        {
            return 0;
        }

        var floorId = positionals[1];
        var startNode = positionals[2];
        var endNode = positionals[3];
        var result = new Service_Route(map).FindRoute(new Endpoint(floorId, startNode), new Endpoint(floorId, endNode));
        if (!result.IsSuccess || result.Route is null)
        {
            stderr.WriteLine($"{result.Status}: {result.Message}");
            return 1;
        }

        WriteRoute(result.Route, stdout);
        return 0;
    }

    private static int SearchCommand(string[] args, TextWriter stdout, TextWriter stderr)
    {
        var parsed = Parse(args, "floor", "limit", "origin", "from");
        if (!parsed.IsValid)
        {
            stderr.WriteLine(parsed.Error);
            return 2;
        }

        if (parsed.Positionals.Count != 2)
        {
            stderr.WriteLine("Usage: factory-map search <map.json> <query> [--floor <floorId>] [--limit <n>] [--origin <floorId:x:y>] [--from <assetId>]");
            return 2;
        }

        var map = LoadMap(parsed.Positionals[0]);
        var query = parsed.Positionals[1];
        var limit = 50;
        if (parsed.Single("limit") is { } limitText &&
            (!int.TryParse(limitText, NumberStyles.Integer, CultureInfo.InvariantCulture, out limit) || limit <= 0))
        {
            stderr.WriteLine("--limit must be a positive integer.");
            return 2;
        }

        PositionSample? origin = null;
        if (parsed.Single("origin") is { } originText)
        {
            if (!TryParseOrigin(originText, out var originSample, out var originError))
            {
                stderr.WriteLine(originError);
                return 2;
            }

            origin = originSample;
        }

        if (parsed.Single("from") is { } fromId)
        {
            if (origin is not null)
            {
                stderr.WriteLine("Use either --origin or --from, not both.");
                return 2;
            }

            var asset = FindAsset(map, fromId);
            if (asset is null)
            {
                stderr.WriteLine($"Origin asset '{fromId}' was not found.");
                return 1;
            }

            origin = new PositionSample(
                Source.Manual,
                asset.FloorId,
                asset.X,
                asset.Y,
                DateTimeOffset.UtcNow,
                CheckpointId: asset.Id);
        }

        var options = new SearchOptions(parsed.Single("floor"), limit, origin);
        var results = new Service_AssetSearch(map).Search(query, options);
        foreach (var result in results)
        {
            var line = $"{result.Id}  {result.LocationText}  [{result.Type}] {result.Name}";
            if (result.DistanceMetres is { } distance)
            {
                line += $"  {WayfindingGeometry.FormatMetres(distance)} m direct";
            }

            stdout.WriteLine(line);
        }

        if (results.Count == 0)
        {
            stdout.WriteLine($"0 results matching \"{query}\".");
        }

        return 0;
    }

    private static int WalkCommand(string[] args, TextWriter stdout, TextWriter stderr)
    {
        var parsed = Parse(args, "from", "from-node", "close");
        if (!parsed.IsValid)
        {
            stderr.WriteLine(parsed.Error);
            return 2;
        }

        if (parsed.Positionals.Count != 2)
        {
            stderr.WriteLine("Usage: factory-map walk <map.json> <targetAssetId> [--from <assetId>] [--from-node <floorId:nodeId>] [--close <nodeA>:<nodeB>]");
            return 2;
        }

        if (parsed.Single("from") is not null && parsed.Single("from-node") is not null)
        {
            stderr.WriteLine("Use either --from or --from-node, not both.");
            return 2;
        }

        var map = LoadMap(parsed.Positionals[0]);
        if (parsed.Many("close").Count > 0)
        {
            var closed = ApplyClosures(map, parsed.Many("close"), out var closureError);
            if (closureError is not null)
            {
                stderr.WriteLine(closureError);
                return 2;
            }

            map = closed;
        }

        var target = FindAsset(map, parsed.Positionals[1]);
        if (target is null)
        {
            stderr.WriteLine($"Target asset '{parsed.Positionals[1]}' was not found.");
            return 1;
        }

        Endpoint? from;
        if (parsed.Single("from-node") is { } fromNodeText)
        {
            if (!TryParseEndpoint(fromNodeText, out var endpoint))
            {
                stderr.WriteLine("--from-node must use <floorId>:<nodeId>.");
                return 2;
            }

            from = endpoint;
        }
        else if (parsed.Single("from") is { } fromId)
        {
            var startAsset = FindAsset(map, fromId);
            if (startAsset is null)
            {
                stderr.WriteLine($"Start asset '{fromId}' was not found.");
                return 1;
            }

            from = new Endpoint(startAsset.FloorId, startAsset.Node);
        }
        else
        {
            var startAsset = FindDefaultCheckpoint(map);
            if (startAsset is null)
            {
                stderr.WriteLine("No starting checkpoint was found. Use --from or --from-node.");
                return 1;
            }

            from = new Endpoint(startAsset.FloorId, startAsset.Node);
        }

        var result = new Service_Route(map).FindRouteToAsset(from, target.Id);
        if (!result.IsSuccess || result.Route is null)
        {
            stderr.WriteLine($"{result.Status}: {result.Message}");
            return 1;
        }

        WriteRoute(result.Route, stdout);
        return 0;
    }

    private static int ImportCommand(string[] args, TextWriter stdout, TextWriter stderr)
    {
        var parsed = Parse(args);
        if (!parsed.IsValid)
        {
            stderr.WriteLine(parsed.Error);
            return 2;
        }

        if (parsed.Positionals.Count != 3)
        {
            stderr.WriteLine("Usage: factory-map import <sourceMap.json> <rows.csv> <outputMap.json>");
            return 2;
        }

        var sourcePath = Path.GetFullPath(parsed.Positionals[0]);
        var rowsPath = Path.GetFullPath(parsed.Positionals[1]);
        var outputPath = Path.GetFullPath(parsed.Positionals[2]);
        if (!File.Exists(sourcePath))
        {
            stderr.WriteLine($"Source map '{parsed.Positionals[0]}' was not found.");
            return 1;
        }

        if (!File.Exists(rowsPath))
        {
            stderr.WriteLine($"CSV file '{parsed.Positionals[1]}' was not found.");
            return 1;
        }

        if (File.Exists(outputPath))
        {
            stderr.WriteLine($"Output '{parsed.Positionals[2]}' already exists. Choose a new draft path.");
            return 1;
        }

        var sourceDirectory = Path.GetDirectoryName(sourcePath);
        var outputDirectory = Path.GetDirectoryName(outputPath);
        if (sourceDirectory is null || outputDirectory is null || !PathEquals(sourceDirectory, outputDirectory))
        {
            stderr.WriteLine("Keep the draft beside the source map and plan.");
            return 1;
        }

        var source = FactoryMapJson.Deserialize(File.ReadAllText(sourcePath, Encoding.UTF8));
        var csvText = File.ReadAllText(rowsPath, Encoding.UTF8);
        var rows = ParseCsv(csvText);
        if (rows.Count == 0)
        {
            stderr.WriteLine("CSV file is empty.");
            return 1;
        }

        var imported = ParseImportRows(rows, out var rowError);
        if (rowError is not null)
        {
            stderr.WriteLine(rowError);
            return 1;
        }

        var existing = source.Assets ?? Array.Empty<Asset>();
        var draft = source with
        {
            Revision = source.Revision + 1,
            Assets = [.. existing, .. imported],
        };

        var store = new Service_FactoryMapStore(outputDirectory);
        var validation = store.ValidateInDirectory(draft, outputDirectory);
        if (!validation.IsValid)
        {
            PrintIssues(validation.Issues, stderr);
            return 1;
        }

        var json = FactoryMapJson.Serialize(draft);
        using (var stream = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        using (var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
        {
            writer.Write(json);
            writer.WriteLine();
        }

        stdout.WriteLine($"Wrote {parsed.Positionals[2]} (revision {draft.Revision}, {draft.Assets.Length} assets).");
        return 0;
    }

    private static int BenchmarkCommand(string[] args, TextWriter stdout, TextWriter stderr)
    {
        var parsed = Parse(args, "assets", "nodes", "iterations");
        if (!parsed.IsValid)
        {
            stderr.WriteLine(parsed.Error);
            return 2;
        }

        if (parsed.Positionals.Count != 0)
        {
            stderr.WriteLine("Usage: factory-map benchmark [--assets 10000] [--nodes 1000] [--iterations 200]");
            return 2;
        }

        var assetCount = ParsePositiveInt(parsed.Single("assets"), 10000, "--assets", stderr, out var ok);
        if (!ok)
        {
            return 2;
        }

        var nodeCount = ParsePositiveInt(parsed.Single("nodes"), 1000, "--nodes", stderr, out ok);
        if (!ok)
        {
            return 2;
        }

        var iterations = ParsePositiveInt(parsed.Single("iterations"), 200, "--iterations", stderr, out ok);
        if (!ok)
        {
            return 2;
        }

        return BenchmarkRunner.Run(assetCount, nodeCount, iterations, stdout, stderr);
    }

    private static int ParsePositiveInt(
        string? text,
        int defaultValue,
        string option,
        TextWriter stderr,
        out bool ok)
    {
        ok = true;
        if (text is null)
        {
            return defaultValue;
        }

        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) || value <= 0)
        {
            stderr.WriteLine($"{option} must be a positive integer.");
            ok = false;
            return 0;
        }

        return value;
    }

    private static FactoryMap LoadMap(string mapPath)
    {
        var fullPath = Path.GetFullPath(mapPath);
        var directory = Path.GetDirectoryName(fullPath) ?? Directory.GetCurrentDirectory();
        var store = new Service_FactoryMapStore(directory);
        return store.LoadFileAsync(fullPath).GetAwaiter().GetResult();
    }

    private static void WriteRoute(Route route, TextWriter stdout)
    {
        stdout.WriteLine($"{WayfindingGeometry.FormatMetres(route.Metres)} m  {string.Join(" > ", route.Polyline.Select(node => node.Id))}");
        foreach (var step in route.Steps)
        {
            stdout.WriteLine($"{step.Number:00} {step.Instruction} — {step.Detail}");
        }
    }

    private static Asset? FindAsset(FactoryMap map, string idOrCode)
    {
        if (map.Assets is null)
        {
            return null;
        }

        foreach (var asset in map.Assets)
        {
            if (asset is not null && string.Equals(asset.Id, idOrCode, StringComparison.Ordinal))
            {
                return asset;
            }
        }

        foreach (var asset in map.Assets)
        {
            if (asset is not null && string.Equals(asset.Code, idOrCode, StringComparison.OrdinalIgnoreCase))
            {
                return asset;
            }
        }

        return null;
    }

    private static Asset? FindDefaultCheckpoint(FactoryMap map)
    {
        if (map.Assets is null)
        {
            return null;
        }

        Asset? firstCheckpoint = null;
        foreach (var asset in map.Assets)
        {
            if (asset is null || !string.Equals(asset.Type, AssetTypes.Checkpoint, StringComparison.Ordinal))
            {
                continue;
            }

            firstCheckpoint ??= asset;
            if (string.Equals(asset.Code, "D-01", StringComparison.Ordinal))
            {
                return asset;
            }
        }

        return firstCheckpoint;
    }

    private static FactoryMap ApplyClosures(FactoryMap map, IReadOnlyList<string> closures, out string? error)
    {
        error = null;
        var pairs = new List<(string A, string B)>(closures.Count);
        foreach (var text in closures)
        {
            if (!TryParseClosure(text, out var pair))
            {
                error = $"Closure '{text}' must use <nodeA>:<nodeB> or <nodeA>-<nodeB>.";
                return map;
            }

            pairs.Add(pair);
        }

        if (map.Floors is null)
        {
            error = "Map has no floors.";
            return map;
        }

        var floors = map.Floors.ToArray();
        var matched = 0;
        for (var i = 0; i < floors.Length; i++)
        {
            var floor = floors[i];
            if (floor?.Edges is null)
            {
                continue;
            }

            var changed = false;
            var edges = floor.Edges.ToArray();
            for (var e = 0; e < edges.Length; e++)
            {
                var edge = edges[e];
                if (edge is null || !edge.Open)
                {
                    continue;
                }

                foreach (var pair in pairs)
                {
                    var direct = string.Equals(edge.A, pair.A, StringComparison.Ordinal) &&
                        string.Equals(edge.B, pair.B, StringComparison.Ordinal);
                    var reverse = string.Equals(edge.A, pair.B, StringComparison.Ordinal) &&
                        string.Equals(edge.B, pair.A, StringComparison.Ordinal);
                    if (direct || reverse)
                    {
                        edges[e] = edge with { Open = false };
                        changed = true;
                        matched++;
                    }
                }
            }

            if (changed)
            {
                floors[i] = floor with { Edges = edges };
            }
        }

        if (matched == 0)
        {
            error = "No open edge matched the requested closure.";
            return map;
        }

        return map with { Floors = floors };
    }

    private static bool TryParseClosure(string text, out (string A, string B) pair)
    {
        pair = default;
        var separator = text.Contains(':', StringComparison.Ordinal) ? ':' : '-';
        var parts = text.Split(separator, 2, StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0)
        {
            return false;
        }

        pair = (parts[0], parts[1]);
        return true;
    }

    private static bool TryParseEndpoint(string text, out Endpoint endpoint)
    {
        endpoint = default!;
        var parts = text.Split(':', 2, StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0)
        {
            return false;
        }

        endpoint = new Endpoint(parts[0], parts[1]);
        return true;
    }

    private static bool TryParseOrigin(string text, out PositionSample sample, out string error)
    {
        sample = default!;
        error = string.Empty;
        var parts = text.Split(':', StringSplitOptions.TrimEntries);
        if (parts.Length != 3 ||
            parts[0].Length == 0 ||
            !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ||
            !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) ||
            !double.IsFinite(x) ||
            !double.IsFinite(y))
        {
            error = "--origin must use <floorId>:<x>:<y> with finite metres.";
            return false;
        }

        sample = new PositionSample(
            Source.Manual,
            parts[0],
            x,
            y,
            DateTimeOffset.UtcNow,
            CheckpointId: "cli");
        return true;
    }

    private static List<Asset> ParseImportRows(List<List<string>> rows, out string? error)
    {
        error = null;
        var header = rows[0].Select(value => value.Trim().TrimStart('\uFEFF')).ToArray();
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < header.Length; i++)
        {
            if (!index.TryAdd(header[i], i))
            {
                error = $"CSV header contains duplicate column '{header[i]}'.";
                return [];
            }
        }

        foreach (var column in ImportColumns)
        {
            if (!index.ContainsKey(column))
            {
                error = $"CSV header is missing required column '{column}'.";
                return [];
            }
        }

        var assets = new List<Asset>();
        for (var r = 1; r < rows.Count; r++)
        {
            var row = rows[r];
            var rowNumber = r + 1;
            if (row.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            if (row.Count != header.Length)
            {
                error = $"CSV row {rowNumber} has {row.Count} columns but the header has {header.Length}.";
                return [];
            }

            string Get(string column) => row[index[column]];
            var id = Get("id").Trim();
            var type = Get("type").Trim();
            if (type is not (AssetTypes.Rack or AssetTypes.Press or AssetTypes.Equipment))
            {
                error = $"CSV row {rowNumber}: type '{type}' is not Rack, Press or Equipment.";
                return [];
            }

            if (!double.TryParse(Get("x").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ||
                !double.TryParse(Get("y").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var y) ||
                !double.IsFinite(x) ||
                !double.IsFinite(y))
            {
                error = $"CSV row {rowNumber}: x and y must be finite numbers.";
                return [];
            }

            var keywords = Get("keywords")
                .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(keyword => keyword.Length > 0)
                .ToArray();
            var aisleText = Get("aisleId").Trim();
            var erpText = Get("erpId").Trim();
            var asset = new Asset(
                id,
                type,
                Get("name").Trim(),
                Get("code").Trim(),
                Get("location").Trim(),
                Get("floorId").Trim(),
                Get("node").Trim(),
                x,
                y,
                keywords,
                Get("zoneId").Trim(),
                erpText.Length == 0 ? null : erpText,
                aisleText.Length == 0 ? null : aisleText);
            assets.Add(asset);
        }

        return assets;
    }

    private static List<List<string>> ParseCsv(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }

                continue;
            }

            if (c == '"' && field.Length == 0)
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                EndRow();
            }
            else
            {
                field.Append(c);
            }
        }

        EndRow();
        return rows;

        void EndRow()
        {
            row.Add(field.ToString());
            field.Clear();
            if (!(row.Count == 1 && row[0].Length == 0))
            {
                rows.Add(row);
            }

            row = new List<string>();
        }
    }

    private static bool PathEquals(string left, string right)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(left)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)),
            comparison);
    }

    private static void PrintIssues(IReadOnlyList<FactoryMapIssue> issues, TextWriter stderr)
    {
        var errors = issues.Where(issue => issue.Severity == FactoryMapIssueSeverity.Error).ToArray();
        foreach (var issue in errors)
        {
            var record = string.IsNullOrWhiteSpace(issue.RecordId) ? string.Empty : $" [{issue.RecordId}]";
            stderr.WriteLine($"invalid {issue.Path}{record} {issue.Code}: {issue.Message} Action: {issue.Action}");
        }

        if (errors.Length == 0)
        {
            stderr.WriteLine("Factory map validation failed.");
        }
    }

    private sealed class ParsedArguments
    {
        public List<string> Positionals { get; } = [];

        public Dictionary<string, List<string>> Options { get; } = new(StringComparer.Ordinal);

        public bool IsValid { get; set; } = true;

        public string? Error { get; set; }

        public string? Single(string name) =>
            Options.TryGetValue(name, out var values) && values.Count > 0 ? values[^1] : null;

        public IReadOnlyList<string> Many(string name) =>
            Options.TryGetValue(name, out var values) ? values : Array.Empty<string>();
    }

    private static ParsedArguments Parse(string[] args, params string[] allowedOptions)
    {
        var result = new ParsedArguments();
        var allowed = new HashSet<string>(allowedOptions, StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            var argument = args[i];
            if (argument.StartsWith("--", StringComparison.Ordinal))
            {
                var name = argument[2..];
                if (!allowed.Contains(name))
                {
                    result.IsValid = false;
                    result.Error = $"Unknown option '--{name}'.";
                    return result;
                }

                if (i + 1 >= args.Length)
                {
                    result.IsValid = false;
                    result.Error = $"Option '--{name}' requires a value.";
                    return result;
                }

                if (!result.Options.TryGetValue(name, out var values))
                {
                    values = [];
                    result.Options[name] = values;
                }

                values.Add(args[++i]);
            }
            else
            {
                result.Positionals.Add(argument);
            }
        }

        return result;
    }
}
