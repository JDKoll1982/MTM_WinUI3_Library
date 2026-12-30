namespace MTM_WinUI3_Library.Factory_Wayfinding.Core;

public sealed class Service_AssetSearch : IAssetSearchService
{
    private const int NoMatch = 3;
    private const StringComparison FieldComparison = StringComparison.OrdinalIgnoreCase;

    private readonly FactoryMap map;
    private readonly Entry[] entries;

    public Service_AssetSearch(FactoryMap map)
    {
        this.map = map ?? throw new ArgumentNullException(nameof(map));
        var floorNames = new Dictionary<string, string>(StringComparer.Ordinal);
        if (map.Floors is not null)
        {
            foreach (var floor in map.Floors)
            {
                if (floor is not null &&
                    !string.IsNullOrWhiteSpace(floor.Id) &&
                    !floorNames.ContainsKey(floor.Id))
                {
                    floorNames.Add(floor.Id, floor.Name ?? string.Empty);
                }
            }
        }

        var assets = map.Assets ?? Array.Empty<Asset>();
        var list = new List<Entry>(assets.Length);
        foreach (var asset in assets)
        {
            if (asset is null)
            {
                continue;
            }

            var floorName = asset.FloorId is not null && floorNames.TryGetValue(asset.FloorId, out var name)
                ? name
                : string.Empty;
            list.Add(new Entry(asset, BuildFields(asset), floorName));
        }

        entries = list.ToArray();
    }

    public FactoryMap Map => map;

    public IReadOnlyList<AssetSearchResult> Search(
        string query,
        SearchOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var term = query?.Trim() ?? string.Empty;
        var limit = options?.Limit ?? 50;
        if (term.Length == 0 || limit <= 0)
        {
            return Array.Empty<AssetSearchResult>();
        }

        var floorFilter = options?.FloorId;
        var matches = new List<Candidate>();
        foreach (var entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (floorFilter is not null &&
                !string.Equals(entry.Asset.FloorId, floorFilter, StringComparison.Ordinal))
            {
                continue;
            }

            var rank = BestRank(entry.Fields, term);
            if (rank < NoMatch)
            {
                matches.Add(new Candidate(entry, rank));
            }
        }

        matches.Sort(CompareCandidates);
        var count = Math.Min(limit, matches.Count);
        var results = new AssetSearchResult[count];
        for (var i = 0; i < count; i++)
        {
            var entry = matches[i].Entry;
            var asset = entry.Asset;
            var location = new LocationText(asset.Code, asset.Location, entry.FloorName);
            double? distance = null;
            if (options?.Origin is { } origin &&
                string.Equals(origin.FloorId, asset.FloorId, StringComparison.Ordinal) &&
                double.IsFinite(origin.X) &&
                double.IsFinite(origin.Y) &&
                double.IsFinite(asset.X) &&
                double.IsFinite(asset.Y))
            {
                distance = WayfindingGeometry.DirectDistanceMetres(origin.X, origin.Y, asset.X, asset.Y);
            }

            results[i] = new AssetSearchResult(asset, entry.FloorName, location, distance);
        }

        return results;
    }

    private static string[] BuildFields(Asset asset)
    {
        var fields = new List<string>(7 + (asset.Keywords?.Length ?? 0));
        AddField(fields, asset.Code);
        AddField(fields, asset.Name);
        AddField(fields, asset.Type);
        AddField(fields, asset.Location);
        AddField(fields, asset.ErpId);
        if (asset.Keywords is not null)
        {
            foreach (var keyword in asset.Keywords)
            {
                AddField(fields, keyword);
            }
        }

        return fields.ToArray();
    }

    private static void AddField(List<string> fields, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            fields.Add(value);
        }
    }

    private static int BestRank(string[] fields, string term)
    {
        var best = NoMatch;
        foreach (var field in fields)
        {
            int rank;
            if (field.Equals(term, FieldComparison))
            {
                rank = 0;
            }
            else if (field.StartsWith(term, FieldComparison))
            {
                rank = 1;
            }
            else if (field.Contains(term, FieldComparison))
            {
                rank = 2;
            }
            else
            {
                continue;
            }

            if (rank < best)
            {
                best = rank;
                if (best == 0)
                {
                    break;
                }
            }
        }

        return best;
    }

    private static int CompareCandidates(Candidate left, Candidate right)
    {
        var result = left.Rank.CompareTo(right.Rank);
        if (result != 0)
        {
            return result;
        }

        result = StringComparer.OrdinalIgnoreCase.Compare(
            left.Entry.Asset.Code ?? string.Empty,
            right.Entry.Asset.Code ?? string.Empty);
        if (result != 0)
        {
            return result;
        }

        return StringComparer.Ordinal.Compare(
            left.Entry.Asset.Id ?? string.Empty,
            right.Entry.Asset.Id ?? string.Empty);
    }

    private sealed record Entry(Asset Asset, string[] Fields, string FloorName);

    private readonly record struct Candidate(Entry Entry, int Rank);
}
