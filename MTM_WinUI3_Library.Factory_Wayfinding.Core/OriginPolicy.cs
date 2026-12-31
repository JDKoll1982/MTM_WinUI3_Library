namespace MTM_WinUI3_Library.Factory_Wayfinding.Core;

/// <summary>The outcome of validating one position sample against the loaded map.</summary>
public sealed record OriginResolution(
    bool Accepted,
    PositionSample? Position,
    Endpoint? Endpoint,
    string SourceLabel,
    string? Prompt,
    string? Rejection)
{
    public static OriginResolution Reject(string rejection) =>
        new(false, null, null, string.Empty, null, rejection);

    public static OriginResolution Accept(
        PositionSample position,
        Endpoint? endpoint,
        string sourceLabel,
        string? prompt = null) =>
        new(true, position, endpoint, sourceLabel, prompt, null);
}

/// <summary>
/// Validates one position sample against the loaded map before it can become a starting point:
/// floor extents for every source, checkpoint-derived manual coordinates and advertisement-bound,
/// zone-checked beacons that use their authored approach node.
/// </summary>
public static class OriginPolicy
{
    public const double BeaconZoneTolerance = 12d;

    public const double ManualCoordinateTolerance = 0.5d;

    public static OriginResolution Resolve(
        FactoryMap? map,
        PositionSample sample,
        double maximumGpsAccuracyMetres = 50d)
    {
        if (map is null
            || string.IsNullOrWhiteSpace(sample.FloorId)
            || !double.IsFinite(sample.X)
            || !double.IsFinite(sample.Y))
        {
            return OriginResolution.Reject(
                "Location rejected: it is not on a floor in the loaded map. Choose a checkpoint.");
        }

        var floor = (map.Floors ?? []).FirstOrDefault(item =>
            item is not null && string.Equals(item.Id, sample.FloorId, StringComparison.Ordinal));
        if (floor is null)
        {
            return OriginResolution.Reject(
                "Location rejected: it is not on a floor in the loaded map. Choose a checkpoint.");
        }

        if (!IsInsideFloor(floor, sample.X, sample.Y))
        {
            return OriginResolution.Reject(
                $"Location rejected: point ({sample.X:0.##}, {sample.Y:0.##}) is outside the extents of floor '{floor.Id}'. Choose a checkpoint.");
        }

        return sample.Source switch
        {
            Source.Manual => ResolveManual(map, floor, sample),
            Source.Satellite => ResolveSatellite(floor, sample, maximumGpsAccuracyMetres),
            Source.Beacon => ResolveBeacon(map, floor, sample),
            _ => OriginResolution.Reject("Location rejected: the positioning source is not supported."),
        };
    }

    public static bool IsInsideFloor(Floor? floor, double x, double y) =>
        floor is not null
        && double.IsFinite(x)
        && double.IsFinite(y)
        && double.IsFinite(floor.Width)
        && double.IsFinite(floor.Height)
        && floor.Width > 0d
        && floor.Height > 0d
        && x >= 0d
        && x <= floor.Width
        && y >= 0d
        && y <= floor.Height;

    private static OriginResolution ResolveManual(FactoryMap map, Floor floor, PositionSample sample)
    {
        if (string.IsNullOrWhiteSpace(sample.CheckpointId))
        {
            return OriginResolution.Reject(
                "Manual location rejected: checkpoint identifier is missing. Choose a checkpoint.");
        }

        var checkpoint = (map.Assets ?? []).FirstOrDefault(asset =>
            asset is not null
            && string.Equals(asset.Id, sample.CheckpointId, StringComparison.Ordinal)
            && string.Equals(asset.Type, AssetTypes.Checkpoint, StringComparison.Ordinal)
            && string.Equals(asset.FloorId, sample.FloorId, StringComparison.Ordinal));
        if (checkpoint is null)
        {
            return OriginResolution.Reject(
                $"Manual location rejected: checkpoint '{sample.CheckpointId}' was not found on this floor. Choose a checkpoint.");
        }

        if (!IsInsideFloor(floor, checkpoint.X, checkpoint.Y))
        {
            return OriginResolution.Reject(
                $"Manual location rejected: checkpoint '{checkpoint.Code}' has no usable position on this floor. Choose another checkpoint.");
        }

        var disagreement = Math.Max(
            Math.Abs(sample.X - checkpoint.X),
            Math.Abs(sample.Y - checkpoint.Y));
        if (disagreement > ManualCoordinateTolerance)
        {
            return OriginResolution.Reject(
                $"Manual location rejected: supplied coordinates disagree with checkpoint '{checkpoint.Code}'. Choose the checkpoint again.");
        }

        var position = sample with
        {
            X = checkpoint.X,
            Y = checkpoint.Y,
            Zone = string.IsNullOrWhiteSpace(checkpoint.ZoneId) ? sample.Zone : checkpoint.ZoneId,
        };
        var sourceLabel = $"Manual · {checkpoint.Code} {checkpoint.Name}";
        if (string.IsNullOrWhiteSpace(checkpoint.Node))
        {
            return OriginResolution.Accept(
                position,
                null,
                sourceLabel,
                "This checkpoint has no walkable approach point; choose another checkpoint.");
        }

        return OriginResolution.Accept(position, new Endpoint(floor.Id, checkpoint.Node), sourceLabel);
    }

