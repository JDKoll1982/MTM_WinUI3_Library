using System.Text;
using System.Text.Json;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Core;

/// <summary>
/// Local site map store. Maps live at &lt;siteRoot&gt;/&lt;site&gt;/map.json with their plan files
/// beside them. Loads are validated before returning; saves use a sibling temporary file, a
/// revalidation pass and an atomic replace that keeps the previous revision as map.previous.json.
/// </summary>
public sealed class Service_FactoryMapStore : IFactoryMapStore
{
    private const string MapFileName = "map.json";
    private const string BackupFileName = "map.previous.json";

    private static readonly string[] TopLevelRequired =
    [
        "schemaVersion",
        "revision",
        "site",
        "buildings",
        "floors",
        "assets",
        "beacons",
        "checkpoints",
    ];

    private static readonly string[] BuildingRequired = ["id", "name"];
    private static readonly string[] ZoneRequired = ["id", "name"];
    private static readonly string[] AisleRequired = ["id", "zoneId"];
    private static readonly string[] NodeRequired = ["id", "x", "y"];
    private static readonly string[] EdgeRequired = ["a", "b", "metres", "open"];
    private static readonly string[] ControlPointRequired = ["x", "y", "lat", "lon"];
    private static readonly string[] PointRequired = ["x", "y"];

    private static readonly string[] FloorRequired =
    [
        "id",
        "buildingId",
        "name",
        "plan",
        "width",
        "height",
        "origin",
        "clockwiseDegrees",
        "zones",
        "aisles",
        "nodes",
        "edges",
    ];

    private static readonly string[] FloorOptional = ["controlPoints"];

