using System.Text.Json.Serialization;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Core;

/// <summary>Supported v1 asset types. Values are case-sensitive and match the map schema.</summary>
public static class AssetTypes
{
    public const string Beacon = "Beacon";
    public const string Checkpoint = "Checkpoint";
    public const string Equipment = "Equipment";
    public const string Press = "Press";
    public const string Rack = "Rack";
    public const string Zone = "Zone";

    public static IReadOnlyList<string> All { get; } = [Beacon, Checkpoint, Equipment, Press, Rack, Zone];

    public static bool IsSupported(string? type) => type is not null && All.Contains(type, StringComparer.Ordinal);
}

public sealed record Building(string Id, string Name);

public sealed record Zone(string Id, string Name);

public sealed record Aisle(string Id, string ZoneId);

public sealed record AisleNode(string Id, double X, double Y);

public sealed record AisleEdge(string A, string B, double Metres, bool Open);

public sealed record ControlPoint(double X, double Y, double Lat, double Lon);

public sealed record MapPoint(double X, double Y);

public sealed record Asset(
    string Id,
    string Type,
    string Name,
    string Code,
    string Location,
    string FloorId,
    string Node,
    double X,
    double Y,
    string[] Keywords,
    string ZoneId,
    string? ErpId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? AisleId = null,
    string? Notes = null,
    MapPoint[]? Polygon = null);

public sealed record Checkpoint(string AssetId, string Token);

public sealed record Beacon(string AssetId, Guid Uuid, ushort Major, ushort Minor);

public sealed record Floor(
    string Id,
    string BuildingId,
    string Name,
    string Plan,
    double Width,
    double Height,
    string Origin,
    double ClockwiseDegrees,
    Zone[] Zones,
    Aisle[] Aisles,
    AisleNode[] Nodes,
    AisleEdge[] Edges,
    ControlPoint[]? ControlPoints = null);

/// <summary>
/// Full versioned map document. A loaded instance is one immutable revision used by search and
/// routing snapshots.
/// </summary>
public sealed record FactoryMap(
    int SchemaVersion,
    int Revision,
    string Site,
    Building[] Buildings,
    Floor[] Floors,
    Asset[] Assets,
    Beacon[] Beacons,
    Checkpoint[] Checkpoints)
{
    public const int CurrentSchemaVersion = 1;

    public static FactoryMap ReadDemo(Stream input) => FactoryMapJson.ReadDemo(input);
}

public sealed record LocationText(string Code, string Location, string Floor)
{
    public override string ToString() => $"{Code} · {Location} · {Floor}";
}

public sealed record SearchOptions(string? FloorId = null, int Limit = 50, PositionSample? Origin = null);

public sealed record AssetSearchResult(
    Asset Asset,
    string FloorName,
    LocationText LocationText,
    double? DistanceMetres)
{
    public string Id => Asset.Id;
    public string Code => Asset.Code;
    public string Name => Asset.Name;
    public string Type => Asset.Type;
    public string FloorId => Asset.FloorId;
}

public sealed record Endpoint(string FloorId, string Node);

public enum RouteStatus
{
    Success,
    NeedsStart,
    WrongFloor,
    Unreachable,
    InvalidTarget,
}

public sealed record RouteStep(
    int Number,
    string Kind,
    string Heading,
    double HeadingDegrees,
    double TurnDegrees,
    double Metres,
    string Instruction,
    string Detail);

public sealed record Route(
    double Metres,
    IReadOnlyList<AisleNode> Polyline,
    IReadOnlyList<RouteStep> Steps,
    double DirectDistanceMetres,
    string ArrivalText,
    string FloorId);

public sealed record RouteResult(RouteStatus Status, Route? Route, string Message)
{
    public bool IsSuccess => Status == RouteStatus.Success && Route is not null;

    public static RouteResult Success(Route route) => new(RouteStatus.Success, route, route.ArrivalText);

    public static RouteResult Failure(RouteStatus status, string message) => new(status, null, message);
}

public enum FactoryMapIssueSeverity
{
    Warning,
    Error,
}

public sealed record FactoryMapIssue(
    FactoryMapIssueSeverity Severity,
    string Code,
    string Path,
    string? RecordId,
    string Message,
    string Action);

public sealed record FactoryMapValidationResult(IReadOnlyList<FactoryMapIssue> Issues)
{
    public bool IsValid => !Issues.Any(issue => issue.Severity == FactoryMapIssueSeverity.Error);

    public IReadOnlyList<FactoryMapIssue> Errors =>
        Issues.Where(issue => issue.Severity == FactoryMapIssueSeverity.Error).ToArray();

    public static FactoryMapValidationResult Valid { get; } = new(Array.Empty<FactoryMapIssue>());
}

public sealed class FactoryMapValidationException : Exception
{
    public FactoryMapValidationException(IReadOnlyList<FactoryMapIssue> issues)
        : this(issues, BuildMessage(issues))
    {
    }

    public FactoryMapValidationException(IReadOnlyList<FactoryMapIssue> issues, string message)
        : base(message)
    {
        Issues = issues;
    }

    public IReadOnlyList<FactoryMapIssue> Issues { get; }

    private static string BuildMessage(IReadOnlyList<FactoryMapIssue> issues)
    {
        var errors = issues.Where(issue => issue.Severity == FactoryMapIssueSeverity.Error).ToArray();
        if (errors.Length == 0)
        {
            return "Factory map validation failed.";
        }

        return "Factory map validation failed: " +
            string.Join("; ", errors.Select(issue => $"{issue.Code} at {issue.Path}: {issue.Message}"));
    }
}

public sealed class FactoryMapRevisionConflictException : Exception
{
    public FactoryMapRevisionConflictException(int expectedRevision, int actualRevision)
        : base($"Factory map revision conflict: expected revision {expectedRevision}, actual revision {actualRevision}.")
    {
        ExpectedRevision = expectedRevision;
        ActualRevision = actualRevision;
    }

    public int ExpectedRevision { get; }

    public int ActualRevision { get; }
}
