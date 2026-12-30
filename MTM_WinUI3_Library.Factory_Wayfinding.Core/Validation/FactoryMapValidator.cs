using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Core;

/// <summary>
/// Validates the complete v1 map contract: model shape, cross-record references, geometry,
/// plan file locality and beacon/checkpoint bindings.
/// </summary>
public static class FactoryMapValidator
{
    private const long MaximumPlanBytes = 25L * 1024 * 1024;

    private static readonly Regex PlanNamePattern = new(
        @"^[A-Za-z0-9_-]+\.(svg|png|jpg|jpeg)\z",
        RegexOptions.CultureInvariant);

    private static readonly Regex UnsafeSvgPattern = new(
        @"<!DOCTYPE|<!ENTITY|<script|href|@import|url\((?!#)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static FactoryMapValidationResult Validate(FactoryMap? candidate, string siteDirectory)
    {
        var issues = new List<FactoryMapIssue>();
        if (candidate is null)
        {
            AddError(issues, "INVALID_MAP", "$", null, "Map document is missing.", "Provide a map document.");
            return new FactoryMapValidationResult(issues);
        }

        ValidateTopLevel(candidate, issues);
        var buildingIds = ValidateBuildings(candidate, issues);
        var floorById = ValidateFloors(candidate, buildingIds, siteDirectory, issues);
        var floorBounds = BuildFloorBounds(candidate);
        var assetById = ValidateAssets(candidate, floorById, floorBounds, issues);
        ValidateBeacons(candidate, assetById, issues);
        ValidateCheckpoints(candidate, assetById, issues);
        return new FactoryMapValidationResult(issues);
    }

    private static void ValidateTopLevel(FactoryMap map, List<FactoryMapIssue> issues)
    {
        if (map.SchemaVersion != FactoryMap.CurrentSchemaVersion)
        {
            AddError(
                issues,
                "INVALID_SCHEMA_VERSION",
                "$.schemaVersion",
                null,
                $"Expected schemaVersion 1 but found {map.SchemaVersion.ToString(CultureInfo.InvariantCulture)}.",
                "Set schemaVersion to 1.");
        }

        if (map.Revision < 1)
        {
            AddError(
                issues,
                "INVALID_REVISION",
                "$.revision",
                null,
                $"Revision must be 1 or greater but found {map.Revision.ToString(CultureInfo.InvariantCulture)}.",
                "Use a revision of 1 or greater.");
        }

        if (string.IsNullOrWhiteSpace(map.Site))
        {
            AddError(issues, "MISSING_SITE", "$.site", null, "Site is required.", "Provide the site identifier.");
        }
        else if (!IsSafeSegment(map.Site))
        {
            AddError(
                issues,
                "INVALID_SITE",
                "$.site",
                map.Site,
                "Site must be a simple folder name without path separators.",
                "Use a site folder name such as demo.");
        }
    }

    private static HashSet<string> ValidateBuildings(FactoryMap map, List<FactoryMapIssue> issues)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (map.Buildings is null)
        {
            AddError(issues, "MISSING_ARRAY", "$.buildings", null, "Buildings array is required.", "Add at least one building.");
            return ids;
        }

        if (map.Buildings.Length == 0)
        {
            AddError(issues, "EMPTY_COLLECTION", "$.buildings", null, "Buildings must not be empty.", "Add at least one building.");
        }

        for (var i = 0; i < map.Buildings.Length; i++)
        {
            var building = map.Buildings[i];
            var path = $"$.buildings[{i}]";
            if (building is null)
            {
                AddError(issues, "INVALID_VALUE", path, null, "Building entry is null.", "Provide a building object.");
                continue;
            }

            RequireString(building.Id, $"{path}.id", building.Id, "Building id", issues);
            RequireUnique(ids, building.Id, $"{path}.id", "building", issues);
            RequireString(building.Name, $"{path}.name", building.Id, "Building name", issues);
        }

        return ids;
    }

