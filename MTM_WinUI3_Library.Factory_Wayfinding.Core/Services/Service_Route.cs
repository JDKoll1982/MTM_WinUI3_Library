namespace MTM_WinUI3_Library.Factory_Wayfinding.Core;

/// <summary>
/// Single-floor route planner over the authored walkable aisle graph. Endpoints are approved
/// approach nodes; asset overloads resolve the asset's approach node rather than its pin centre.
/// </summary>
public sealed class Service_Route : IRouteService
{
    private readonly FactoryMap map;
    private readonly Dictionary<string, Floor> floorsById;

    public Service_Route(FactoryMap map)
    {
        this.map = map ?? throw new ArgumentNullException(nameof(map));
        floorsById = new Dictionary<string, Floor>(StringComparer.Ordinal);
        if (map.Floors is not null)
        {
            foreach (var floor in map.Floors)
            {
                if (floor is not null &&
                    !string.IsNullOrWhiteSpace(floor.Id) &&
                    !floorsById.ContainsKey(floor.Id))
                {
                    floorsById.Add(floor.Id, floor);
                }
            }
        }
    }

    public FactoryMap Map => map;

    public RouteResult FindRoute(Endpoint? from, Endpoint? to, CancellationToken cancellationToken = default) =>
        FindRouteCore(from, to, null, cancellationToken);

    public RouteResult FindRouteToAsset(
        Endpoint? from,
        string? assetId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(assetId))
        {
            return RouteResult.Failure(RouteStatus.InvalidTarget, "Destination asset was not specified.");
        }

        Asset? asset = null;
        if (map.Assets is not null)
        {
            foreach (var candidate in map.Assets)
            {
                if (candidate is not null && string.Equals(candidate.Id, assetId, StringComparison.Ordinal))
                {
                    asset = candidate;
                    break;
                }
            }
        }

        if (asset is null || string.IsNullOrWhiteSpace(asset.FloorId) || string.IsNullOrWhiteSpace(asset.Node))
        {
            return RouteResult.Failure(RouteStatus.InvalidTarget, $"Destination asset '{assetId}' was not found.");
        }

