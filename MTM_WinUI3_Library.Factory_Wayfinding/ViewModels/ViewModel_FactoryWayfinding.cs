using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure;
using MTM_WinUI3_Library.Factory_Wayfinding.Models;
using MTM_WinUI3_Library.Factory_Wayfinding.Services;

namespace MTM_WinUI3_Library.Factory_Wayfinding.ViewModels;

/// <summary>
/// Per-window state for the read-only wayfinding workflow. Keep this instance tied to one
/// window; map snapshots are immutable, while query, selection, source and route state are
/// transient and never persisted.
/// </summary>
public sealed class ViewModel_FactoryWayfinding : ObservableObject, IDisposable
{
    private readonly IService_FactoryWayfindingMapProvider _provider;
    private readonly FactoryWayfindingOptions _options;
    private readonly List<NavigationState> _history = new();

    private CancellationTokenSource? _searchCts;
    private CancellationTokenSource? _routeCts;
    private long _searchRequest;
    private long _routeRequest;
    private long _viewSessionVersion;
    private bool _disposed;

    private FactoryWayfindingSession? _session;
    private FactoryMap? _map;
    private string? _mapDirectory;
    private string? _activeFloorId;
    private Dictionary<string, string> _floorNames = new(StringComparer.Ordinal);

    private string _query = string.Empty;
    private bool _suppressQuerySearch;
    private ObservableCollection<FactoryWayfindingResultItem> _results = new();
    private ObservableCollection<FactoryWayfindingStepItem> _steps = new();
    private FactoryWayfindingResultItem? _selectedResult;
    private Asset? _selectedAsset;
    private string? _selectedAssetId;
    private PositionSample? _currentPosition;
    private Endpoint? _currentEndpoint;
    private string? _endpointPrompt;

    private string _statusText = "Loading local map…";
    private string _sourceText = "Source: none";
    private string _resultsSummary = string.Empty;
    private string _emptyMessage = string.Empty;
    private string _mapBannerText = string.Empty;
    private bool _isLoading;
    private bool _routeRequested;
    private Route? _activeRoute;
    private string _routeSummary = string.Empty;
    private string _routeMessage = string.Empty;
    private double? _pendingScrollRestore;

