namespace MTM_WinUI3_Library.Factory_Wayfinding.Core;

public interface IFactoryMapStore
{
    Task<FactoryMap> LoadAsync(string site, CancellationToken cancellationToken = default);

    FactoryMapValidationResult Validate(FactoryMap candidate);

    Task<FactoryMap> SaveAsync(FactoryMap candidate, int expectedRevision, CancellationToken cancellationToken = default);
}

public interface IAssetSearchService
{
    IReadOnlyList<AssetSearchResult> Search(
        string query,
        SearchOptions? options = null,
        CancellationToken cancellationToken = default);
}

public interface IRouteService
{
    RouteResult FindRoute(Endpoint? from, Endpoint? to, CancellationToken cancellationToken = default);
}
