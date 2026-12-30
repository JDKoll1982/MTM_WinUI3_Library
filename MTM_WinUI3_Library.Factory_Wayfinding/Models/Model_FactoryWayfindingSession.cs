using Microsoft.UI.Xaml;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Models;

public sealed record FactoryWayfindingSession(
    FactoryMap Map,
    IAssetSearchService Search,
    IRouteService Route,
    long Generation,
    string? SourcePath,
    string? PlanDirectory);

public sealed record FactoryWayfindingMapLoadResult(
    FactoryWayfindingSession? Session,
    IReadOnlyList<FactoryMapIssue> Issues,
    string? SourcePath)
{
    public bool IsSuccess =>
        Session is not null && !Issues.Any(issue => issue.Severity == FactoryMapIssueSeverity.Error);
}

public sealed record FactoryWayfindingResultItem
{
    public FactoryWayfindingResultItem(Asset asset, string floorName, LocationText location, double? distanceMetres)
    {
        Asset = asset ?? throw new ArgumentNullException(nameof(asset));
        FloorName = floorName ?? string.Empty;
        Location = location ?? throw new ArgumentNullException(nameof(location));
        DistanceMetres = distanceMetres;
    }

    public Asset Asset { get; }

    public string Id => Asset.Id;

    public string Code => Asset.Code;

    public string Name => Asset.Name;

    public string Type => Asset.Type;

    public string FloorName { get; }

    public LocationText Location { get; }

    public double? DistanceMetres { get; }

    public string CodeAndType => $"{Code} · {Type}";

    public string LocationDisplay => Location.ToString();

    public string DistanceDisplay =>
        DistanceMetres is double distance
            ? $"{WayfindingGeometry.FormatMetres(distance)} m direct"
            : string.Empty;

    public Visibility DistanceVisibility =>
        DistanceMetres is null ? Visibility.Collapsed : Visibility.Visible;

    public string AccessibleName =>
        $"{Code} · {Type} · {Name} · {LocationDisplay}" +
        (DistanceMetres is null ? string.Empty : $" · {DistanceDisplay}");

    public override string ToString() => AccessibleName;
}

public sealed record FactoryWayfindingStepItem(int Number, string Instruction, string Detail)
{
    public string Display => $"{Number:00} {Instruction} — {Detail}";

    public override string ToString() => Display;
}