    public ViewModel_FactoryWayfinding(
        IService_FactoryWayfindingMapProvider provider,
        FactoryWayfindingOptions options)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        AssetTappedCommand = new RelayCommand<string>(assetId =>
        {
            if (!string.IsNullOrWhiteSpace(assetId))
            {
                OnMapAssetTapped(assetId);
            }
        });
    }

    /// <summary>Raised when the map should center on an asset.</summary>
    public event EventHandler<string>? AssetFocusRequested;

    /// <summary>Raised when the map should fit a newly calculated route.</summary>
    public event EventHandler<Route>? RouteFocusRequested;

    /// <summary>Raised after a restored result list is ready for its scroll offset to be applied.</summary>
    public event EventHandler<double>? ScrollRestoreRequested;

    /// <summary>Raised when routing needs the host's check-in/starting-point UI.</summary>
    public event EventHandler? StartPointRequested;

    public ICommand AssetTappedCommand { get; }

    public FactoryMap? Map => _map;

    public string? MapDirectory => _mapDirectory;

    public string? ActiveFloorId => _activeFloorId;

    public string? SelectedAssetId => _selectedAssetId;

    public Route? ActiveRoute => _activeRoute;

    public PositionSample? CurrentPosition => _currentPosition;

    public Asset? SelectedAsset => _selectedAsset;

    public FactoryWayfindingResultItem? SelectedResult => _selectedResult;

    public ObservableCollection<FactoryWayfindingResultItem> Results
    {
        get => _results;
        private set
        {
            if (!ReferenceEquals(_results, value))
            {
                _results = value;
                OnPropertyChanged();
            }
        }
    }

    public ObservableCollection<FactoryWayfindingStepItem> Steps
    {
        get => _steps;
        private set
        {
            if (!ReferenceEquals(_steps, value))
            {
                _steps = value;
                OnPropertyChanged();
            }
        }
    }

    public string Query
    {
        get => _query;
        set
        {
            var next = value ?? string.Empty;
            if (string.Equals(_query, next, StringComparison.Ordinal))
            {
                return;
            }

            _query = next;
            OnPropertyChanged();
            if (_suppressQuerySearch)
            {
                return;
            }

            _pendingScrollRestore = null;
            StartSearch(_options.SearchDebounce);
        }
    }

    public double ResultsScrollOffset { get; set; }

    public bool IsInitialized { get; private set; }

    public bool HasMap => _map is not null && _session is not null;

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
            {
                OnPropertyChanged(nameof(LoadingVisibility));
            }
        }
    }

    public bool HasResults => _results.Count > 0;

    public bool HasSelection => _selectedAsset is not null;

    public bool IsRouteRequested => _routeRequested;

    public bool HasRoute => _activeRoute is not null;

    public bool HasRoutePrompt => _routeRequested && _activeRoute is null && !string.IsNullOrWhiteSpace(_routeMessage);

    public bool CanGoBack => _history.Count > 0;

    public string ResultsSummary => _resultsSummary;

    public string EmptyMessage => _emptyMessage;

    public string StatusText => _statusText;

    public string SourceText => _sourceText;

    public string MapBannerText => _mapBannerText;

    public string RouteSummary => _routeSummary;

    public string RouteMessage => _routeMessage;

    public string SelectedTitle => _selectedAsset?.Code ?? string.Empty;

    public string SelectedName => _selectedAsset?.Name ?? string.Empty;

    public string SelectedMeta
    {
        get
        {
            if (_selectedAsset is not { } asset)
            {
                return string.Empty;
            }

            var meta = $"{asset.Type} · ERP {asset.ErpId ?? "—"}";
            if (!string.IsNullOrWhiteSpace(asset.AisleId))
            {
                meta += $" · Aisle {asset.AisleId}";
            }

            return meta;
        }
    }

    public string SelectedLocation
    {
        get
        {
            if (_selectedAsset is not { } asset)
            {
                return string.Empty;
            }

            var floorName = _floorNames.TryGetValue(asset.FloorId ?? string.Empty, out var name)
                ? name
                : asset.FloorId ?? string.Empty;
            return string.IsNullOrWhiteSpace(floorName)
                ? asset.Location
                : $"{asset.Location} · {floorName}";
        }
    }

    public string SelectedDistance
    {
        get
        {
            if (_selectedAsset is not { } asset)
            {
                return string.Empty;
            }

            if (_currentPosition is { } origin &&
                string.Equals(origin.FloorId, asset.FloorId, StringComparison.Ordinal) &&
                double.IsFinite(origin.X) &&
                double.IsFinite(origin.Y) &&
                double.IsFinite(asset.X) &&
                double.IsFinite(asset.Y))
            {
                var metres = WayfindingGeometry.DirectDistanceMetres(origin.X, origin.Y, asset.X, asset.Y);
                return $"{WayfindingGeometry.FormatMetres(metres)} m direct (same floor)";
            }

            return "No same-floor starting point selected.";
        }
    }

    public Visibility SelectionVisibility => HasSelection ? Visibility.Visible : Visibility.Collapsed;

    public Visibility RouteVisibility => _routeRequested ? Visibility.Visible : Visibility.Collapsed;

    public Visibility StepsVisibility => _steps.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility EmptyVisibility => HasMap && !HasResults ? Visibility.Visible : Visibility.Collapsed;

    public Visibility LoadingVisibility => _isLoading ? Visibility.Visible : Visibility.Collapsed;

    public Visibility MapBannerVisibility =>
        string.IsNullOrWhiteSpace(_mapBannerText) ? Visibility.Collapsed : Visibility.Visible;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return;
        }

        IsLoading = true;
        try
        {
            var result = await _provider.LoadAsync(cancellationToken);
            if (_disposed)
            {
                return;
            }

            var session = result.Session ?? _provider.Current;
            if (session is not null)
            {
                var usedLastGood = result.Session is null;
                ApplySession(session);
                ApplyMapIssues(result, usedLastGood);
            }
            else
            {
                ApplyNoMap(result);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                ApplyNoMap(new FactoryWayfindingMapLoadResult(
                    null,
                    new FactoryMapIssue[]
                    {
                        new(
                            FactoryMapIssueSeverity.Error,
                            "MAP_LOAD_FAILED",
                            "$",
                            null,
                            ex.Message,
                            "Check the local map path and plan files, then reload."),
                    },
                    null));
            }
        }
        finally
        {
            if (!_disposed)
            {
                IsLoading = false;
                IsInitialized = true;
            }
        }
    }

    public Task ReloadMapAsync(CancellationToken cancellationToken = default) =>
        InitializeAsync(cancellationToken);

    /// <summary>Replaces the read-only working snapshot, for example when a host applies simulated closures.</summary>
    public void UpdateMap(FactoryMap map, string? planDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (_disposed)
        {
            return;
        }

        var session = new FactoryWayfindingSession(
            map,
            new Service_AssetSearch(map),
            new Service_Route(map),
            _viewSessionVersion + 1,
            _session?.SourcePath,
            planDirectory ?? _session?.PlanDirectory);
        ApplySession(session);
        ClearMapIssues();
    }

    public async Task SetPositionAsync(PositionSample? sample)
    {
        if (_disposed)
        {
            return;
        }

        if (_session is null || _map is null)
        {
            _currentPosition = null;
            _currentEndpoint = null;
            _endpointPrompt = null;
            _sourceText = "Source: none";
            _statusText = "No local map is loaded.";
            OnPropertyChanged(nameof(CurrentPosition));
            NotifyPositionText();
            return;
        }

        if (sample is null)
        {
            _currentPosition = null;
            _currentEndpoint = null;
            _endpointPrompt = null;
            _sourceText = "Source: none";
            _statusText = "No location selected — search and map still work. Choose a starting point to route.";
            OnPropertyChanged(nameof(CurrentPosition));
            NotifyPositionText();
            NotifySelectionProperties();
            await FinishPositionChangeAsync();
            return;
        }

        if (ValidateAndResolvePosition(sample, out var endpoint, out var sourceLabel, out var endpointPrompt, out var rejection))
        {
            _currentPosition = sample;
            _currentEndpoint = endpoint;
            _endpointPrompt = endpointPrompt;
            _sourceText = $"Source: {sourceLabel}";
            _statusText = endpoint is null
                ? $"{sourceLabel} · {endpointPrompt}"
                : $"{sourceLabel} · ready for directions.";
        }
        else
        {
            _currentPosition = null;
            _currentEndpoint = null;
            _endpointPrompt = rejection;
            _sourceText = "Source: none";
            _statusText = rejection ?? "Location was rejected. Choose a checkpoint.";
        }

        OnPropertyChanged(nameof(CurrentPosition));
        NotifyPositionText();
        NotifySelectionProperties();
        await FinishPositionChangeAsync();
    }

    public void SetPosition(PositionSample? sample) => _ = SetPositionAsync(sample);

    public void SelectResult(FactoryWayfindingResultItem? item)
    {
        if (item is null)
        {
            return;
        }

        SelectAsset(item.Id, focusMap: true);
    }

    public void OnMapAssetTapped(string assetId) => SelectAsset(assetId, focusMap: false);

    public void ShowSelectedOnMap()
    {
        if (!string.IsNullOrWhiteSpace(_selectedAssetId))
        {
            AssetFocusRequested?.Invoke(this, _selectedAssetId);
        }
    }

    public async Task TakeMeThereAsync()
    {
        if (_selectedAsset is null)
        {
            return;
        }

        if (!_routeRequested)
        {
            PushHistory();
            _routeRequested = true;
            OnPropertyChanged(nameof(IsRouteRequested));
            NotifyRouteProperties();
            await RecalculateRouteAsync(announceStartPrompt: true, focusRoute: true);
            return;
        }

        if (_activeRoute is { } route)
        {
            RouteFocusRequested?.Invoke(this, route);
        }
        else
        {
            await RecalculateRouteAsync(announceStartPrompt: true, focusRoute: true);
        }
    }

    public void Back()
    {
        if (_disposed || _history.Count == 0)
        {
            return;
        }

        var state = _history[^1];
        _history.RemoveAt(_history.Count - 1);
        CancelPendingWork();
        _viewSessionVersion++;
        _searchRequest++;

        _suppressQuerySearch = true;
        SetQuerySilently(state.Query);
        _suppressQuerySearch = false;

        _selectedAssetId = state.SelectedAssetId;
        _selectedAsset = FindAsset(_selectedAssetId);
        if (_selectedAsset is null)
        {
            _selectedAssetId = null;
        }

        _routeRequested = state.RouteRequested;
        _activeRoute = null;
        Steps = new ObservableCollection<FactoryWayfindingStepItem>();
        _routeSummary = string.Empty;
        _routeMessage = _routeRequested
            ? string.Empty
            : _selectedAsset is null ? string.Empty : "Choose Take me there to calculate a route.";
        _pendingScrollRestore = state.ScrollOffset;

        UpdateActiveFloorForSelection();
        OnPropertyChanged(nameof(SelectedAssetId));
        NotifySelectionProperties();
        NotifyRouteProperties();
        OnPropertyChanged(nameof(CanGoBack));

        StartSearch(TimeSpan.Zero);
        if (_routeRequested && _selectedAsset is not null)
        {
            _ = RecalculateRouteAsync();
        }
    }

    public void Clear()
    {
        if (_disposed)
        {
            return;
        }

        CancelPendingWork();
        _viewSessionVersion++;
        _searchRequest++;
        _history.Clear();

        _suppressQuerySearch = true;
        SetQuerySilently(string.Empty);
        _suppressQuerySearch = false;

        _selectedAssetId = null;
        _selectedAsset = null;
        _selectedResult = null;
        _routeRequested = false;
        _activeRoute = null;
        Steps = new ObservableCollection<FactoryWayfindingStepItem>();
        _routeSummary = string.Empty;
        _routeMessage = string.Empty;
        _pendingScrollRestore = 0d;
        ResultsScrollOffset = 0d;

        OnPropertyChanged(nameof(SelectedAssetId));
        NotifySelectionProperties();
        NotifyRouteProperties();
        OnPropertyChanged(nameof(CanGoBack));

        StartSearch(TimeSpan.Zero);
    }

    public void Unwind()
    {
        if (CanGoBack)
        {
            Back();
            return;
        }

        if (!string.IsNullOrEmpty(_query))
        {
            CancelPendingWork();
            _viewSessionVersion++;
            _searchRequest++;
            _suppressQuerySearch = true;
            SetQuerySilently(string.Empty);
            _suppressQuerySearch = false;
            _pendingScrollRestore = 0d;
            StartSearch(TimeSpan.Zero);
            return;
        }

        if (_routeRequested || _selectedAsset is not null)
        {
            Clear();
        }
    }

    public void CancelPendingWork()
    {
        CancelSearchWork();
        CancelRouteWork();
    }

    public void ReportViewIssue(string message)
    {
        if (_disposed || string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        _mapBannerText = $"Floor plan problem: {message}";
        NotifyMapBanner();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CancelPendingWork();
    }

    private void ApplySession(FactoryWayfindingSession session)
    {
        CancelPendingWork();
        _viewSessionVersion++;
        _searchRequest++;
        _routeRequest++;

        _session = session;
        _map = session.Map;
        _floorNames = BuildFloorNames(session.Map);
        _mapDirectory = ResolvePlanDirectory(session);
        _pendingScrollRestore = null;

        var floors = session.Map.Floors ?? Array.Empty<Floor>();
        if (!string.IsNullOrWhiteSpace(_activeFloorId) &&
            floors.Any(floor => string.Equals(floor?.Id, _activeFloorId, StringComparison.Ordinal)))
        {
            // Keep the currently viewed floor across a refresh when it still exists.
        }
        else
        {
            _activeFloorId = floors.FirstOrDefault(floor => floor is not null)?.Id;
        }

        _selectedAsset = FindAsset(_selectedAssetId);
        if (_selectedAsset is null)
        {
            _selectedAssetId = null;
            _routeRequested = false;
            _routeSummary = string.Empty;
            _routeMessage = string.Empty;
        }
        else if (!string.IsNullOrWhiteSpace(_selectedAsset.FloorId))
        {
            _activeFloorId = _selectedAsset.FloorId;
        }

        if (_currentPosition is { } position &&
            !floors.Any(floor => floor is not null &&
                string.Equals(floor.Id, position.FloorId, StringComparison.Ordinal)))
        {
            _currentPosition = null;
            _currentEndpoint = null;
            _endpointPrompt = "The selected floor is not part of the loaded map. Choose a starting point.";
            _sourceText = "Source: none";
            _statusText = "The selected floor is not part of the loaded map. Choose a starting point.";
        }
        else if (_currentPosition is { } activePosition)
        {
            if (ValidateAndResolvePosition(
                activePosition,
                out var refreshedEndpoint,
                out var refreshedSource,
                out var refreshedPrompt,
                out var refreshedRejection))
            {
                _currentEndpoint = refreshedEndpoint;
                _endpointPrompt = refreshedPrompt;
                _sourceText = $"Source: {refreshedSource}";
                _statusText = refreshedEndpoint is null
                    ? $"{refreshedSource} · {refreshedPrompt}"
                    : $"{refreshedSource} · ready for directions.";
            }
            else
            {
                _currentPosition = null;
                _currentEndpoint = null;
                _endpointPrompt = refreshedRejection;
                _sourceText = "Source: none";
                _statusText = refreshedRejection ?? "Location was rejected. Choose a checkpoint.";
            }
        }
        else
        {
            _currentEndpoint = null;
            _sourceText = "Source: none";
            _statusText = "No location selected — search and map still work. Choose a starting point to route.";
        }

        _activeRoute = null;
        Steps = new ObservableCollection<FactoryWayfindingStepItem>();
        _routeSummary = string.Empty;
        if (!_routeRequested)
        {
            _routeMessage = _selectedAsset is null ? string.Empty : "Choose Take me there to calculate a route.";
        }

        _selectedResult = null;
        OnPropertyChanged(nameof(Map));
        OnPropertyChanged(nameof(MapDirectory));
        OnPropertyChanged(nameof(ActiveFloorId));
        OnPropertyChanged(nameof(HasMap));
        OnPropertyChanged(nameof(CurrentPosition));
        OnPropertyChanged(nameof(SelectedAssetId));
        OnPropertyChanged(nameof(SelectedResult));
        NotifySelectionProperties();
        NotifyRouteProperties();
        NotifyPositionText();
        StartSearch(TimeSpan.Zero);

        if (_routeRequested && _selectedAsset is not null)
        {
            _ = RecalculateRouteAsync();
        }
    }

    private void ApplyNoMap(FactoryWayfindingMapLoadResult result)
    {
        CancelPendingWork();
        _viewSessionVersion++;
        _searchRequest++;
        _routeRequest++;

        _session = null;
        _map = null;
        _mapDirectory = null;
        _activeFloorId = null;
        _floorNames = new Dictionary<string, string>(StringComparer.Ordinal);
        _selectedAsset = null;
        _selectedAssetId = null;
        _selectedResult = null;
        _routeRequested = false;
        _activeRoute = null;
        _currentPosition = null;
        _currentEndpoint = null;
        _endpointPrompt = null;
        Steps = new ObservableCollection<FactoryWayfindingStepItem>();
        _routeSummary = string.Empty;
        _routeMessage = string.Empty;
        _resultsSummary = "No map loaded.";
        _emptyMessage = string.Empty;
        _sourceText = "Source: none";
        _statusText = "No local map is loaded.";
        _mapBannerText = BuildMapIssueText(result, usedLastGood: false);
        Results = new ObservableCollection<FactoryWayfindingResultItem>();

        OnPropertyChanged(nameof(Map));
        OnPropertyChanged(nameof(MapDirectory));
        OnPropertyChanged(nameof(ActiveFloorId));
        OnPropertyChanged(nameof(HasMap));
        OnPropertyChanged(nameof(CurrentPosition));
        OnPropertyChanged(nameof(SelectedAssetId));
        OnPropertyChanged(nameof(SelectedResult));
        OnPropertyChanged(nameof(ResultsSummary));
        OnPropertyChanged(nameof(EmptyMessage));
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(EmptyVisibility));
        NotifySelectionProperties();
        NotifyRouteProperties();
        NotifyPositionText();
        NotifyMapBanner();
    }

    private void ApplyMapIssues(FactoryWayfindingMapLoadResult result, bool usedLastGood)
    {
        _mapBannerText = BuildMapIssueText(result, usedLastGood);
        NotifyMapBanner();
    }

    private void ClearMapIssues()
    {
        _mapBannerText = string.Empty;
        NotifyMapBanner();
    }

    private static string BuildMapIssueText(FactoryWayfindingMapLoadResult result, bool usedLastGood)
    {
        var issues = result.Issues?
            .Where(issue => issue is not null)
            .ToArray() ?? Array.Empty<FactoryMapIssue>();
        if (issues.Length == 0)
        {
            return string.Empty;
        }

        var source = string.IsNullOrWhiteSpace(result.SourcePath)
            ? "the configured local map source"
            : result.SourcePath;
        var details = string.Join(
            " ",
            issues.Select(issue =>
            {
                var record = string.IsNullOrWhiteSpace(issue.RecordId) ? string.Empty : $" ({issue.RecordId})";
                return $"{issue.Severity} {issue.Code} at {issue.Path}{record}: {issue.Message} {issue.Action}";
            }).Where(text => !string.IsNullOrWhiteSpace(text)));
        return usedLastGood
            ? $"Showing the last good map. Problem loading {source}: {details}"
            : $"Map problem loading {source}: {details}";
    }

    private string? ResolvePlanDirectory(FactoryWayfindingSession session)
    {
        if (!string.IsNullOrWhiteSpace(session.PlanDirectory))
        {
            return session.PlanDirectory;
        }

        if (!string.IsNullOrWhiteSpace(_options.PlanDirectory))
        {
            return Path.GetFullPath(_options.PlanDirectory);
        }

        if (!string.IsNullOrWhiteSpace(session.SourcePath))
        {
            return Path.GetDirectoryName(Path.GetFullPath(session.SourcePath));
        }

        if (!string.IsNullOrWhiteSpace(session.Map.Site))
        {
            return Path.Combine(AppContext.BaseDirectory, "maps", session.Map.Site);
        }

        return null;
    }

    private static Dictionary<string, string> BuildFloorNames(FactoryMap map)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var floor in map.Floors ?? Array.Empty<Floor>())
        {
            if (floor is not null &&
                !string.IsNullOrWhiteSpace(floor.Id) &&
                !names.ContainsKey(floor.Id))
            {
                names.Add(floor.Id, floor.Name ?? floor.Id);
            }
        }

        return names;
    }

    private Asset? FindAsset(string? assetId)
    {
        if (string.IsNullOrWhiteSpace(assetId) || _map?.Assets is null)
        {
            return null;
        }

        return _map.Assets.FirstOrDefault(asset =>
            asset is not null && string.Equals(asset.Id, assetId, StringComparison.Ordinal));
    }

    private void SelectAsset(string assetId, bool focusMap)
    {
        if (_disposed || _session is null)
        {
            return;
        }

        var asset = FindAsset(assetId);
        if (asset is null)
        {
            return;
        }

        if (string.Equals(_selectedAssetId, assetId, StringComparison.Ordinal))
        {
            if (focusMap)
            {
                AssetFocusRequested?.Invoke(this, assetId);
            }

            return;
        }

        PushHistory();
        CancelRouteWork();
        _selectedAssetId = assetId;
        _selectedAsset = asset;
        _selectedResult = _results.FirstOrDefault(item => string.Equals(item.Id, assetId, StringComparison.Ordinal));
        _routeRequested = false;
        _activeRoute = null;
        Steps = new ObservableCollection<FactoryWayfindingStepItem>();
        _routeSummary = string.Empty;
        _routeMessage = "Choose Take me there to calculate a route.";

        OnPropertyChanged(nameof(SelectedAssetId));
        if (!string.IsNullOrWhiteSpace(asset.FloorId) &&
            !string.Equals(_activeFloorId, asset.FloorId, StringComparison.Ordinal))
        {
            _activeFloorId = asset.FloorId;
            OnPropertyChanged(nameof(ActiveFloorId));
        }

        NotifySelectionProperties();
        NotifyRouteProperties();
        if (focusMap)
        {
            AssetFocusRequested?.Invoke(this, assetId);
        }
    }

    private void PushHistory()
    {
        _history.Add(new NavigationState(_query, _selectedAssetId, _routeRequested, ResultsScrollOffset));
        if (_history.Count > 50)
        {
            _history.RemoveAt(0);
        }

        OnPropertyChanged(nameof(CanGoBack));
    }

    private void SetQuerySilently(string query)
    {
        if (string.Equals(_query, query, StringComparison.Ordinal))
        {
            return;
        }

        _query = query;
        OnPropertyChanged(nameof(Query));
    }

    private void UpdateActiveFloorForSelection()
    {
        if (_selectedAsset is not null && !string.IsNullOrWhiteSpace(_selectedAsset.FloorId))
        {
            if (!string.Equals(_activeFloorId, _selectedAsset.FloorId, StringComparison.Ordinal))
            {
                _activeFloorId = _selectedAsset.FloorId;
                OnPropertyChanged(nameof(ActiveFloorId));
            }
        }
        else if (_map?.Floors is { Length: > 0 } floors &&
            !floors.Any(floor => floor is not null && string.Equals(floor.Id, _activeFloorId, StringComparison.Ordinal)))
        {
            _activeFloorId = floors.FirstOrDefault(floor => floor is not null)?.Id;
            OnPropertyChanged(nameof(ActiveFloorId));
        }
    }

    private void StartSearch(TimeSpan delay)
    {
        if (_disposed)
        {
            return;
        }

        CancelSearchWork();
        var session = _session;
        if (session is null)
        {
            Results = new ObservableCollection<FactoryWayfindingResultItem>();
            _selectedResult = null;
            _resultsSummary = "No map loaded.";
            _emptyMessage = string.Empty;
            OnPropertyChanged(nameof(SelectedResult));
            NotifyResultsState();
            return;
        }

        _searchCts = new CancellationTokenSource();
        var token = _searchCts.Token;
        var request = Interlocked.Increment(ref _searchRequest);
        var version = _viewSessionVersion;
        var query = _query;
        var position = _currentPosition;
        _ = SearchAsync(session, version, request, query, position, delay, token);
    }

    private async Task SearchAsync(
        FactoryWayfindingSession session,
        long version,
        long request,
        string query,
        PositionSample? position,
        TimeSpan delay,
        CancellationToken token)
    {
        try
        {
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, token);
            }

            if (token.IsCancellationRequested || !IsSearchCurrent(request, version))
            {
                return;
            }

            var items = await Task.Run(() => BuildResults(session, query, position, token), token);
            if (token.IsCancellationRequested || !IsSearchCurrent(request, version))
            {
                return;
            }

            ApplyResults(items);
            if (_pendingScrollRestore is double offset)
            {
                _pendingScrollRestore = null;
                ScrollRestoreRequested?.Invoke(this, offset);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception)
        {
            if (IsSearchCurrent(request, version))
            {
                _resultsSummary = "Search could not be completed. Try a shorter query or reload the map.";
                NotifyResultsState();
            }
        }
    }

    private bool IsSearchCurrent(long request, long version) =>
        !_disposed && request == _searchRequest && version == _viewSessionVersion;

    private IReadOnlyList<FactoryWayfindingResultItem> BuildResults(
        FactoryWayfindingSession session,
        string query,
        PositionSample? position,
        CancellationToken token)
    {
        var items = new List<FactoryWayfindingResultItem>();
        if (string.IsNullOrWhiteSpace(query))
        {
            var floorNames = BuildFloorNames(session.Map);
            foreach (var asset in session.Map.Assets ?? Array.Empty<Asset>())
            {
                token.ThrowIfCancellationRequested();
                if (asset is null)
                {
                    continue;
                }

                var floorName = floorNames.TryGetValue(asset.FloorId ?? string.Empty, out var name)
                    ? name
                    : string.Empty;
                var location = new LocationText(asset.Code, asset.Location, floorName);
                items.Add(new FactoryWayfindingResultItem(
                    asset,
                    floorName,
                    location,
                    ComputeDirectDistance(position, asset)));
            }

            return items;
        }

        var results = session.Search.Search(
            query.Trim(),
            new SearchOptions(Limit: _options.SearchLimit, Origin: position),
            token);
        foreach (var result in results)
        {
            items.Add(new FactoryWayfindingResultItem(
                result.Asset,
                result.FloorName,
                result.LocationText,
                result.DistanceMetres));
        }

        return items;
    }

    private static double? ComputeDirectDistance(PositionSample? position, Asset asset)
    {
        if (position is null ||
            !string.Equals(position.FloorId, asset.FloorId, StringComparison.Ordinal) ||
            !double.IsFinite(position.X) ||
            !double.IsFinite(position.Y) ||
            !double.IsFinite(asset.X) ||
            !double.IsFinite(asset.Y))
        {
            return null;
        }

        return WayfindingGeometry.DirectDistanceMetres(position.X, position.Y, asset.X, asset.Y);
    }

    private void ApplyResults(IReadOnlyList<FactoryWayfindingResultItem> items)
    {
        Results = new ObservableCollection<FactoryWayfindingResultItem>(items);
        _selectedResult = _selectedAssetId is null
            ? null
            : _results.FirstOrDefault(item => string.Equals(item.Id, _selectedAssetId, StringComparison.Ordinal));
        OnPropertyChanged(nameof(SelectedResult));

        var trimmed = _query.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            _resultsSummary = $"{_results.Count} asset{(_results.Count == 1 ? string.Empty : "s")} — type to search or browse.";
            _emptyMessage = _results.Count == 0 ? "No assets were found in the local map." : string.Empty;
        }
        else if (_results.Count == 0)
        {
            _resultsSummary = $"No results for \"{trimmed}\".";
            _emptyMessage = $"No assets match \"{trimmed}\". Choose Clear to show all assets.";
        }
        else
        {
            var limitNote = _results.Count >= _options.SearchLimit
                ? $" (showing first {_options.SearchLimit})"
                : string.Empty;
            _resultsSummary = $"{_results.Count} result{(_results.Count == 1 ? string.Empty : "s")} for \"{trimmed}\"{limitNote}.";
            _emptyMessage = string.Empty;
        }

        NotifyResultsState();
    }

    private void NotifyResultsState()
    {
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(ResultsSummary));
        OnPropertyChanged(nameof(EmptyMessage));
        OnPropertyChanged(nameof(EmptyVisibility));
        OnPropertyChanged(nameof(SelectionVisibility));
    }

    private void NotifySelectionProperties()
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectionVisibility));
        OnPropertyChanged(nameof(SelectedTitle));
        OnPropertyChanged(nameof(SelectedName));
        OnPropertyChanged(nameof(SelectedMeta));
        OnPropertyChanged(nameof(SelectedLocation));
        OnPropertyChanged(nameof(SelectedDistance));
        OnPropertyChanged(nameof(SelectedAsset));
        OnPropertyChanged(nameof(SelectedResult));
    }

    private void NotifyRouteProperties()
    {
        OnPropertyChanged(nameof(IsRouteRequested));
        OnPropertyChanged(nameof(RouteVisibility));
        OnPropertyChanged(nameof(ActiveRoute));
        OnPropertyChanged(nameof(HasRoute));
        OnPropertyChanged(nameof(HasRoutePrompt));
        OnPropertyChanged(nameof(RouteSummary));
        OnPropertyChanged(nameof(RouteMessage));
        OnPropertyChanged(nameof(Steps));
        OnPropertyChanged(nameof(StepsVisibility));
    }

    private void NotifyPositionText()
    {
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(SourceText));
    }

    private void NotifyMapBanner()
    {
        OnPropertyChanged(nameof(MapBannerText));
        OnPropertyChanged(nameof(MapBannerVisibility));
    }

    private bool ValidateAndResolvePosition(
        PositionSample sample,
        out Endpoint? endpoint,
        out string sourceLabel,
        out string? endpointPrompt,
        out string? rejection)
    {
        endpoint = null;
        sourceLabel = string.Empty;
        endpointPrompt = null;
        rejection = null;

        if (_map is null ||
            string.IsNullOrWhiteSpace(sample.FloorId) ||
            !double.IsFinite(sample.X) ||
            !double.IsFinite(sample.Y) ||
            !(_map.Floors?.Any(floor => floor is not null &&
                string.Equals(floor.Id, sample.FloorId, StringComparison.Ordinal)) ?? false))
        {
            rejection = "Location rejected: it is not on a floor in the loaded map. Choose a checkpoint.";
            return false;
        }

        var floor = _map.Floors!.First(item =>
            item is not null && string.Equals(item.Id, sample.FloorId, StringComparison.Ordinal));

        switch (sample.Source)
        {
            case Source.Manual:
            {
                if (string.IsNullOrWhiteSpace(sample.CheckpointId))
                {
                    rejection = "Manual location rejected: checkpoint identifier is missing. Choose a checkpoint.";
                    return false;
                }

                var checkpoint = _map.Assets?.FirstOrDefault(asset =>
                    asset is not null &&
                    string.Equals(asset.Id, sample.CheckpointId, StringComparison.Ordinal) &&
                    string.Equals(asset.Type, AssetTypes.Checkpoint, StringComparison.Ordinal) &&
                    string.Equals(asset.FloorId, sample.FloorId, StringComparison.Ordinal));
                if (checkpoint is null)
                {
                    rejection =
                        $"Manual location rejected: checkpoint '{sample.CheckpointId}' was not found on this floor. Choose a checkpoint.";
                    return false;
                }

                sourceLabel = $"Manual · {checkpoint.Code} {checkpoint.Name}";
                if (string.IsNullOrWhiteSpace(checkpoint.Node))
                {
                    endpointPrompt = "This checkpoint has no walkable approach point; choose another checkpoint.";
                }
                else
                {
                    endpoint = new Endpoint(floor.Id, checkpoint.Node);
                }

                return true;
            }

            case Source.Satellite:
            {
                var accuracy = sample.Accuracy ?? double.NaN;
                if (!PositionPolicy.AcceptFix(true, accuracy, _options.MaximumGpsAccuracyMetres))
                {
                    rejection = double.IsFinite(accuracy) && accuracy >= 0d
                        ? $"Satellite GPS fix rejected: accuracy {WayfindingGeometry.FormatMetres(accuracy)} m exceeds the configured {WayfindingGeometry.FormatMetres(_options.MaximumGpsAccuracyMetres)} m maximum. Choose a checkpoint."
                        : "Satellite GPS fix rejected: accuracy is unavailable. Choose a checkpoint.";
                    return false;
                }

                sourceLabel = $"Satellite GPS ±{WayfindingGeometry.FormatMetres(accuracy)} m";
                var nearest = FindNodesWithin(floor, sample.X, sample.Y, Math.Max(accuracy, 1d));
                if (nearest.Count == 1)
                {
                    endpoint = new Endpoint(floor.Id, nearest[0].Node.Id);
                }
                else if (nearest.Count > 1)
                {
                    endpointPrompt =
                        "GPS uncertainty covers more than one walkable aisle; choose a checkpoint.";
                }
                else
                {
                    endpointPrompt =
                        $"GPS fix is not within {WayfindingGeometry.FormatMetres(Math.Max(accuracy, 1d))} m of a walkable aisle; choose a checkpoint.";
                }

                return true;
            }

            case Source.Beacon:
            {
                if (string.IsNullOrWhiteSpace(sample.BeaconId))
                {
                    rejection = "Beacon reading rejected: beacon identifier is missing. Choose a checkpoint.";
                    return false;
                }

                var beaconAsset = _map.Assets?.FirstOrDefault(asset =>
                    asset is not null &&
                    string.Equals(asset.Id, sample.BeaconId, StringComparison.Ordinal));
                var zoneLabel = beaconAsset?.Location ?? sample.Zone ?? "approximate zone";
                sourceLabel = $"Beacon · {beaconAsset?.Code ?? sample.BeaconId} approx. {zoneLabel}";
                var nearest = FindNodesWithin(floor, sample.X, sample.Y, 12d);
                if (nearest.Count == 1)
                {
                    endpoint = new Endpoint(floor.Id, nearest[0].Node.Id);
                }
                else if (nearest.Count > 1)
                {
                    endpointPrompt =
                        "Beacon zone covers more than one walkable aisle; choose a checkpoint.";
                }
                else
                {
                    endpointPrompt =
                        "Beacon zone is not close to a walkable aisle; choose a checkpoint.";
                }

                return true;
            }

            default:
                rejection = "Location rejected: the positioning source is not supported.";
                return false;
        }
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
            if (node is null ||
                string.IsNullOrWhiteSpace(node.Id) ||
                !double.IsFinite(node.X) ||
                !double.IsFinite(node.Y))
            {
                continue;
            }

            var distance = Math.Sqrt(
                ((node.X - x) * (node.X - x)) + ((node.Y - y) * (node.Y - y)));
            if (distance <= tolerance + 1e-6)
            {
                matches.Add((node, distance));
            }
        }

        matches.Sort((left, right) => left.Distance.CompareTo(right.Distance));
        return matches;
    }

    private async Task FinishPositionChangeAsync()
    {
        StartSearch(TimeSpan.Zero);
        if (_routeRequested)
        {
            await RecalculateRouteAsync();
        }
    }

    private async Task RecalculateRouteAsync(bool announceStartPrompt = false, bool focusRoute = false)
    {
        if (_disposed)
        {
            return;
        }

        CancelRouteWork();
        var request = Interlocked.Increment(ref _routeRequest);
        var version = _viewSessionVersion;
        var session = _session;
        var asset = _selectedAsset;
        if (session is null || asset is null || !_routeRequested)
        {
            _activeRoute = null;
            Steps = new ObservableCollection<FactoryWayfindingStepItem>();
            _routeSummary = string.Empty;
            if (asset is null || !_routeRequested)
            {
                _routeMessage = asset is null ? string.Empty : "Choose Take me there to calculate a route.";
            }

            NotifyRouteProperties();
            return;
        }

        _routeCts = new CancellationTokenSource();
        var token = _routeCts.Token;
        var endpoint = _currentEndpoint;
        var endpointPrompt = _endpointPrompt;

        RouteResult result;
        try
        {
            result = await Task.Run(() =>
            {
                token.ThrowIfCancellationRequested();
                var routeResult = session.Route is Service_Route concrete
                    ? concrete.FindRouteToAsset(endpoint, asset.Id, token)
                    : session.Route.FindRoute(endpoint, new Endpoint(asset.FloorId, asset.Node), token);
                token.ThrowIfCancellationRequested();
                return routeResult;
            }, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            if (!IsRouteCurrent(request, version, asset.Id))
            {
                return;
            }

            result = RouteResult.Failure(RouteStatus.InvalidTarget, $"The route could not be calculated: {ex.Message}");
        }

        if (token.IsCancellationRequested || !IsRouteCurrent(request, version, asset.Id))
        {
            return;
        }

        if (result.IsSuccess && result.Route is { } route)
        {
            _activeRoute = route;
            Steps = new ObservableCollection<FactoryWayfindingStepItem>(
                route.Steps.Select(step => new FactoryWayfindingStepItem(step.Number, step.Instruction, step.Detail)));
            _routeSummary = route.Metres <= 0d
                ? $"{asset.Code} · already at the approach point · {WayfindingGeometry.FormatMetres(0d)} m"
                : $"{asset.Code} · {WayfindingGeometry.FormatMetres(route.Metres)} m along walkable aisles · " +
                  $"direct {WayfindingGeometry.FormatMetres(route.DirectDistanceMetres)} m";
            _routeMessage = string.IsNullOrWhiteSpace(route.ArrivalText) ? result.Message : route.ArrivalText;
            NotifyRouteProperties();
            if (focusRoute)
            {
                RouteFocusRequested?.Invoke(this, route);
            }

            return;
        }

        _activeRoute = null;
        Steps = new ObservableCollection<FactoryWayfindingStepItem>();
        _routeSummary = result.Status switch
        {
            RouteStatus.NeedsStart => $"{asset.Code} · starting point required",
            RouteStatus.Unreachable => $"{asset.Code} · no open route",
            RouteStatus.WrongFloor => $"{asset.Code} · destination preview",
            _ => $"{asset.Code} · destination unavailable",
        };
        _routeMessage = result.Status switch
        {
            RouteStatus.NeedsStart =>
                string.IsNullOrWhiteSpace(endpointPrompt)
                    ? $"{result.Message} Choose a starting point to calculate the route."
                    : endpointPrompt,
            RouteStatus.Unreachable =>
                $"{result.Message} Choose another starting point or reopen a closed aisle.",
            RouteStatus.WrongFloor =>
                $"{result.Message} Showing the destination only; choose a starting point on this floor.",
            _ => result.Message,
        };
        NotifyRouteProperties();

        if (announceStartPrompt && result.Status == RouteStatus.NeedsStart)
        {
            StartPointRequested?.Invoke(this, EventArgs.Empty);
        }

        if (focusRoute && result.Status == RouteStatus.WrongFloor)
        {
            AssetFocusRequested?.Invoke(this, asset.Id);
        }
    }

    private bool IsRouteCurrent(long request, long version, string assetId) =>
        !_disposed &&
        request == _routeRequest &&
        version == _viewSessionVersion &&
        _routeRequested &&
        string.Equals(_selectedAssetId, assetId, StringComparison.Ordinal);

    private void CancelSearchWork()
    {
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        _searchCts = null;
        _searchRequest++;
    }

    private void CancelRouteWork()
    {
        _routeCts?.Cancel();
        _routeCts?.Dispose();
        _routeCts = null;
        _routeRequest++;
    }

    private readonly record struct NavigationState(
        string Query,
        string? SelectedAssetId,
        bool RouteRequested,
        double ScrollOffset);
}