    private static Dictionary<string, Floor> ValidateFloors(
        FactoryMap map,
        HashSet<string> buildingIds,
        string siteDirectory,
        List<FactoryMapIssue> issues)
    {
        var floors = new Dictionary<string, Floor>(StringComparer.Ordinal);
        if (map.Floors is null)
        {
            AddError(issues, "MISSING_ARRAY", "$.floors", null, "Floors array is required.", "Add at least one floor.");
            return floors;
        }

        if (map.Floors.Length == 0)
        {
            AddError(issues, "EMPTY_COLLECTION", "$.floors", null, "Floors must not be empty.", "Add at least one floor.");
        }

        var floorIds = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < map.Floors.Length; i++)
        {
            var floor = map.Floors[i];
            var path = $"$.floors[{i}]";
            if (floor is null)
            {
                AddError(issues, "INVALID_VALUE", path, null, "Floor entry is null.", "Provide a floor object.");
                continue;
            }

            var floorId = string.IsNullOrWhiteSpace(floor.Id) ? null : floor.Id;
            RequireString(floor.Id, $"{path}.id", floorId, "Floor id", issues);
            RequireUnique(floorIds, floor.Id, $"{path}.id", "floor", issues);
            RequireString(floor.BuildingId, $"{path}.buildingId", floorId, "Floor building id", issues);
            if (!string.IsNullOrWhiteSpace(floor.BuildingId) && !buildingIds.Contains(floor.BuildingId))
            {
                AddError(
                    issues,
                    "UNKNOWN_BUILDING",
                    $"{path}.buildingId",
                    floorId,
                    $"Floor references unknown building '{floor.BuildingId}'.",
                    "Reference an existing building id.");
            }

            RequireString(floor.Name, $"{path}.name", floorId, "Floor name", issues);
            ValidatePlan(floor, path, floorId, siteDirectory, issues);

            var dimensionsValid = true;
            if (!double.IsFinite(floor.Width))
            {
                dimensionsValid = false;
                AddError(issues, "NON_FINITE_NUMBER", $"{path}.width", floorId, "Floor width must be a finite number.", "Use a finite width in metres.");
            }
            else if (floor.Width <= 0d)
            {
                dimensionsValid = false;
                AddError(issues, "INVALID_SIZE", $"{path}.width", floorId, "Floor width must be greater than zero.", "Use a positive width in metres.");
            }

            if (!double.IsFinite(floor.Height))
            {
                dimensionsValid = false;
                AddError(issues, "NON_FINITE_NUMBER", $"{path}.height", floorId, "Floor height must be a finite number.", "Use a finite height in metres.");
            }
            else if (floor.Height <= 0d)
            {
                dimensionsValid = false;
                AddError(issues, "INVALID_SIZE", $"{path}.height", floorId, "Floor height must be greater than zero.", "Use a positive height in metres.");
            }

            if (string.IsNullOrWhiteSpace(floor.Origin))
            {
                AddError(issues, "MISSING_VALUE", $"{path}.origin", floorId, "Floor origin is required.", "Use origin NW.");
            }
            else if (!string.Equals(floor.Origin, "NW", StringComparison.Ordinal))
            {
                AddError(issues, "INVALID_ORIGIN", $"{path}.origin", floorId, $"Unsupported floor origin '{floor.Origin}'.", "Use origin NW.");
            }

            if (!double.IsFinite(floor.ClockwiseDegrees))
            {
                AddError(issues, "NON_FINITE_NUMBER", $"{path}.clockwiseDegrees", floorId, "Floor orientation must be a finite number.", "Use a finite heading in degrees.");
            }

            var zoneIds = ValidateZones(floor, path, floorId, issues);
            var aisleZones = ValidateAisles(floor, path, floorId, zoneIds, issues);
            var nodeById = ValidateNodes(floor, path, floorId, dimensionsValid, issues);
            ValidateEdges(floor, path, floorId, nodeById, issues);
            ValidateControlPoints(floor, path, floorId, dimensionsValid, nodeById, issues);

            if (!string.IsNullOrWhiteSpace(floor.Id) && !floors.ContainsKey(floor.Id))
            {
                floors.Add(floor.Id, floor);
            }

            _ = aisleZones;
        }