    private static readonly string[] AssetRequired =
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
        "keywords",
        "zoneId",
    ];

    private static readonly string[] AssetOptional = ["erpId", "aisleId", "notes", "polygon"];
    private static readonly string[] BeaconRequired = ["assetId", "uuid", "major", "minor"];
    private static readonly string[] CheckpointRequired = ["assetId", "token"];

    public Service_FactoryMapStore(string siteRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteRoot);
        SiteRoot = Path.GetFullPath(siteRoot);
    }

    public string SiteRoot { get; }

    public async Task<FactoryMap> LoadAsync(string site, CancellationToken cancellationToken = default)
    {
        var siteDirectory = ResolveSiteDirectory(site);
        var mapPath = Path.Combine(siteDirectory, MapFileName);
        if (!File.Exists(mapPath))
        {
            throw new FileNotFoundException($"Factory map for site '{site}' was not found.", mapPath);
        }

        var (map, issues) = await ReadMapFileAsync(mapPath, siteDirectory, cancellationToken).ConfigureAwait(false);
        if (issues.Any(IsError) || map is null)
        {
            throw new FactoryMapValidationException(issues);
        }

        return map;
    }

    public FactoryMapValidationResult Validate(FactoryMap candidate)
    {
        var siteDirectory = string.Empty;
        if (candidate is not null && IsSafeSiteName(candidate.Site))
        {
            siteDirectory = ResolveSiteDirectory(candidate.Site);
        }

        return FactoryMapValidator.Validate(candidate, siteDirectory);
    }

    /// <summary>Validates a candidate against an explicit map folder (used by authoring drafts).</summary>
    public FactoryMapValidationResult ValidateInDirectory(FactoryMap candidate, string siteDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteDirectory);
        return FactoryMapValidator.Validate(candidate, Path.GetFullPath(siteDirectory));
    }

    /// <summary>Loads and validates a map file from an explicit path, keeping plans beside the file.</summary>
    public async Task<FactoryMap> LoadFileAsync(string mapPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mapPath);
        var fullPath = Path.GetFullPath(mapPath);
        var directory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("Map path must have a parent directory.", nameof(mapPath));
        }

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"Factory map '{mapPath}' was not found.", fullPath);
        }

        var (map, issues) = await ReadMapFileAsync(fullPath, directory, cancellationToken).ConfigureAwait(false);
        if (issues.Any(IsError) || map is null)
        {
            throw new FactoryMapValidationException(issues);
        }

        return map;
    }

    public async Task<FactoryMap> SaveAsync(
        FactoryMap candidate,
        int expectedRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        if (!IsSafeSiteName(candidate.Site))
        {
            var siteIssues = FactoryMapValidator.Validate(candidate, string.Empty);
            throw new FactoryMapValidationException(siteIssues.Issues);
        }

        var siteDirectory = ResolveSiteDirectory(candidate.Site);
        var mapPath = Path.Combine(siteDirectory, MapFileName);

        if (File.Exists(mapPath))
        {
            var actualRevision = await ReadStoredRevisionAsync(mapPath, cancellationToken).ConfigureAwait(false);
            if (actualRevision != expectedRevision)
            {
                throw new FactoryMapRevisionConflictException(expectedRevision, actualRevision);
            }
        }
        else if (expectedRevision != 0)
        {
            throw new FactoryMapRevisionConflictException(expectedRevision, 0);
        }

        if (candidate.Revision != expectedRevision + 1)
        {
            throw new FactoryMapValidationException(
            [
                new FactoryMapIssue(
                    FactoryMapIssueSeverity.Error,
                    "REVISION_SEQUENCE",
                    "$.revision",
                    null,
                    $"Candidate revision {candidate.Revision} must be {expectedRevision + 1} for the expected revision {expectedRevision}.",
                    "Increment the revision by one before saving."),
            ]);
        }

        var validation = FactoryMapValidator.Validate(candidate, siteDirectory);
        if (!validation.IsValid)
        {
            throw new FactoryMapValidationException(validation.Issues);
        }

        Directory.CreateDirectory(siteDirectory);
        var json = FactoryMapJson.Serialize(candidate);
        var tempPath = Path.Combine(siteDirectory, $".map.{Guid.NewGuid():N}.tmp");
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        try
        {
            await File.WriteAllTextAsync(tempPath, json, encoding, cancellationToken).ConfigureAwait(false);

            var (_, tempIssues) = await ReadMapFileAsync(tempPath, siteDirectory, cancellationToken).ConfigureAwait(false);
            if (tempIssues.Any(IsError))
            {
                throw new FactoryMapValidationException(tempIssues);
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (File.Exists(mapPath))
            {
                var backupPath = Path.Combine(siteDirectory, BackupFileName);
                if (File.Exists(backupPath))
                {
                    File.Delete(backupPath);
                }

                File.Replace(tempPath, mapPath, backupPath, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tempPath, mapPath);
            }
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }

        return candidate;
    }

    private async Task<(FactoryMap? Map, IReadOnlyList<FactoryMapIssue> Issues)> ReadMapFileAsync(
        string mapPath,
        string siteDirectory,
        CancellationToken cancellationToken)
    {
        var json = await File.ReadAllTextAsync(mapPath, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
        var rawIssues = CheckRawStructure(json);
        if (rawIssues.Any(IsError))
        {
            return (null, rawIssues);
        }

        FactoryMap? map;
        try
        {
            map = FactoryMapJson.Deserialize(json);
        }
        catch (JsonException ex)
        {
            return (null, [ConvertJsonException(ex)]);
        }
        catch (InvalidOperationException ex)
        {
            return (null,
            [
                new FactoryMapIssue(
                    FactoryMapIssueSeverity.Error,
                    "JSON_INVALID",
                    "$",
                    null,
                    $"Map JSON could not be read: {ex.Message}",
                    "Fix the JSON values and retry."),
            ]);
        }

        var issues = FactoryMapValidator.Validate(map, siteDirectory).Issues.ToList();
        return (map, issues);
    }

    private async Task<int> ReadStoredRevisionAsync(string mapPath, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = new FileStream(
                mapPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                4096,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            using var document = await JsonDocument
                .ParseAsync(stream, new JsonDocumentOptions(), cancellationToken)
                .ConfigureAwait(false);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("revision", out var revision) &&
                revision.TryGetInt32(out var value) &&
                value >= 1)
            {
                return value;
            }
        }
        catch (JsonException)
        {
        }

        throw new FactoryMapValidationException(
        [
            new FactoryMapIssue(
                FactoryMapIssueSeverity.Error,
                "CURRENT_MAP_INVALID",
                "$.revision",
                null,
                "The current map revision could not be read.",
                "Repair or restore the current map before saving."),
        ]);
    }

    private string ResolveSiteDirectory(string site)
    {
        if (!IsSafeSiteName(site))
        {
            throw new ArgumentException("Site must be a simple folder name without path separators.", nameof(site));
        }

        return Path.Combine(SiteRoot, site);
    }

    private static bool IsSafeSiteName(string? site) =>
        !string.IsNullOrWhiteSpace(site) &&
        site is not ("." or "..") &&
        site.IndexOfAny(['/', '\\']) < 0 &&
        site.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
        !site.Any(char.IsControl);

    private static bool IsError(FactoryMapIssue issue) => issue.Severity == FactoryMapIssueSeverity.Error;

    private static List<FactoryMapIssue> CheckRawStructure(string json)
    {
        var issues = new List<FactoryMapIssue>();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(
                json,
                new JsonDocumentOptions
                {
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                    MaxDepth = 64,
                });
        }
        catch (JsonException ex)
        {
            issues.Add(new FactoryMapIssue(
                FactoryMapIssueSeverity.Error,
                "JSON_INVALID",
                string.IsNullOrWhiteSpace(ex.Path) ? "$" : ex.Path,
                null,
                $"Map JSON could not be parsed: {ex.Message}",
                "Fix the JSON syntax and retry."));
            return issues;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new FactoryMapIssue(
                    FactoryMapIssueSeverity.Error,
                    "JSON_INVALID",
                    "$",
                    null,
                    "The map document must be a JSON object.",
                    "Provide a map object with schemaVersion 1."));
                return issues;
            }

            CheckShape(root, "$", null, TopLevelRequired, [], issues);
            CheckRawChildren(root, issues);
        }

        return issues;
    }

    private static void CheckRawChildren(JsonElement root, List<FactoryMapIssue> issues)
    {
        if (TryGetArray(root, "buildings", "$.buildings", issues, out var buildings))
        {
            for (var i = 0; i < buildings.GetArrayLength(); i++)
            {
                var item = buildings[i];
                var path = $"$.buildings[{i}]";
                if (!EnsureObject(item, path, issues))
                {
                    continue;
                }

                CheckShape(item, path, GetRecordId(item), BuildingRequired, [], issues);
            }
        }

        if (TryGetArray(root, "floors", "$.floors", issues, out var floors))
        {
            for (var i = 0; i < floors.GetArrayLength(); i++)
            {
                var item = floors[i];
                var path = $"$.floors[{i}]";
                if (!EnsureObject(item, path, issues))
                {
                    continue;
                }

                var recordId = GetRecordId(item);
                CheckShape(item, path, recordId, FloorRequired, FloorOptional, issues);

                if (TryGetArray(item, "zones", $"{path}.zones", issues, out var zones))
                {
                    CheckObjectArray(zones, $"{path}.zones", ZoneRequired, [], issues);
                }

                if (TryGetArray(item, "aisles", $"{path}.aisles", issues, out var aisles))
                {
                    CheckObjectArray(aisles, $"{path}.aisles", AisleRequired, [], issues);
                }

                if (TryGetArray(item, "nodes", $"{path}.nodes", issues, out var nodes))
                {
                    CheckObjectArray(nodes, $"{path}.nodes", NodeRequired, [], issues);
                }

                if (TryGetArray(item, "edges", $"{path}.edges", issues, out var edges))
                {
                    CheckObjectArray(edges, $"{path}.edges", EdgeRequired, [], issues);
                }

                if (item.TryGetProperty("controlPoints", out var controls))
                {
                    if (controls.ValueKind != JsonValueKind.Array)
                    {
                        AddRawTypeIssue(issues, $"{path}.controlPoints", recordId, "array");
                    }
                    else
                    {
                        CheckObjectArray(controls, $"{path}.controlPoints", ControlPointRequired, [], issues);
                    }
                }
            }
        }

        if (TryGetArray(root, "assets", "$.assets", issues, out var assets))
        {
            for (var i = 0; i < assets.GetArrayLength(); i++)
            {
                var item = assets[i];
                var path = $"$.assets[{i}]";
                if (!EnsureObject(item, path, issues))
                {
                    continue;
                }

                var recordId = GetRecordId(item);
                CheckShape(item, path, recordId, AssetRequired, AssetOptional, issues);
                if (TryGetArray(item, "keywords", $"{path}.keywords", issues, out var keywords))
                {
                    for (var k = 0; k < keywords.GetArrayLength(); k++)
                    {
                        if (keywords[k].ValueKind != JsonValueKind.String)
                        {
                            AddRawTypeIssue(issues, $"{path}.keywords[{k}]", recordId, "string");
                        }
                    }
                }

                if (item.TryGetProperty("polygon", out var polygon))
                {
                    if (polygon.ValueKind != JsonValueKind.Array)
                    {
                        AddRawTypeIssue(issues, $"{path}.polygon", recordId, "array");
                    }
                    else
                    {
                        CheckObjectArray(polygon, $"{path}.polygon", PointRequired, [], issues);
                    }
                }
            }
        }

        if (TryGetArray(root, "beacons", "$.beacons", issues, out var beacons))
        {
            CheckObjectArray(beacons, "$.beacons", BeaconRequired, [], issues);
        }

        if (TryGetArray(root, "checkpoints", "$.checkpoints", issues, out var checkpoints))
        {
            CheckObjectArray(checkpoints, "$.checkpoints", CheckpointRequired, [], issues);
        }
    }

    private static void CheckObjectArray(
        JsonElement array,
        string path,
        string[] required,
        string[] optional,
        List<FactoryMapIssue> issues)
    {
        for (var i = 0; i < array.GetArrayLength(); i++)
        {
            var item = array[i];
            var itemPath = $"{path}[{i}]";
            if (!EnsureObject(item, itemPath, issues))
            {
                continue;
            }

            CheckShape(item, itemPath, GetRecordId(item), required, optional, issues);
        }
    }

    private static bool EnsureObject(JsonElement item, string path, List<FactoryMapIssue> issues)
    {
        if (item.ValueKind == JsonValueKind.Object)
        {
            return true;
        }

        AddRawTypeIssue(issues, path, null, "object");
        return false;
    }

    private static void CheckShape(
        JsonElement element,
        string path,
        string? recordId,
        string[] required,
        string[] optional,
        List<FactoryMapIssue> issues)
    {
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            present.Add(property.Name);
            if (!required.Contains(property.Name, StringComparer.Ordinal) &&
                !optional.Contains(property.Name, StringComparer.Ordinal))
            {
                issues.Add(new FactoryMapIssue(
                    FactoryMapIssueSeverity.Error,
                    "JSON_UNKNOWN_PROPERTY",
                    $"{path}.{property.Name}",
                    recordId,
                    $"Property '{property.Name}' is not part of the v1 map schema.",
                    "Remove the unsupported property or correct its spelling."));
            }
        }

        foreach (var name in required)
        {
            if (!present.Contains(name))
            {
                issues.Add(new FactoryMapIssue(
                    FactoryMapIssueSeverity.Error,
                    "JSON_MISSING_PROPERTY",
                    $"{path}.{name}",
                    recordId,
                    $"Required property '{name}' is missing.",
                    $"Add the required '{name}' property."));
            }
        }
    }

    private static bool TryGetArray(
        JsonElement parent,
        string name,
        string path,
        List<FactoryMapIssue> issues,
        out JsonElement array)
    {
        array = default;
        if (!parent.TryGetProperty(name, out var value))
        {
            return false;
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            AddRawTypeIssue(issues, path, GetRecordId(parent), "array");
            return false;
        }

        array = value;
        return true;
    }

    private static void AddRawTypeIssue(List<FactoryMapIssue> issues, string path, string? recordId, string expected)
    {
        issues.Add(new FactoryMapIssue(
            FactoryMapIssueSeverity.Error,
            "JSON_INVALID_TYPE",
            path,
            recordId,
            $"Expected a JSON {expected}.",
            $"Use a JSON {expected} value."));
    }

    private static string? GetRecordId(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var name in new[] { "id", "assetId", "token", "uuid" })
        {
            if (item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }

        return null;
    }

    private static FactoryMapIssue ConvertJsonException(JsonException ex)
    {
        var path = string.IsNullOrWhiteSpace(ex.Path) ? "$" : ex.Path;
        var message = ex.Message;
        var code = message.Contains("missing required", StringComparison.OrdinalIgnoreCase)
            ? "JSON_MISSING_PROPERTY"
            : message.Contains("could not be mapped", StringComparison.OrdinalIgnoreCase)
                ? "JSON_UNKNOWN_PROPERTY"
                : "JSON_INVALID";
        var action = code switch
        {
            "JSON_MISSING_PROPERTY" => "Add the missing required property.",
            "JSON_UNKNOWN_PROPERTY" => "Remove or rename the unsupported property.",
            _ => "Use a value with the type required by the map schema.",
        };
        return new FactoryMapIssue(
            FactoryMapIssueSeverity.Error,
            code,
            path,
            null,
            $"Map JSON is invalid: {message}",
            action);
    }
}