        return FindRouteCore(from, new Endpoint(asset.FloorId, asset.Node), asset, cancellationToken);
    }

    private RouteResult FindRouteCore(
        Endpoint? from,
        Endpoint? to,
        Asset? destinationAsset,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (from is null || string.IsNullOrWhiteSpace(from.FloorId) || string.IsNullOrWhiteSpace(from.Node))
        {
            return RouteResult.Failure(RouteStatus.NeedsStart, "Choose a starting checkpoint.");
        }

        if (to is null || string.IsNullOrWhiteSpace(to.FloorId) || string.IsNullOrWhiteSpace(to.Node))
        {
            return RouteResult.Failure(
                RouteStatus.InvalidTarget,
                destinationAsset is null
                    ? "Destination was not found."
                    : $"Destination asset '{destinationAsset.Code}' has no walkable approach.");
        }

        if (!floorsById.TryGetValue(to.FloorId, out var toFloor) || FindNode(toFloor, to.Node) is null)
        {
            return RouteResult.Failure(
                RouteStatus.InvalidTarget,
                destinationAsset is null
                    ? $"Destination '{to.Node}' was not found."
                    : $"Destination asset '{destinationAsset.Code}' does not have a valid approach point.");
        }

        var aisleId = ResolveDestinationAisleId(toFloor, to.Node, destinationAsset);
        var destinationLabel = BuildDestinationLabel(toFloor, to.Node, destinationAsset, aisleId);

        if (!string.Equals(from.FloorId, to.FloorId, StringComparison.Ordinal))
        {
            var floorName = string.IsNullOrWhiteSpace(toFloor.Name) ? toFloor.Id : toFloor.Name;
            var message = destinationAsset is null
                ? $"Destination is on {floorName}; cross-floor routing is not available."
                : $"{destinationAsset.Code} is on {floorName}; cross-floor routing is not available.";
            return RouteResult.Failure(RouteStatus.WrongFloor, message);
        }

        var fromNode = FindNode(toFloor, from.Node);
        if (fromNode is null)
        {
            return RouteResult.Failure(
                RouteStatus.NeedsStart,
                "The starting point is not on a walkable aisle. Choose a checkpoint.");
        }

        var toNode = FindNode(toFloor, to.Node)!;
        if (string.Equals(from.Node, to.Node, StringComparison.Ordinal))
        {
            var arrival = $"You are already at {destinationLabel}.";
            var arrivalStep = new RouteStep(1, "Arrive", string.Empty, 0d, 0d, 0d, "Approach point", destinationLabel);
            var sameNodeRoute = new Route(
                0d,
                [toNode],
                [arrivalStep],
                0d,
                arrival,
                toFloor.Id);
            return RouteResult.Success(sameNodeRoute);
        }

        var nodeById = BuildNodeIndex(toFloor);
        var adjacency = BuildAdjacency(toFloor);
        var best = new Dictionary<string, double>(StringComparer.Ordinal) { [from.Node] = 0d };
        var parent = new Dictionary<string, (string From, double Metres)>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var queue = new PriorityQueue<string, (double Cost, string Node)>(
            Comparer<(double Cost, string Node)>.Create((left, right) =>
            {
                var costComparison = left.Cost.CompareTo(right.Cost);
                return costComparison != 0
                    ? costComparison
                    : StringComparer.Ordinal.Compare(left.Node, right.Node);
            }));
        queue.Enqueue(from.Node, (0d, from.Node));
        var found = false;

        while (queue.TryDequeue(out var id, out var priority))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!best.TryGetValue(id, out var known) || priority.Cost > known)
            {
                continue;
            }

            if (!visited.Add(id))
            {
                continue;
            }

            if (string.Equals(id, to.Node, StringComparison.Ordinal))
            {
                found = true;
                break;
            }

            if (!adjacency.TryGetValue(id, out var edges))
            {
                continue;
            }

            foreach (var edge in edges)
            {
                var total = priority.Cost + edge.Metres;
                if (best.TryGetValue(edge.To, out var old) && old <= total)
                {
                    continue;
                }

                best[edge.To] = total;
                parent[edge.To] = (id, edge.Metres);
                queue.Enqueue(edge.To, (total, edge.To));
            }
        }

        if (!found)
        {
            return RouteResult.Failure(
                RouteStatus.Unreachable,
                "No open path to the destination. Choose another starting point.");
        }

        var segments = new List<Segment>();
        var current = to.Node;
        while (!string.Equals(current, from.Node, StringComparison.Ordinal))
        {
            var step = parent[current];
            segments.Add(new Segment(nodeById[step.From], nodeById[current], step.Metres));
            current = step.From;
        }

        segments.Reverse();
        var polyline = new List<AisleNode> { fromNode };
        foreach (var segment in segments)
        {
            polyline.Add(segment.To);
        }

        var steps = BuildSteps(toFloor, segments, aisleId, destinationLabel);
        var totalMetres = best[to.Node];
        var directDistance = ComputeDirectDistance(toFloor, from.Node, fromNode, toNode, destinationAsset);
        var route = new Route(
            totalMetres,
            polyline,
            steps,
            directDistance,
            destinationLabel,
            toFloor.Id);
        return RouteResult.Success(route);
    }

    private static List<RouteStep> BuildSteps(
        Floor floor,
        IReadOnlyList<Segment> segments,
        string? destinationAisleId,
        string destinationLabel)
    {
        var orientation = double.IsFinite(floor.ClockwiseDegrees) ? floor.ClockwiseDegrees : 0d;
        var legs = new List<Leg>();
        foreach (var segment in segments)
        {
            var dx = segment.To.X - segment.From.X;
            var dy = segment.To.Y - segment.From.Y;
            var planHeading = WayfindingGeometry.PlanHeadingDegrees(dx, dy);
            var heading = double.IsFinite(planHeading)
                ? WayfindingGeometry.NormalizeHeading(planHeading + orientation)
                : (legs.Count > 0 ? legs[^1].HeadingDegrees : 0d);

            if (legs.Count > 0)
            {
                var turn = WayfindingGeometry.NormalizeSignedDegrees(heading - legs[^1].HeadingDegrees);
                if (double.IsFinite(turn) && Math.Abs(turn) <= 15d)
                {
                    legs[^1] = legs[^1] with { Metres = legs[^1].Metres + segment.Metres };
                    continue;
                }

                legs.Add(new Leg(heading, turn, segment.Metres));
            }
            else
            {
                legs.Add(new Leg(heading, 0d, segment.Metres));
            }
        }

        var aisleLabel = string.IsNullOrWhiteSpace(destinationAisleId) ? null : $"Aisle {destinationAisleId}";
        var steps = new List<RouteStep>(legs.Count + 1);
        for (var i = 0; i < legs.Count; i++)
        {
            var leg = legs[i];
            var headingWord = WayfindingGeometry.CompassPoint(leg.HeadingDegrees);
            string instruction;
            string kind;
            if (i == 0)
            {
                instruction = $"Head {headingWord}";
                kind = "Head";
            }
            else if (Math.Abs(leg.TurnDegrees) > 165d)
            {
                instruction = $"Turn around toward {headingWord}";
                kind = "TurnAround";
            }
            else if (leg.TurnDegrees > 0d)
            {
                instruction = $"Turn right toward {headingWord}";
                kind = "TurnRight";
            }
            else
            {
                instruction = $"Turn left toward {headingWord}";
                kind = "TurnLeft";
            }

            var detail = $"Walk {WayfindingGeometry.FormatMetres(leg.Metres)} m";
            if (i == legs.Count - 1 && aisleLabel is not null)
            {
                detail += $" along {aisleLabel}";
            }

            steps.Add(new RouteStep(
                i + 1,
                kind,
                headingWord,
                leg.HeadingDegrees,
                leg.TurnDegrees,
                leg.Metres,
                instruction,
                detail));
        }

        var lastHeading = legs.Count > 0 ? legs[^1].HeadingDegrees : 0d;
        steps.Add(new RouteStep(
            steps.Count + 1,
            "Arrive",
            string.Empty,
            lastHeading,
            0d,
            0d,
            "Approach point",
            destinationLabel));
        return steps;
    }

    private double ComputeDirectDistance(
        Floor floor,
        string fromNodeId,
        AisleNode fromNode,
        AisleNode toNode,
        Asset? destinationAsset)
    {
        if (destinationAsset is not null && map.Assets is not null)
        {
            Asset? originCheckpoint = null;
            var matches = 0;
            foreach (var asset in map.Assets)
            {
                if (asset is null ||
                    !string.Equals(asset.FloorId, floor.Id, StringComparison.Ordinal) ||
                    !string.Equals(asset.Type, AssetTypes.Checkpoint, StringComparison.Ordinal) ||
                    !string.Equals(asset.Node, fromNodeId, StringComparison.Ordinal))
                {
                    continue;
                }

                originCheckpoint = asset;
                matches++;
            }

            if (matches == 1 && originCheckpoint is not null)
            {
                return WayfindingGeometry.DirectDistanceMetres(
                    originCheckpoint.X,
                    originCheckpoint.Y,
                    destinationAsset.X,
                    destinationAsset.Y);
            }
        }

        return WayfindingGeometry.DirectDistanceMetres(fromNode.X, fromNode.Y, toNode.X, toNode.Y);
    }

    private string? ResolveDestinationAisleId(Floor floor, string nodeId, Asset? destinationAsset)
    {
        if (floor.Aisles is null)
        {
            return null;
        }

        bool IsKnownAisle(string? id) =>
            !string.IsNullOrWhiteSpace(id) &&
            floor.Aisles.Any(aisle => aisle is not null && string.Equals(aisle.Id, id, StringComparison.Ordinal));

        if (destinationAsset is not null && IsKnownAisle(destinationAsset.AisleId))
        {
            return destinationAsset.AisleId;
        }

        var aisleIds = new HashSet<string>(StringComparer.Ordinal);
        if (map.Assets is not null)
        {
            foreach (var asset in map.Assets)
            {
                if (asset is null ||
                    !string.Equals(asset.FloorId, floor.Id, StringComparison.Ordinal) ||
                    !string.Equals(asset.Node, nodeId, StringComparison.Ordinal) ||
                    !IsKnownAisle(asset.AisleId))
                {
                    continue;
                }

                aisleIds.Add(asset.AisleId!);
            }
        }

        return aisleIds.Count == 1 ? aisleIds.First() : null;
    }

    private static string BuildDestinationLabel(Floor floor, string nodeId, Asset? asset, string? aisleId)
    {
        if (asset is not null)
        {
            return new LocationText(asset.Code, asset.Location, floor.Name ?? string.Empty).ToString();
        }

        return string.IsNullOrWhiteSpace(aisleId)
            ? $"Approach point {nodeId}"
            : $"Aisle {aisleId} approach point";
    }

    private static AisleNode? FindNode(Floor floor, string nodeId)
    {
        if (floor.Nodes is null)
        {
            return null;
        }

        foreach (var node in floor.Nodes)
        {
            if (node is not null && string.Equals(node.Id, nodeId, StringComparison.Ordinal))
            {
                return node;
            }
        }

        return null;
    }

    private static Dictionary<string, AisleNode> BuildNodeIndex(Floor floor)
    {
        var index = new Dictionary<string, AisleNode>(StringComparer.Ordinal);
        if (floor.Nodes is null)
        {
            return index;
        }

        foreach (var node in floor.Nodes)
        {
            if (node is not null &&
                !string.IsNullOrWhiteSpace(node.Id) &&
                !index.ContainsKey(node.Id))
            {
                index.Add(node.Id, node);
            }
        }

        return index;
    }

    private static Dictionary<string, List<EdgeStep>> BuildAdjacency(Floor floor)
    {
        var adjacency = new Dictionary<string, List<EdgeStep>>(StringComparer.Ordinal);
        if (floor.Nodes is not null)
        {
            foreach (var node in floor.Nodes)
            {
                if (node is not null &&
                    !string.IsNullOrWhiteSpace(node.Id) &&
                    !adjacency.ContainsKey(node.Id))
                {
                    adjacency.Add(node.Id, new List<EdgeStep>());
                }
            }
        }

        if (floor.Edges is null)
        {
            return adjacency;
        }

        foreach (var edge in floor.Edges)
        {
            if (edge is null ||
                !edge.Open ||
                !double.IsFinite(edge.Metres) ||
                edge.Metres <= 0d ||
                edge.A is null ||
                edge.B is null ||
                !adjacency.ContainsKey(edge.A) ||
                !adjacency.ContainsKey(edge.B))
            {
                continue;
            }

            adjacency[edge.A].Add(new EdgeStep(edge.B, edge.Metres));
            adjacency[edge.B].Add(new EdgeStep(edge.A, edge.Metres));
        }

        return adjacency;
    }

    private readonly record struct EdgeStep(string To, double Metres);

    private readonly record struct Segment(AisleNode From, AisleNode To, double Metres);

    private sealed record Leg(double HeadingDegrees, double TurnDegrees, double Metres);
}