        return floors;
    }

    private static HashSet<string> ValidateZones(Floor floor, string floorPath, string? floorId, List<FactoryMapIssue> issues)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (floor.Zones is null)
        {
            AddError(issues, "MISSING_ARRAY", $"{floorPath}.zones", floorId, "Zones array is required.", "Add zones for the floor.");
            return ids;
        }

        for (var i = 0; i < floor.Zones.Length; i++)
        {
            var zone = floor.Zones[i];
            var path = $"{floorPath}.zones[{i}]";
            if (zone is null)
            {
                AddError(issues, "INVALID_VALUE", path, floorId, "Zone entry is null.", "Provide a zone object.");
                continue;
            }

            RequireString(zone.Id, $"{path}.id", floorId, "Zone id", issues);
            RequireUnique(ids, zone.Id, $"{path}.id", "zone", issues);
            RequireString(zone.Name, $"{path}.name", zone.Id, "Zone name", issues);
        }

        return ids;
    }

    private static Dictionary<string, string> ValidateAisles(
        Floor floor,
        string floorPath,
        string? floorId,
        HashSet<string> zoneIds,
        List<FactoryMapIssue> issues)
    {
        var aisleZones = new Dictionary<string, string>(StringComparer.Ordinal);
        if (floor.Aisles is null)
        {
            AddError(issues, "MISSING_ARRAY", $"{floorPath}.aisles", floorId, "Aisles array is required.", "Add an aisles array.");
            return aisleZones;
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < floor.Aisles.Length; i++)
        {
            var aisle = floor.Aisles[i];
            var path = $"{floorPath}.aisles[{i}]";
            if (aisle is null)
            {
                AddError(issues, "INVALID_VALUE", path, floorId, "Aisle entry is null.", "Provide an aisle object.");
                continue;
            }

            RequireString(aisle.Id, $"{path}.id", floorId, "Aisle id", issues);
            RequireUnique(ids, aisle.Id, $"{path}.id", "aisle", issues);
            RequireString(aisle.ZoneId, $"{path}.zoneId", aisle.Id, "Aisle zone id", issues);
            if (!string.IsNullOrWhiteSpace(aisle.ZoneId) && !zoneIds.Contains(aisle.ZoneId))
            {
                AddError(
                    issues,
                    "UNKNOWN_ZONE",
                    $"{path}.zoneId",
                    aisle.Id,
                    $"Aisle references unknown zone '{aisle.ZoneId}'.",
                    "Reference a zone on the same floor.");
            }

            if (!string.IsNullOrWhiteSpace(aisle.Id) && !aisleZones.ContainsKey(aisle.Id))
            {
                aisleZones.Add(aisle.Id, aisle.ZoneId ?? string.Empty);
            }
        }

        return aisleZones;
    }

    private static Dictionary<string, AisleNode> ValidateNodes(
        Floor floor,
        string floorPath,
        string? floorId,
        bool dimensionsValid,
        List<FactoryMapIssue> issues)
    {
        var nodes = new Dictionary<string, AisleNode>(StringComparer.Ordinal);
        if (floor.Nodes is null)
        {
            AddError(issues, "MISSING_ARRAY", $"{floorPath}.nodes", floorId, "Nodes array is required.", "Add walkable aisle nodes.");
            return nodes;
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < floor.Nodes.Length; i++)
        {
            var node = floor.Nodes[i];
            var path = $"{floorPath}.nodes[{i}]";
            if (node is null)
            {
                AddError(issues, "INVALID_VALUE", path, floorId, "Node entry is null.", "Provide a node object.");
                continue;
            }

            RequireString(node.Id, $"{path}.id", floorId, "Node id", issues);
            RequireUnique(ids, node.Id, $"{path}.id", "node", issues);
            ValidateCoordinate(node.X, node.Y, path, node.Id, floor, dimensionsValid, issues);
            if (!string.IsNullOrWhiteSpace(node.Id) && !nodes.ContainsKey(node.Id))
            {
                nodes.Add(node.Id, node);
            }
        }

        return nodes;
    }

    private static void ValidateEdges(
        Floor floor,
        string floorPath,
        string? floorId,
        Dictionary<string, AisleNode> nodeById,
        List<FactoryMapIssue> issues)
    {
        if (floor.Edges is null)
        {
            AddError(issues, "MISSING_ARRAY", $"{floorPath}.edges", floorId, "Edges array is required.", "Add walkable edges.");
            return;
        }

        var pairs = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < floor.Edges.Length; i++)
        {
            var edge = floor.Edges[i];
            var path = $"{floorPath}.edges[{i}]";
            if (edge is null)
            {
                AddError(issues, "INVALID_VALUE", path, floorId, "Edge entry is null.", "Provide an edge object.");
                continue;
            }

            var recordId = $"{edge.A}-{edge.B}";
            RequireString(edge.A, $"{path}.a", floorId, "Edge start node id", issues);
            RequireString(edge.B, $"{path}.b", floorId, "Edge end node id", issues);
            if (!string.IsNullOrWhiteSpace(edge.A) && string.Equals(edge.A, edge.B, StringComparison.Ordinal))
            {
                AddError(issues, "INVALID_EDGE", path, recordId, "Edge cannot connect a node to itself.", "Connect two different nodes.");
            }

            var hasA = !string.IsNullOrWhiteSpace(edge.A) && nodeById.ContainsKey(edge.A);
            var hasB = !string.IsNullOrWhiteSpace(edge.B) && nodeById.ContainsKey(edge.B);
            if (!string.IsNullOrWhiteSpace(edge.A) && !hasA)
            {
                AddError(issues, "UNKNOWN_NODE", $"{path}.a", recordId, $"Edge references unknown node '{edge.A}'.", "Reference an existing node id.");
            }

            if (!string.IsNullOrWhiteSpace(edge.B) && !hasB)
            {
                AddError(issues, "UNKNOWN_NODE", $"{path}.b", recordId, $"Edge references unknown node '{edge.B}'.", "Reference an existing node id.");
            }

            if (!double.IsFinite(edge.Metres))
            {
                AddError(issues, "NON_FINITE_NUMBER", $"{path}.metres", recordId, "Edge length must be a finite number.", "Use a finite length in metres.");
            }
            else if (edge.Metres <= 0d)
            {
                AddError(issues, "INVALID_EDGE", $"{path}.metres", recordId, "Edge length must be greater than zero.", "Use a positive length in metres.");
            }
            else if (hasA && hasB)
            {
                var a = nodeById[edge.A];
                var b = nodeById[edge.B];
                if (double.IsFinite(a.X) && double.IsFinite(a.Y) && double.IsFinite(b.X) && double.IsFinite(b.Y))
                {
                    var geometry = WayfindingGeometry.DirectDistanceMetres(a.X, a.Y, b.X, b.Y);
                    if (edge.Metres + 1e-8 < geometry)
                    {
                        AddError(
                            issues,
                            "EDGE_TOO_SHORT",
                            $"{path}.metres",
                            recordId,
                            $"Edge length {WayfindingGeometry.FormatMetres(edge.Metres)} m is shorter than its node geometry ({WayfindingGeometry.FormatMetres(geometry)} m).",
                            "Increase the edge length to at least the straight-line distance between its nodes.");
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(edge.A) && !string.IsNullOrWhiteSpace(edge.B) && !string.Equals(edge.A, edge.B, StringComparison.Ordinal))
            {
                var key = string.CompareOrdinal(edge.A, edge.B) <= 0
                    ? $"{edge.A}\u001f{edge.B}"
                    : $"{edge.B}\u001f{edge.A}";
                if (!pairs.Add(key))
                {
                    AddError(issues, "DUPLICATE_ID", path, recordId, $"Duplicate edge between '{edge.A}' and '{edge.B}'.", "Remove the duplicate edge.");
                }
            }
        }
    }

    private static void ValidateControlPoints(
        Floor floor,
        string floorPath,
        string? floorId,
        bool dimensionsValid,
        Dictionary<string, AisleNode> nodeById,
        List<FactoryMapIssue> issues)
    {
        if (floor.ControlPoints is null)
        {
            return;
        }

        var path = $"{floorPath}.controlPoints";
        if (floor.ControlPoints.Length < 2)
        {
            AddError(issues, "INVALID_CALIBRATION", path, floorId, "Survey calibration needs at least two control points.", "Add two or more survey controls.");
            return;
        }

        var valid = true;
        for (var i = 0; i < floor.ControlPoints.Length; i++)
        {
            var cp = floor.ControlPoints[i];
            var cpPath = $"{path}[{i}]";
            if (cp is null)
            {
                valid = false;
                AddError(issues, "INVALID_VALUE", cpPath, floorId, "Control point is null.", "Provide a survey control object.");
                continue;
            }

            valid &= ValidateCoordinate(cp.X, cp.Y, cpPath, floorId, floor, dimensionsValid, issues, checkBounds: true);
            if (!double.IsFinite(cp.Lat))
            {
                valid = false;
                AddError(issues, "NON_FINITE_NUMBER", $"{cpPath}.lat", floorId, "Control latitude must be a finite number.", "Use a finite latitude in degrees.");
            }
            else if (cp.Lat < -90d || cp.Lat > 90d)
            {
                valid = false;
                AddError(issues, "INVALID_RANGE", $"{cpPath}.lat", floorId, "Control latitude must be between -90 and 90.", "Use a valid WGS84 latitude.");
            }

            if (!double.IsFinite(cp.Lon))
            {
                valid = false;
                AddError(issues, "NON_FINITE_NUMBER", $"{cpPath}.lon", floorId, "Control longitude must be a finite number.", "Use a finite longitude in degrees.");
            }
            else if (cp.Lon < -180d || cp.Lon > 180d)
            {
                valid = false;
                AddError(issues, "INVALID_RANGE", $"{cpPath}.lon", floorId, "Control longitude must be between -180 and 180.", "Use a valid WGS84 longitude.");
            }
        }

        if (!valid)
        {
            return;
        }

        try
        {
            var anchors = floor.ControlPoints
                .Select(cp => new Anchor(cp.X, cp.Y, cp.Lat, cp.Lon))
                .ToArray();
            var calibration = new Calibration(anchors[0], anchors[1]);
            var residuals = calibration.ComputeResiduals(anchors);
            var maxResidual = residuals.Max(residual => residual.ResidualMetres);
            if (double.IsFinite(floor.ClockwiseDegrees) &&
                Math.Abs(WayfindingGeometry.NormalizeSignedDegrees(calibration.ClockwiseDegrees - floor.ClockwiseDegrees)) > 2d)
            {
                issues.Add(new FactoryMapIssue(
                    FactoryMapIssueSeverity.Warning,
                    "CALIBRATION_ORIENTATION",
                    $"{floorPath}.clockwiseDegrees",
                    floorId,
                    $"Recorded orientation {floor.ClockwiseDegrees.ToString("0.##", CultureInfo.InvariantCulture)}° differs from the fitted drawing-up heading {calibration.ClockwiseDegrees.ToString("0.##", CultureInfo.InvariantCulture)}°.",
                    "Reconcile clockwiseDegrees with the survey fit without applying rotation twice."));
            }

            if (floor.ControlPoints.Length >= 3 && TryGetMinimumNodeSpacing(nodeById, out var spacing))
            {
                var tolerance = spacing / 2d;
                if (maxResidual > tolerance)
                {
                    AddError(
                        issues,
                        "CALIBRATION_AMBIGUOUS",
                        path,
                        floorId,
                        $"Survey controls disagree by {WayfindingGeometry.FormatMetres(maxResidual)} m, beyond half the minimum node spacing ({WayfindingGeometry.FormatMetres(tolerance)} m).",
                        "Re-survey with consistent, widely separated control points.");
                }
            }
        }
        catch (ArgumentException ex)
        {
            AddError(issues, "INVALID_CALIBRATION", path, floorId, ex.Message, "Use two distinct survey controls away from the poles and dateline.");
        }
    }

    private static bool TryGetMinimumNodeSpacing(Dictionary<string, AisleNode> nodes, out double spacing)
    {
        spacing = double.PositiveInfinity;
        var values = nodes.Values.Where(n => double.IsFinite(n.X) && double.IsFinite(n.Y)).ToArray();
        if (values.Length < 2)
        {
            return false;
        }

        for (var i = 0; i < values.Length; i++)
        {
            for (var j = i + 1; j < values.Length; j++)
            {
                var distance = WayfindingGeometry.DirectDistanceMetres(values[i].X, values[i].Y, values[j].X, values[j].Y);
                if (distance > 0d && distance < spacing)
                {
                    spacing = distance;
                }
            }
        }

        return double.IsFinite(spacing);
    }

    private static Dictionary<string, Asset> ValidateAssets(
        FactoryMap map,
        Dictionary<string, Floor> floorById,
        Dictionary<string, FloorBounds> floorBounds,
        List<FactoryMapIssue> issues)
    {
        var assetsById = new Dictionary<string, Asset>(StringComparer.Ordinal);
        if (map.Assets is null)
        {
            AddError(issues, "MISSING_ARRAY", "$.assets", null, "Assets array is required.", "Add at least one asset.");
            return assetsById;
        }

        if (map.Assets.Length == 0)
        {
            AddError(issues, "EMPTY_COLLECTION", "$.assets", null, "Assets must not be empty.", "Add at least one asset.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < map.Assets.Length; i++)
        {
            var asset = map.Assets[i];
            var path = $"$.assets[{i}]";
            if (asset is null)
            {
                AddError(issues, "INVALID_VALUE", path, null, "Asset entry is null.", "Provide an asset object.");
                continue;
            }

            var assetId = string.IsNullOrWhiteSpace(asset.Id) ? null : asset.Id;
            RequireString(asset.Id, $"{path}.id", assetId, "Asset id", issues);
            RequireUnique(ids, asset.Id, $"{path}.id", "asset", issues);

            if (string.IsNullOrWhiteSpace(asset.Type))
            {
                AddError(issues, "MISSING_VALUE", $"{path}.type", assetId, "Asset type is required.", "Use a supported asset type.");
            }
            else if (!AssetTypes.IsSupported(asset.Type))
            {
                AddError(
                    issues,
                    "INVALID_ASSET_TYPE",
                    $"{path}.type",
                    assetId,
                    $"Unsupported asset type '{asset.Type}'.",
                    $"Use one of: {string.Join(", ", AssetTypes.All)}.");
            }

            RequireString(asset.Name, $"{path}.name", assetId, "Asset name", issues);
            RequireString(asset.Code, $"{path}.code", assetId, "Asset code", issues);
            RequireString(asset.Location, $"{path}.location", assetId, "Asset location", issues);
            RequireString(asset.FloorId, $"{path}.floorId", assetId, "Asset floor id", issues);
            RequireString(asset.Node, $"{path}.node", assetId, "Asset approach node", issues);
            RequireString(asset.ZoneId, $"{path}.zoneId", assetId, "Asset zone id", issues);

            if (asset.Keywords is null)
            {
                AddError(issues, "MISSING_ARRAY", $"{path}.keywords", assetId, "Keywords array is required.", "Add a keywords array (which may be empty).");
            }
            else
            {
                for (var k = 0; k < asset.Keywords.Length; k++)
                {
                    RequireString(asset.Keywords[k], $"{path}.keywords[{k}]", assetId, "Keyword", issues);
                }
            }

            if (asset.ErpId is not null && string.IsNullOrWhiteSpace(asset.ErpId))
            {
                AddError(issues, "INVALID_VALUE", $"{path}.erpId", assetId, "ERP id must not be empty when present.", "Remove erpId or provide a value.");
            }

            if (asset.Notes is not null && string.IsNullOrWhiteSpace(asset.Notes))
            {
                AddError(issues, "INVALID_VALUE", $"{path}.notes", assetId, "Notes must not be empty when present.", "Remove notes or provide a value.");
            }

            Floor? floor = null;
            var hasFloor = !string.IsNullOrWhiteSpace(asset.FloorId) && floorById.TryGetValue(asset.FloorId, out floor);
            if (!string.IsNullOrWhiteSpace(asset.FloorId) && !hasFloor)
            {
                AddError(
                    issues,
                    "UNKNOWN_FLOOR",
                    $"{path}.floorId",
                    assetId,
                    $"Asset references unknown floor '{asset.FloorId}'.",
                    "Reference an existing floor id.");
            }

            if (hasFloor && floor is not null)
            {
                if (!string.IsNullOrWhiteSpace(asset.Node) && !floor.Nodes.Any(node => node is not null && string.Equals(node.Id, asset.Node, StringComparison.Ordinal)))
                {
                    AddError(
                        issues,
                        "UNKNOWN_NODE",
                        $"{path}.node",
                        assetId,
                        $"Asset approach references unknown node '{asset.Node}' on floor '{floor.Id}'.",
                        "Reference a walkable node on the asset floor.");
                }

                if (!string.IsNullOrWhiteSpace(asset.ZoneId) && !floor.Zones.Any(zone => zone is not null && string.Equals(zone.Id, asset.ZoneId, StringComparison.Ordinal)))
                {
                    AddError(
                        issues,
                        "UNKNOWN_ZONE",
                        $"{path}.zoneId",
                        assetId,
                        $"Asset references unknown zone '{asset.ZoneId}' on floor '{floor.Id}'.",
                        "Reference a zone on the asset floor.");
                }

                if (asset.AisleId is not null)
                {
                    if (string.IsNullOrWhiteSpace(asset.AisleId))
                    {
                        AddError(issues, "INVALID_AISLE", $"{path}.aisleId", assetId, "Aisle id must not be empty when present.", "Use an aisle id from the zone or null.");
                    }
                    else if (!floor.Aisles.Any(aisle =>
                        aisle is not null &&
                        string.Equals(aisle.Id, asset.AisleId, StringComparison.Ordinal) &&
                        string.Equals(aisle.ZoneId, asset.ZoneId, StringComparison.Ordinal)))
                    {
                        AddError(
                            issues,
                            "INVALID_AISLE",
                            $"{path}.aisleId",
                            assetId,
                            $"Aisle '{asset.AisleId}' does not belong to zone '{asset.ZoneId}' on floor '{floor.Id}'.",
                            "Choose an aisle from the same zone or set aisleId to null.");
                    }
                }
            }

            FloorBounds bounds = default;
            var hasBounds = hasFloor && asset.FloorId is not null && floorBounds.TryGetValue(asset.FloorId, out bounds);
            var boundsValid = hasBounds && bounds.IsValid;
            ValidateCoordinate(asset.X, asset.Y, path, assetId, floor, boundsValid, issues, checkBounds: boundsValid);

            if (asset.Polygon is not null)
            {
                ValidatePolygon(asset, path, assetId, floor, bounds, boundsValid, issues);
            }

            if (!string.IsNullOrWhiteSpace(asset.Id) && !assetsById.ContainsKey(asset.Id))
            {
                assetsById.Add(asset.Id, asset);
            }
        }

        return assetsById;
    }

    private static void ValidatePolygon(
        Asset asset,
        string assetPath,
        string? assetId,
        Floor? floor,
        FloorBounds bounds,
        bool boundsValid,
        List<FactoryMapIssue> issues)
    {
        var path = $"{assetPath}.polygon";
        var polygon = asset.Polygon!;
        if (polygon.Length < 3)
        {
            AddError(issues, "INVALID_POLYGON", path, assetId, "Asset polygon needs at least three points.", "Add at least three footprint points.");
            return;
        }

        var valid = true;
        for (var i = 0; i < polygon.Length; i++)
        {
            var point = polygon[i];
            var pointPath = $"{path}[{i}]";
            if (point is null)
            {
                valid = false;
                AddError(issues, "INVALID_VALUE", pointPath, assetId, "Polygon point is null.", "Provide an x and y point.");
                continue;
            }

            if (!ValidatePointFinite(point.X, point.Y, pointPath, assetId, issues))
            {
                valid = false;
                continue;
            }

            if (boundsValid && !IsWithinBounds(point.X, point.Y, bounds.Width, bounds.Height))
            {
                valid = false;
                AddError(issues, "OUT_OF_BOUNDS", pointPath, assetId, "Polygon point is outside the floor bounds.", "Move the point inside the floor.");
            }
        }

        if (!valid)
        {
            return;
        }

        for (var i = 0; i < polygon.Length; i++)
        {
            var a1 = polygon[i];
            var a2 = polygon[(i + 1) % polygon.Length];
            for (var j = i + 1; j < polygon.Length; j++)
            {
                if (j == i + 1 || (i == 0 && j == polygon.Length - 1))
                {
                    continue;
                }

                var b1 = polygon[j];
                var b2 = polygon[(j + 1) % polygon.Length];
                if (SegmentsIntersect(a1, a2, b1, b2))
                {
                    AddError(issues, "INVALID_POLYGON", path, assetId, "Asset polygon is self-intersecting.", "Reorder the polygon points so edges do not cross.");
                    return;
                }
            }
        }
    }

    private static bool SegmentsIntersect(MapPoint a, MapPoint b, MapPoint c, MapPoint d)
    {
        static double Cross(MapPoint p, MapPoint q, MapPoint r) =>
            ((q.X - p.X) * (r.Y - p.Y)) - ((q.Y - p.Y) * (r.X - p.X));

        const double epsilon = 1e-9;
        var d1 = Cross(c, d, a);
        var d2 = Cross(c, d, b);
        var d3 = Cross(a, b, c);
        var d4 = Cross(a, b, d);
        return ((d1 > epsilon && d2 < -epsilon) || (d1 < -epsilon && d2 > epsilon)) &&
               ((d3 > epsilon && d4 < -epsilon) || (d3 < -epsilon && d4 > epsilon));
    }

    private static void ValidateBeacons(
        FactoryMap map,
        Dictionary<string, Asset> assetsById,
        List<FactoryMapIssue> issues)
    {
        if (map.Beacons is null)
        {
            AddError(issues, "MISSING_ARRAY", "$.beacons", null, "Beacons array is required.", "Add a beacons array (which may be empty).");
            return;
        }

        var boundAssets = new HashSet<string>(StringComparer.Ordinal);
        var identities = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < map.Beacons.Length; i++)
        {
            var beacon = map.Beacons[i];
            var path = $"$.beacons[{i}]";
            if (beacon is null)
            {
                AddError(issues, "INVALID_VALUE", path, null, "Beacon entry is null.", "Provide a beacon object.");
                continue;
            }

            RequireString(beacon.AssetId, $"{path}.assetId", null, "Beacon asset id", issues);
            if (!string.IsNullOrWhiteSpace(beacon.AssetId))
            {
                RequireUnique(boundAssets, beacon.AssetId, $"{path}.assetId", "beacon asset binding", issues);
                if (!assetsById.TryGetValue(beacon.AssetId, out var asset))
                {
                    AddError(issues, "INVALID_BINDING", $"{path}.assetId", beacon.AssetId, $"Beacon binding references unknown asset '{beacon.AssetId}'.", "Reference an asset of type Beacon.");
                }
                else if (!string.Equals(asset.Type, AssetTypes.Beacon, StringComparison.Ordinal))
                {
                    AddError(issues, "INVALID_BINDING", $"{path}.assetId", beacon.AssetId, $"Asset '{beacon.AssetId}' is not of type Beacon.", "Reference an asset of type Beacon.");
                }
            }

            if (beacon.Uuid == Guid.Empty)
            {
                AddError(issues, "INVALID_BINDING", $"{path}.uuid", beacon.AssetId, "Beacon uuid must not be empty.", "Use the verified advertisement UUID.");
            }

            var identity = $"{beacon.Uuid:D}:{beacon.Major.ToString(CultureInfo.InvariantCulture)}:{beacon.Minor.ToString(CultureInfo.InvariantCulture)}";
            if (!identities.Add(identity))
            {
                AddError(issues, "DUPLICATE_ID", path, beacon.AssetId, $"Duplicate beacon identity {identity}.", "Give each beacon a unique uuid/major/minor identity.");
            }
        }

        foreach (var asset in assetsById.Values)
        {
            if (string.Equals(asset.Type, AssetTypes.Beacon, StringComparison.Ordinal) &&
                !string.IsNullOrWhiteSpace(asset.Id) &&
                !boundAssets.Contains(asset.Id))
            {
                AddError(issues, "MISSING_BINDING", "$.beacons", asset.Id, $"Beacon asset '{asset.Id}' has no advertisement binding.", "Add a beacons entry with uuid, major and minor.");
            }
        }
    }

    private static void ValidateCheckpoints(
        FactoryMap map,
        Dictionary<string, Asset> assetsById,
        List<FactoryMapIssue> issues)
    {
        if (map.Checkpoints is null)
        {
            AddError(issues, "MISSING_ARRAY", "$.checkpoints", null, "Checkpoints array is required.", "Add a checkpoints array (which may be empty).");
            return;
        }

        var boundAssets = new HashSet<string>(StringComparer.Ordinal);
        var tokens = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < map.Checkpoints.Length; i++)
        {
            var checkpoint = map.Checkpoints[i];
            var path = $"$.checkpoints[{i}]";
            if (checkpoint is null)
            {
                AddError(issues, "INVALID_VALUE", path, null, "Checkpoint entry is null.", "Provide a checkpoint object.");
                continue;
            }

            RequireString(checkpoint.AssetId, $"{path}.assetId", null, "Checkpoint asset id", issues);
            if (!string.IsNullOrWhiteSpace(checkpoint.AssetId))
            {
                RequireUnique(boundAssets, checkpoint.AssetId, $"{path}.assetId", "checkpoint asset binding", issues);
                if (!assetsById.TryGetValue(checkpoint.AssetId, out var asset))
                {
                    AddError(issues, "INVALID_BINDING", $"{path}.assetId", checkpoint.AssetId, $"Checkpoint binding references unknown asset '{checkpoint.AssetId}'.", "Reference an asset of type Checkpoint.");
                }
                else if (!string.Equals(asset.Type, AssetTypes.Checkpoint, StringComparison.Ordinal))
                {
                    AddError(issues, "INVALID_BINDING", $"{path}.assetId", checkpoint.AssetId, $"Asset '{checkpoint.AssetId}' is not of type Checkpoint.", "Reference an asset of type Checkpoint.");
                }
            }

            RequireString(checkpoint.Token, $"{path}.token", checkpoint.AssetId, "Checkpoint token", issues);
            if (!string.IsNullOrWhiteSpace(checkpoint.Token) && !tokens.Add(checkpoint.Token))
            {
                AddError(
                    issues,
                    "DUPLICATE_ID",
                    $"{path}.token",
                    checkpoint.AssetId,
                    $"Duplicate checkpoint token '{checkpoint.Token}'.",
                    "Give each checkpoint a unique local token.");
            }
        }

        foreach (var asset in assetsById.Values)
        {
            if (string.Equals(asset.Type, AssetTypes.Checkpoint, StringComparison.Ordinal) &&
                !string.IsNullOrWhiteSpace(asset.Id) &&
                !boundAssets.Contains(asset.Id))
            {
                AddError(issues, "MISSING_BINDING", "$.checkpoints", asset.Id, $"Checkpoint asset '{asset.Id}' has no local token binding.", "Add a checkpoints entry with a unique local token.");
            }
        }
    }

    private static void ValidatePlan(
        Floor floor,
        string floorPath,
        string? floorId,
        string siteDirectory,
        List<FactoryMapIssue> issues)
    {
        var path = $"{floorPath}.plan";
        if (string.IsNullOrWhiteSpace(floor.Plan))
        {
            AddError(issues, "MISSING_VALUE", path, floorId, "Floor plan file name is required.", "Use a local file name such as floor.svg.");
            return;
        }

        if (!PlanNamePattern.IsMatch(floor.Plan))
        {
            AddError(
                issues,
                "EXTERNAL_PLAN",
                path,
                floorId,
                $"Plan '{floor.Plan}' must be a simple local SVG, PNG or JPEG file name in the map folder.",
                "Use a file name such as floor.svg without paths, URLs or directories.");
            return;
        }

        if (string.IsNullOrWhiteSpace(siteDirectory))
        {
            return;
        }

        var siteRoot = Path.GetFullPath(siteDirectory);
        var planPath = Path.GetFullPath(Path.Combine(siteRoot, floor.Plan));
        if (!PathEquals(Path.GetDirectoryName(planPath), siteRoot))
        {
            AddError(issues, "EXTERNAL_PLAN", path, floorId, "Plan path resolves outside the map folder.", "Place the plan beside map.json.");
            return;
        }

        if (!File.Exists(planPath))
        {
            AddError(issues, "MISSING_PLAN", path, floorId, $"Plan file '{floor.Plan}' was not found beside map.json.", "Add the plan file to the map folder.");
            return;
        }

        var info = new FileInfo(planPath);
        if (info.LinkTarget is not null || (info.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            AddError(issues, "EXTERNAL_PLAN", path, floorId, $"Plan '{floor.Plan}' is a link.", "Replace the link with a regular local file.");
            return;
        }

        if (info.Length > MaximumPlanBytes)
        {
            AddError(issues, "PLAN_TOO_LARGE", path, floorId, $"Plan '{floor.Plan}' exceeds the {MaximumPlanBytes / (1024 * 1024)} MB limit.", "Use a smaller local plan file.");
            return;
        }

        if (floor.Plan.EndsWith(".svg", StringComparison.Ordinal))
        {
            ValidateSvgPlan(planPath, path, floorId, issues);
        }
        else
        {
            ValidateRasterPlan(planPath, floor.Plan, path, floorId, issues);
        }
    }

    private static void ValidateSvgPlan(string path, string issuePath, string? floorId, List<FactoryMapIssue> issues)
    {
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AddError(issues, "INVALID_PLAN", issuePath, floorId, $"Plan file '{Path.GetFileName(path)}' could not be read.", "Verify the file is readable.");
            return;
        }

        if (UnsafeSvgPattern.IsMatch(text))
        {
            AddError(
                issues,
                "UNSAFE_PLAN",
                issuePath,
                floorId,
                "SVG contains scripts, entities, links or external references.",
                "Remove active and external content from the SVG.");
            return;
        }

        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreComments = true,
            };
            using var reader = XmlReader.Create(path, settings);
            XDocument.Load(reader, LoadOptions.None);
        }
        catch (Exception ex) when (ex is XmlException or IOException)
        {
            AddError(issues, "INVALID_PLAN", issuePath, floorId, "SVG plan could not be parsed.", "Replace or repair the SVG file.");
        }
    }

    private static void ValidateRasterPlan(
        string path,
        string fileName,
        string issuePath,
        string? floorId,
        List<FactoryMapIssue> issues)
    {
        Span<byte> header = stackalloc byte[8];
        int read;
        try
        {
            using var stream = File.OpenRead(path);
            read = stream.Read(header);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AddError(issues, "INVALID_PLAN", issuePath, floorId, $"Plan file '{fileName}' could not be read.", "Verify the file is readable.");
            return;
        }

        var isPng = read >= 8 &&
            header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
            header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;
        var isJpeg = read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        var valid = fileName.EndsWith(".png", StringComparison.Ordinal) ? isPng : isJpeg;
        if (!valid)
        {
            AddError(
                issues,
                "INVALID_PLAN",
                issuePath,
                floorId,
                $"Plan '{fileName}' does not match the PNG or JPEG format implied by its extension.",
                "Replace the plan with a valid local image.");
        }
    }

    private static Dictionary<string, FloorBounds> BuildFloorBounds(FactoryMap map)
    {
        var result = new Dictionary<string, FloorBounds>(StringComparer.Ordinal);
        if (map.Floors is null)
        {
            return result;
        }

        foreach (var floor in map.Floors)
        {
            if (floor is null || string.IsNullOrWhiteSpace(floor.Id) || result.ContainsKey(floor.Id))
            {
                continue;
            }

            var valid = double.IsFinite(floor.Width) && double.IsFinite(floor.Height) && floor.Width > 0d && floor.Height > 0d;
            result.Add(floor.Id, new FloorBounds(floor.Width, floor.Height, valid));
        }

        return result;
    }

    private static bool ValidateCoordinate(
        double x,
        double y,
        string path,
        string? recordId,
        Floor? floor,
        bool dimensionsValid,
        List<FactoryMapIssue> issues,
        bool checkBounds = true)
    {
        var valid = ValidatePointFinite(x, y, path, recordId, issues);
        if (valid && checkBounds && dimensionsValid && floor is not null && !IsWithinBounds(x, y, floor.Width, floor.Height))
        {
            AddError(issues, "OUT_OF_BOUNDS", path, recordId, "Coordinate is outside the floor bounds.", "Move the point inside the floor dimensions.");
            return false;
        }

        return valid;
    }

    private static bool ValidatePointFinite(double x, double y, string path, string? recordId, List<FactoryMapIssue> issues)
    {
        var valid = true;
        if (!double.IsFinite(x))
        {
            valid = false;
            AddError(issues, "NON_FINITE_NUMBER", $"{path}.x", recordId, "X coordinate must be a finite number.", "Use a finite coordinate in metres.");
        }

        if (!double.IsFinite(y))
        {
            valid = false;
            AddError(issues, "NON_FINITE_NUMBER", $"{path}.y", recordId, "Y coordinate must be a finite number.", "Use a finite coordinate in metres.");
        }

        return valid;
    }

    private static bool IsWithinBounds(double x, double y, double width, double height) =>
        x >= 0d && x <= width && y >= 0d && y <= height;

    private static void RequireString(
        string? value,
        string path,
        string? recordId,
        string label,
        List<FactoryMapIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            AddError(issues, "MISSING_VALUE", path, recordId, $"{label} is required.", $"Provide a non-empty value for {label.ToLowerInvariant()}.");
        }
    }

    private static void RequireUnique(
        HashSet<string> seen,
        string? value,
        string path,
        string kind,
        List<FactoryMapIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (!seen.Add(value))
        {
            AddError(issues, "DUPLICATE_ID", path, value, $"Duplicate {kind} id '{value}'.", $"Rename or remove the duplicate {kind} id.");
        }
    }

    private static bool IsSafeSegment(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value is "." or "..")
        {
            return false;
        }

        return value.IndexOfAny(['/', '\\']) < 0 &&
            value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
            !value.Any(char.IsControl);
    }

    private static bool PathEquals(string? left, string? right)
    {
        if (left is null || right is null)
        {
            return false;
        }

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(Path.TrimEndingDirectorySeparator(left), Path.TrimEndingDirectorySeparator(right), comparison);
    }

    private static void AddError(
        List<FactoryMapIssue> issues,
        string code,
        string path,
        string? recordId,
        string message,
        string action)
    {
        issues.Add(new FactoryMapIssue(FactoryMapIssueSeverity.Error, code, path, recordId, message, action));
    }

    private readonly record struct FloorBounds(double Width, double Height, bool IsValid);
}