    private static OriginResolution ResolveSatellite(
        Floor floor,
        PositionSample sample,
        double maximumGpsAccuracyMetres)
    {
        var accuracy = sample.Accuracy ?? double.NaN;
        if (!PositionPolicy.AcceptFix(true, accuracy, maximumGpsAccuracyMetres))
        {
            return OriginResolution.Reject(
                double.IsFinite(accuracy) && accuracy >= 0d
                    ? $"Satellite GPS fix rejected: accuracy {WayfindingGeometry.FormatMetres(accuracy)} m exceeds the configured {WayfindingGeometry.FormatMetres(maximumGpsAccuracyMetres)} m maximum. Choose a checkpoint."
                    : "Satellite GPS fix rejected: accuracy is unavailable. Choose a checkpoint.");
        }

        var sourceLabel = $"Satellite GPS ±{WayfindingGeometry.FormatMetres(accuracy)} m";
        var nearest = FindNodesWithin(floor, sample.X, sample.Y, Math.Max(accuracy, 1d));
        if (nearest.Count == 1)
        {
            return OriginResolution.Accept(sample, new Endpoint(floor.Id, nearest[0].Node.Id), sourceLabel);
        }

        var prompt = nearest.Count > 1
            ? "GPS uncertainty covers more than one walkable aisle; choose a checkpoint."
            : $"GPS fix is not within {WayfindingGeometry.FormatMetres(Math.Max(accuracy, 1d))} m of a walkable aisle; choose a checkpoint.";
        return OriginResolution.Accept(sample, null, sourceLabel, prompt);
    }

    private static OriginResolution ResolveBeacon(FactoryMap map, Floor floor, PositionSample sample)
    {
        if (string.IsNullOrWhiteSpace(sample.BeaconId))
        {
            return OriginResolution.Reject(
                "Beacon reading rejected: beacon identifier is missing. Choose a checkpoint.");
        }

        var beacon = (map.Assets ?? []).FirstOrDefault(asset =>
            asset is not null && string.Equals(asset.Id, sample.BeaconId, StringComparison.Ordinal));
        if (beacon is null)
        {
            return OriginResolution.Reject(
                $"Beacon reading rejected: beacon '{sample.BeaconId}' does not exist in the loaded map. Choose a checkpoint.");
        }

        if (!string.Equals(beacon.Type, AssetTypes.Beacon, StringComparison.Ordinal))
        {
            return OriginResolution.Reject(
                $"Beacon reading rejected: asset '{sample.BeaconId}' is a {beacon.Type}, not a beacon. Choose a checkpoint.");
        }

        if (!string.Equals(beacon.FloorId, sample.FloorId, StringComparison.Ordinal))
        {
            return OriginResolution.Reject(
                $"Beacon reading rejected: beacon '{beacon.Code}' belongs to floor '{beacon.FloorId}', not '{sample.FloorId}'. Choose a checkpoint.");
        }

        var binding = (map.Beacons ?? []).FirstOrDefault(entry =>
            entry is not null && string.Equals(entry.AssetId, beacon.Id, StringComparison.Ordinal));
        if (binding is null || binding.Uuid == Guid.Empty)
        {
            return OriginResolution.Reject(
                $"Beacon reading rejected: beacon '{beacon.Code}' has no advertisement binding in the loaded map. Choose a checkpoint.");
        }

        if (string.IsNullOrWhiteSpace(beacon.ZoneId)
            || !(floor.Zones ?? []).Any(zone =>
                zone is not null && string.Equals(zone.Id, beacon.ZoneId, StringComparison.Ordinal)))
        {
            return OriginResolution.Reject(
                $"Beacon reading rejected: beacon '{beacon.Code}' has no assigned zone on this floor. Choose a checkpoint.");
        }

        if (!IsInsideFloor(floor, beacon.X, beacon.Y))
        {
            return OriginResolution.Reject(
                $"Beacon reading rejected: beacon '{beacon.Code}' has no usable position on this floor. Choose a checkpoint.");
        }

        var distance = WayfindingGeometry.DirectDistanceMetres(beacon.X, beacon.Y, sample.X, sample.Y);
        if (!double.IsFinite(distance) || distance > BeaconZoneTolerance)
        {
            return OriginResolution.Reject(
                $"Beacon reading rejected: the estimate is {WayfindingGeometry.FormatMetres(distance)} m from beacon '{beacon.Code}', outside its assigned zone '{beacon.ZoneId}' ({WayfindingGeometry.FormatMetres(BeaconZoneTolerance)} m). Choose a checkpoint.");
        }

        var zoneLabel = string.IsNullOrWhiteSpace(beacon.Location) ? beacon.ZoneId : beacon.Location;
        var sourceLabel = $"Beacon · {beacon.Code} approx. {zoneLabel}";
        var position = sample with { Zone = beacon.ZoneId };
        if (string.IsNullOrWhiteSpace(beacon.Node)
            || !(floor.Nodes ?? []).Any(node =>
                node is not null && string.Equals(node.Id, beacon.Node, StringComparison.Ordinal)))
        {
            return OriginResolution.Accept(
                position,
                null,
                sourceLabel,
                "This beacon has no walkable approach point; choose another checkpoint.");
        }

        return OriginResolution.Accept(position, new Endpoint(floor.Id, beacon.Node), sourceLabel);
    }

    private static List<(AisleNode Node, double Distance)> FindNodesWithin(
        Floor floor,
        double x,
        double y,
        double tolerance)
    {
        var matches = new List<(AisleNode Node, double Distance)>();
        if (floor.Nodes is null)
        {
            return matches;
        }

        foreach (var node in floor.Nodes)
        {
            if (node is null || string.IsNullOrWhiteSpace(node.Id) || !double.IsFinite(node.X) || !double.IsFinite(node.Y))
            {
                continue;
            }

            var distance = WayfindingGeometry.DirectDistanceMetres(node.X, node.Y, x, y);
            if (distance <= tolerance + 1e-6)
            {
                matches.Add((node, distance));
            }
        }

        matches.Sort((left, right) => left.Distance.CompareTo(right.Distance));
        return matches;
    }
}
