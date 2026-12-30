using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure;
using MTM_WinUI3_Library.Factory_Wayfinding.Models;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Services;

public interface IService_FactoryWayfindingMapProvider
{
    FactoryWayfindingSession? Current { get; }

    Task<FactoryWayfindingMapLoadResult> LoadAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Loads and validates one local map snapshot on a worker and publishes an immutable session.
/// A failed reload keeps the previous session as the last known good snapshot.
/// </summary>
public sealed class Service_FactoryWayfindingMapProvider : IService_FactoryWayfindingMapProvider, IDisposable
{
    private readonly FactoryWayfindingOptions _options;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private long _generation;
    private FactoryWayfindingSession? _current;

    public Service_FactoryWayfindingMapProvider(FactoryWayfindingOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public FactoryWayfindingSession? Current => Volatile.Read(ref _current);

    public async Task<FactoryWayfindingMapLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_options.ValidatedMap is not null)
            {
                var planDirectory = ResolvePlanDirectory(_options.ValidatedMap, null);
                if (planDirectory is not null)
                {
                    var validation = FactoryMapValidator.Validate(_options.ValidatedMap, planDirectory);
                    if (!validation.IsValid)
                    {
                        return new FactoryWayfindingMapLoadResult(null, validation.Issues, planDirectory);
                    }
                }

                return Publish(_options.ValidatedMap, null, planDirectory);
            }

            if (!string.IsNullOrWhiteSpace(_options.MapFilePath))
            {
                var fullPath = Path.GetFullPath(_options.MapFilePath);
                var directory = Path.GetDirectoryName(fullPath) ?? string.Empty;
                var store = new Service_FactoryMapStore(directory);
                try
                {
                    var map = await Task.Run(
                        () => store.LoadFileAsync(fullPath, cancellationToken).GetAwaiter().GetResult(),
                        cancellationToken).ConfigureAwait(false);
                    return Publish(map, fullPath, string.IsNullOrWhiteSpace(directory) ? null : directory);
                }
                catch (FactoryMapValidationException ex)
                {
                    return new FactoryWayfindingMapLoadResult(null, ex.Issues, fullPath);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
                {
                    return FailedLoad(ex.Message, fullPath);
                }
            }

            if (!string.IsNullOrWhiteSpace(_options.SiteRoot) && !string.IsNullOrWhiteSpace(_options.Site))
            {
                var siteRoot = Path.GetFullPath(_options.SiteRoot);
                var store = new Service_FactoryMapStore(siteRoot);
                var mapPath = Path.Combine(siteRoot, _options.Site, "map.json");
                try
                {
                    var map = await Task.Run(
                        () => store.LoadAsync(_options.Site, cancellationToken).GetAwaiter().GetResult(),
                        cancellationToken).ConfigureAwait(false);
                    return Publish(map, mapPath, Path.Combine(siteRoot, _options.Site));
                }
                catch (FactoryMapValidationException ex)
                {
                    return new FactoryWayfindingMapLoadResult(null, ex.Issues, mapPath);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
                {
                    return FailedLoad(ex.Message, mapPath);
                }
            }

            return FailedLoad(
                "No local map source is configured. Set ValidatedMap, MapFilePath, or SiteRoot with Site.",
                null);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    private FactoryWayfindingMapLoadResult Publish(FactoryMap map, string? sourcePath, string? planDirectory)
    {
        var session = new FactoryWayfindingSession(
            map,
            new Service_AssetSearch(map),
            new Service_Route(map),
            Interlocked.Increment(ref _generation),
            sourcePath,
            planDirectory);
        Volatile.Write(ref _current, session);
        return new FactoryWayfindingMapLoadResult(session, Array.Empty<FactoryMapIssue>(), sourcePath);
    }

    private static FactoryWayfindingMapLoadResult FailedLoad(string message, string? sourcePath) =>
        new(
            null,
            new FactoryMapIssue[]
            {
                new(
                    FactoryMapIssueSeverity.Error,
                    "MAP_LOAD_FAILED",
                    "$",
                    null,
                    message,
                    "Check the local map folder contains map.json and its local plan file."),
            },
            sourcePath);

    private string? ResolvePlanDirectory(FactoryMap map, string? mapFilePath)
    {
        if (!string.IsNullOrWhiteSpace(_options.PlanDirectory))
        {
            return Path.GetFullPath(_options.PlanDirectory);
        }

        if (!string.IsNullOrWhiteSpace(mapFilePath))
        {
            return Path.GetDirectoryName(Path.GetFullPath(mapFilePath));
        }

        if (!string.IsNullOrWhiteSpace(_options.SiteRoot) && !string.IsNullOrWhiteSpace(_options.Site))
        {
            return Path.Combine(Path.GetFullPath(_options.SiteRoot), _options.Site);
        }

        if (!string.IsNullOrWhiteSpace(map.Site))
        {
            return Path.Combine(AppContext.BaseDirectory, "maps", map.Site);
        }

        return null;
    }
}
