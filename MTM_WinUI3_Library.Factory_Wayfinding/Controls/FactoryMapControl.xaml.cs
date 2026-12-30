using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Mapsui;
using Mapsui.Extensions;
using Mapsui.Layers;
using Mapsui.Nts;
using Mapsui.Rendering;
using Mapsui.Styles;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using MTM_WinUI3_Library.Factory_Wayfinding.Helpers;
using NetTopologySuite.Geometries;
using MapsuiMapControl = Mapsui.UI.WinUI.MapControl;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Controls;

/// <summary>
/// Local-only Mapsui surface for one read-only floor snapshot. Every layer is an in-memory
/// layer; the control never registers a tile, network or geocoding provider.
/// </summary>
public sealed partial class FactoryMapControl : UserControl
{
    public static readonly DependencyProperty MapProperty = DependencyProperty.Register(
        nameof(Map),
        typeof(FactoryMap),
        typeof(FactoryMapControl),
        new PropertyMetadata(null, OnMapSourceChanged));

    public static readonly DependencyProperty MapDirectoryProperty = DependencyProperty.Register(
        nameof(MapDirectory),
        typeof(string),
        typeof(FactoryMapControl),
        new PropertyMetadata(null, OnMapSourceChanged));

    public static readonly DependencyProperty FloorIdProperty = DependencyProperty.Register(
        nameof(FloorId),
        typeof(string),
        typeof(FactoryMapControl),
        new PropertyMetadata(null, OnMapSourceChanged));

    public static readonly DependencyProperty SelectedAssetIdProperty = DependencyProperty.Register(
        nameof(SelectedAssetId),
        typeof(string),
        typeof(FactoryMapControl),
        new PropertyMetadata(null, OnSelectedAssetChanged));

    public static readonly DependencyProperty RouteProperty = DependencyProperty.Register(
        nameof(Route),
        typeof(Route),
        typeof(FactoryMapControl),
        new PropertyMetadata(null, OnRouteChanged));

    public static readonly DependencyProperty CurrentPositionProperty = DependencyProperty.Register(
        nameof(CurrentPosition),
        typeof(PositionSample),
        typeof(FactoryMapControl),
        new PropertyMetadata(null, OnCurrentPositionChanged));

    public static readonly DependencyProperty AssetTappedCommandProperty = DependencyProperty.Register(
        nameof(AssetTappedCommand),
        typeof(ICommand),
        typeof(FactoryMapControl),
        new PropertyMetadata(null));

    private static readonly GeometryFactory GeometryFactory = new();

    private MapsuiMapControl? _surface;
    private Mapsui.Map? _currentMap;
    private MemoryLayer? _planLayer;
    private MemoryLayer? _footprintLayer;
    private MemoryLayer? _routeLayer;
    private MemoryLayer? _accuracyLayer;
    private MemoryLayer? _originLayer;
    private MemoryLayer? _selectionLayer;
    private MemoryLayer? _assetLayer;
    private Floor? _floor;
    private bool _loaded;
    private string? _pendingFocusAssetId;
    private Route? _pendingFocusRoute;
    private string? _lastPlanError;

    public FactoryMapControl()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        ActualThemeChanged += OnActualThemeChanged;
    }

    public event EventHandler<string>? PlanFailed;

    public FactoryMap? Map
    {
        get => (FactoryMap?)GetValue(MapProperty);
        set => SetValue(MapProperty, value);
    }

    public string? MapDirectory
    {
        get => (string?)GetValue(MapDirectoryProperty);
        set => SetValue(MapDirectoryProperty, value);
    }

    public string? FloorId
    {
        get => (string?)GetValue(FloorIdProperty);
        set => SetValue(FloorIdProperty, value);
    }

    public string? SelectedAssetId
    {
        get => (string?)GetValue(SelectedAssetIdProperty);
        set => SetValue(SelectedAssetIdProperty, value);
    }

    public Route? Route
    {
        get => (Route?)GetValue(RouteProperty);
        set => SetValue(RouteProperty, value);
    }

    public PositionSample? CurrentPosition
    {
        get => (PositionSample?)GetValue(CurrentPositionProperty);
        set => SetValue(CurrentPositionProperty, value);
    }

    public ICommand? AssetTappedCommand
    {
        get => (ICommand?)GetValue(AssetTappedCommandProperty);
        set => SetValue(AssetTappedCommandProperty, value);
    }

    public IReadOnlyList<string> LayerNames =>
        _currentMap?.Layers.Select(layer => layer.Name ?? layer.GetType().Name).ToArray()
        ?? Array.Empty<string>();

    public bool HasNonMemoryLayer =>
        _currentMap?.Layers.Any(layer =>
            !string.Equals(layer.GetType().FullName, "Mapsui.Layers.MemoryLayer", StringComparison.Ordinal)) ?? false;

    public string? ViewportSummary =>
        _currentMap is null
            ? null
            : string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"center=({_currentMap.Navigator.Viewport.CenterX:0.###},{_currentMap.Navigator.Viewport.CenterY:0.###}) resolution={_currentMap.Navigator.Viewport.Resolution:0.####} size={_currentMap.Navigator.Viewport.Width:0.##}x{_currentMap.Navigator.Viewport.Height:0.##}");

    public double CurrentResolution => _currentMap?.Navigator.Viewport.Resolution ?? 0d;

    public void FitMap()
    {
        _pendingFocusAssetId = null;
        _pendingFocusRoute = null;
        if (_currentMap is null || _floor is null)
        {
            return;
        }

        _currentMap.Navigator.ZoomToBox(new MRect(0d, 0d, _floor.Width, _floor.Height), MBoxFit.Fit);
        _surface?.ForceUpdate();
    }

    public void ZoomIn()
    {
        if (_currentMap is null)
        {
            return;
        }

        _currentMap.Navigator.ZoomIn();
        _surface?.ForceUpdate();
    }

    public void ZoomOut()
    {
        if (_currentMap is null)
        {
            return;
        }

        _currentMap.Navigator.ZoomOut();
        _surface?.ForceUpdate();
    }

    public void FocusAsset(string assetId)
    {
        if (string.IsNullOrWhiteSpace(assetId) || Map is null)
        {
            return;
        }

        var asset = Map.Assets?.FirstOrDefault(candidate =>
            candidate is not null && string.Equals(candidate.Id, assetId, StringComparison.Ordinal));
        if (asset is null)
        {
            return;
        }

        var floor = Map.Floors?.FirstOrDefault(candidate =>
            candidate is not null && string.Equals(candidate.Id, asset.FloorId, StringComparison.Ordinal));
        if (floor is null)
        {
            return;
        }

        if (_floor is null || !string.Equals(_floor.Id, floor.Id, StringComparison.Ordinal))
        {
            _pendingFocusAssetId = assetId;
            FloorId = floor.Id;
            return;
        }

        ApplyAssetFocus(asset, floor);
    }

    public void FocusRoute(Route route)
    {
        ArgumentNullException.ThrowIfNull(route);
        if (_currentMap is null || _floor is null || route.Polyline is null || route.Polyline.Count == 0)
        {
            _pendingFocusRoute = route;
            return;
        }

        if (route.Polyline.Count == 1)
        {
            var node = route.Polyline[0];
            _currentMap.Navigator.CenterOnAndZoomTo(new MPoint(node.X, _floor.Height - node.Y), ComputeFocusResolution(_floor));
            _surface?.ForceUpdate();
            return;
        }

        var minX = route.Polyline.Min(node => node.X);
        var maxX = route.Polyline.Max(node => node.X);
        var minY = route.Polyline.Min(node => node.Y);
        var maxY = route.Polyline.Max(node => node.Y);
        const double padding = 2d;
        var box = new MRect(
            Math.Max(0d, minX - padding),
            Math.Max(0d, minY - padding),
            Math.Min(_floor.Width, maxX + padding),
            Math.Min(_floor.Height, maxY + padding));
        if (box.Width <= 0d || box.Height <= 0d)
        {
            var node = route.Polyline[0];
            _currentMap.Navigator.CenterOnAndZoomTo(new MPoint(node.X, _floor.Height - node.Y), ComputeFocusResolution(_floor));
        }
        else
        {
            _currentMap.Navigator.ZoomToBox(box, MBoxFit.Fit);
        }

        _surface?.ForceUpdate();
    }

    /// <summary>Centers the current view on a floor coordinate without changing zoom.</summary>
    public void CenterOnFloorPoint(double floorX, double floorY)
    {
        if (_currentMap is null || _floor is null || !double.IsFinite(floorX) || !double.IsFinite(floorY))
        {
            return;
        }

        var resolution = _currentMap.Navigator.Viewport.Resolution;
        if (!double.IsFinite(resolution) || resolution <= 0d)
        {
            return;
        }

        _currentMap.Navigator.CenterOnAndZoomTo(new MPoint(floorX, _floor.Height - floorY), resolution);
        _surface?.ForceUpdate();
    }

    public bool TryFloorToScreen(double floorX, double floorY, out double screenX, out double screenY)
    {
        if (_currentMap is null || _floor is null || !double.IsFinite(floorX) || !double.IsFinite(floorY))
        {
            screenX = 0d;
            screenY = 0d;
            return false;
        }

        var (x, y) = _currentMap.Navigator.Viewport.WorldToScreenXY(floorX, _floor.Height - floorY);
        screenX = x;
        screenY = y;
        return true;
    }

    public bool TryWorldToScreen(double worldX, double worldY, out double screenX, out double screenY)
    {
        if (_currentMap is null || !double.IsFinite(worldX) || !double.IsFinite(worldY))
        {
            screenX = 0d;
            screenY = 0d;
            return false;
        }

        var (x, y) = _currentMap.Navigator.Viewport.WorldToScreenXY(worldX, worldY);
        screenX = x;
        screenY = y;
        return true;
    }

    public byte[]? CaptureSnapshot()
    {
        if (_surface is null || _currentMap is null)
        {
            return null;
        }

        try
        {
            return _surface.GetSnapshot(_currentMap.Layers.ToList(), RenderFormat.Png, 100);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void OnMapSourceChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args) =>
        ((FactoryMapControl)dependencyObject).RebuildSurface();

    private static void OnSelectedAssetChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args) =>
        ((FactoryMapControl)dependencyObject).UpdateSelectionLayer();

    private static void OnRouteChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args) =>
        ((FactoryMapControl)dependencyObject).UpdateRouteLayer();

    private static void OnCurrentPositionChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args) =>
        ((FactoryMapControl)dependencyObject).UpdatePositionLayers();

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _loaded = true;
        EnsureSurface();
        RebuildSurface();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _loaded = false;
        DisposeSurface();
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args)
    {
        if (_loaded)
        {
            RebuildSurface();
        }
    }

    private void OnSurfaceLoaded(object sender, RoutedEventArgs e)
    {
        ApplyPendingView();
    }

    private void EnsureSurface()
    {
        if (_surface is not null)
        {
            return;
        }

        _surface = new MapsuiMapControl
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        AutomationProperties.SetName(_surface, "Factory map");
        _surface.MapTapped += OnMapTapped;
        _surface.Loaded += OnSurfaceLoaded;
        SurfaceHost.Children.Add(_surface);
    }

    private void DisposeSurface()
    {
        if (_surface is not null)
        {
            _surface.MapTapped -= OnMapTapped;
            _surface.Loaded -= OnSurfaceLoaded;
            SurfaceHost.Children.Remove(_surface);
            _surface.Dispose();
            _surface = null;
        }

        _currentMap = null;
        _planLayer = null;
        _footprintLayer = null;
        _routeLayer = null;
        _accuracyLayer = null;
        _originLayer = null;
        _selectionLayer = null;
        _assetLayer = null;
        _floor = null;
    }

    private void RebuildSurface()
    {
        if (!_loaded || _surface is null)
        {
            return;
        }

        var map = Map;
        var floor = map?.Floors?.FirstOrDefault(candidate =>
            candidate is not null && string.Equals(candidate.Id, FloorId, StringComparison.Ordinal))
            ?? map?.Floors?.FirstOrDefault(candidate => candidate is not null);
        _floor = floor;
        _lastPlanError = null;

        _planLayer = new MemoryLayer("Floor plan");
        _footprintLayer = new MemoryLayer("Footprints");
        _routeLayer = new MemoryLayer("Route");
        _accuracyLayer = new MemoryLayer("Accuracy");
        _originLayer = new MemoryLayer("Origin");
        _selectionLayer = new MemoryLayer("Selection");
        _assetLayer = new MemoryLayer("Assets");

        var surfaceMap = new Mapsui.Map
        {
            BackColor = IsDarkTheme
                ? Color.FromArgb(255, 28, 32, 38)
                : Color.FromArgb(255, 207, 218, 230),
        };
        surfaceMap.Layers.Add(_planLayer);
        surfaceMap.Layers.Add(_footprintLayer);
        surfaceMap.Layers.Add(_routeLayer);
        surfaceMap.Layers.Add(_accuracyLayer);
        surfaceMap.Layers.Add(_originLayer);
        surfaceMap.Layers.Add(_selectionLayer);
        surfaceMap.Layers.Add(_assetLayer);
        _currentMap = surfaceMap;
        _surface.Map = surfaceMap;

        if (map is not null && floor is not null)
        {
            BuildPlanLayer(floor);
            BuildFootprintLayer(map, floor);
            BuildAssetLayer(map, floor);
        }

        UpdateSelectionLayer();
        UpdateRouteLayer();
        UpdatePositionLayers();
        RefreshGraphics();
        ReportPlanErrorIfNeeded();
        DispatcherQueue.TryEnqueue(ApplyPendingView);
    }

    private bool IsDarkTheme => ActualTheme == ElementTheme.Dark;

    private void BuildPlanLayer(Floor floor)
    {
        if (_planLayer is null)
        {
            return;
        }

        try
        {
            var directory = MapDirectory;
            if (string.IsNullOrWhiteSpace(directory))
            {
                directory = Path.Combine(AppContext.BaseDirectory, "maps", Map?.Site ?? string.Empty);
            }

            var planPath = Path.Combine(directory, floor.Plan);
            var bytes = Helper_FactoryWayfindingPlanImage.LoadRasterBytes(planPath, floor.Plan);
            var raster = new RasterFeature(new MRaster(bytes, new MRect(0d, 0d, floor.Width, floor.Height)));
            raster.Styles.Add(new RasterStyle());
            _planLayer.Features = new IFeature[] { raster };
        }
        catch (Exception ex) when (
            ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException)
        {
            _planLayer.Features = Array.Empty<IFeature>();
            _lastPlanError =
                $"Floor plan '{floor.Plan}' could not be loaded from '{MapDirectory ?? Path.Combine(AppContext.BaseDirectory, "maps", Map?.Site ?? string.Empty)}': {ex.Message} " +
                "Add the local floor plan next to map.json or correct the configured plan directory.";
        }
    }

    private void ReportPlanErrorIfNeeded()
    {
        if (_lastPlanError is null)
        {
            return;
        }

        var error = _lastPlanError;
        _lastPlanError = null;
        PlanFailed?.Invoke(this, error);
    }

    private void BuildFootprintLayer(FactoryMap map, Floor floor)
    {
        if (_footprintLayer is null || map.Assets is null)
        {
            return;
        }

        var features = new List<IFeature>();
        foreach (var asset in map.Assets)
        {
            if (asset?.Polygon is null ||
                asset.Polygon.Length < 3 ||
                !string.Equals(asset.FloorId, floor.Id, StringComparison.Ordinal))
            {
                continue;
            }

            try
            {
                var coordinates = asset.Polygon
                    .Where(point => point is not null && double.IsFinite(point.X) && double.IsFinite(point.Y))
                    .Select(point => new Coordinate(point.X, floor.Height - point.Y))
                    .ToList();
                if (coordinates.Count < 3)
                {
                    continue;
                }

                if (!coordinates[0].Equals2D(coordinates[^1]))
                {
                    coordinates.Add(coordinates[0]);
                }

                var polygon = new NetTopologySuite.Geometries.Polygon(new LinearRing(coordinates.ToArray()));
                if (!polygon.IsValid)
                {
                    continue;
                }

                var feature = new GeometryFeature(polygon);
                feature.Styles.Add(new VectorStyle
                {
                    Fill = new Brush(Color.FromArgb(60, 100, 116, 139)),
                    Line = new Pen(Color.FromArgb(150, 71, 85, 105), 1),
                });
                features.Add(feature);
            }
            catch (Exception)
            {
                // Ignore an unrenderable optional footprint; validation owns map correctness.
            }
        }

        _footprintLayer.Features = features;
    }

    private void BuildAssetLayer(FactoryMap map, Floor floor)
    {
        if (_assetLayer is null || map.Assets is null)
        {
            return;
        }

        var features = new List<IFeature>();
        foreach (var asset in map.Assets)
        {
            if (asset is null || !string.Equals(asset.FloorId, floor.Id, StringComparison.Ordinal))
            {
                continue;
            }

            var point = new PointFeature(asset.X, floor.Height - asset.Y)
            {
                Data = asset.Id,
            };
            point.Styles.Add(new SymbolStyle
            {
                SymbolType = SymbolType.Ellipse,
                SymbolScale = 1.05,
                Fill = new Brush(PinColor(asset.Type)),
                Outline = new Pen(Color.White, 2),
            });
            point.Styles.Add(new LabelStyle
            {
                Text = asset.Code,
                ForeColor = Color.FromArgb(255, 20, 46, 72),
                BackColor = new Brush(Color.FromArgb(225, 255, 255, 255)),
                Halo = new Pen(Color.White, 3),
                Offset = new Offset(0, 17),
                CollisionDetection = true,
            });
            features.Add(point);
        }

        _assetLayer.Features = features;
    }

    private static Color PinColor(string? type) => type switch
    {
        AssetTypes.Rack => Color.FromArgb(255, 40, 88, 155),
        AssetTypes.Press => Color.FromArgb(255, 166, 85, 12),
        AssetTypes.Checkpoint => Color.FromArgb(255, 0, 110, 103),
        AssetTypes.Beacon => Color.FromArgb(255, 120, 60, 160),
        AssetTypes.Equipment => Color.FromArgb(255, 108, 68, 164),
        AssetTypes.Zone => Color.FromArgb(255, 71, 85, 105),
        _ => Color.FromArgb(255, 90, 90, 90),
    };

    private void UpdateSelectionLayer()
    {
        if (_selectionLayer is null)
        {
            return;
        }

        var selectedId = SelectedAssetId;
        var asset = selectedId is null || Map?.Assets is null
            ? null
            : Map.Assets.FirstOrDefault(candidate =>
                candidate is not null && string.Equals(candidate.Id, selectedId, StringComparison.Ordinal));
        if (asset is null || _floor is null || !string.Equals(asset.FloorId, _floor.Id, StringComparison.Ordinal))
        {
            _selectionLayer.Features = Array.Empty<IFeature>();
            RefreshGraphics();
            return;
        }

        var halo = new PointFeature(asset.X, _floor.Height - asset.Y);
        halo.Styles.Add(new SymbolStyle
        {
            SymbolType = SymbolType.Ellipse,
            SymbolScale = 2.2,
            Fill = new Brush(Color.FromArgb(150, 255, 202, 99)),
            Outline = new Pen(Color.FromArgb(255, 160, 82, 0), 3),
        });
        _selectionLayer.Features = new IFeature[] { halo };
        RefreshGraphics();
    }

    private void UpdateRouteLayer()
    {
        if (_routeLayer is null)
        {
            return;
        }

        var route = Route;
        if (route?.Polyline is null ||
            route.Polyline.Count < 2 ||
            _floor is null ||
            !string.Equals(route.FloorId, _floor.Id, StringComparison.Ordinal))
        {
            _routeLayer.Features = Array.Empty<IFeature>();
            RefreshGraphics();
            return;
        }

        var coordinates = route.Polyline
            .Select(node => new Coordinate(node.X, _floor.Height - node.Y))
            .ToArray();
        var underStroke = new GeometryFeature(new LineString(coordinates));
        underStroke.Styles.Add(new VectorStyle
        {
            Line = new Pen(Color.FromArgb(235, 255, 255, 255), 10),
        });
        var stroke = new GeometryFeature(new LineString(coordinates));
        stroke.Styles.Add(new VectorStyle
        {
            Line = new Pen(Color.FromArgb(255, 0, 112, 120), 5),
        });
        _routeLayer.Features = new IFeature[] { underStroke, stroke };
        RefreshGraphics();
    }

    private void UpdatePositionLayers()
    {
        if (_accuracyLayer is null || _originLayer is null)
        {
            return;
        }

        var sample = CurrentPosition;
        if (sample is null ||
            _floor is null ||
            !string.Equals(sample.FloorId, _floor.Id, StringComparison.Ordinal) ||
            !double.IsFinite(sample.X) ||
            !double.IsFinite(sample.Y))
        {
            _accuracyLayer.Features = Array.Empty<IFeature>();
            _originLayer.Features = Array.Empty<IFeature>();
            RefreshGraphics();
            return;
        }

        var worldX = sample.X;
        var worldY = _floor.Height - sample.Y;
        var accuracyFeatures = new List<IFeature>();
        var originFeatures = new List<IFeature>();
        string markerLabel;

        if (sample.Source == Source.Satellite)
        {
            var radius = sample.Accuracy is > 0d and double accuracy ? accuracy : 0d;
            if (radius > 0d)
            {
                var ring = new GeometryFeature(GeometryFactory.CreatePoint(new Coordinate(worldX, worldY)).Buffer(radius));
                ring.Styles.Add(new VectorStyle
                {
                    Fill = new Brush(Color.FromArgb(48, 22, 123, 255)),
                    Line = new Pen(Color.FromArgb(210, 21, 105, 199), 2),
                });
                accuracyFeatures.Add(ring);
            }

            markerLabel = sample.Accuracy is double satelliteAccuracy && double.IsFinite(satelliteAccuracy)
                ? $"GPS ±{WayfindingGeometry.FormatMetres(satelliteAccuracy)} m"
                : "GPS fix";
        }
        else if (sample.Source == Source.Beacon)
        {
            const double approximateRadius = 8d;
            var zone = new GeometryFeature(GeometryFactory.CreatePoint(new Coordinate(worldX, worldY)).Buffer(approximateRadius));
            zone.Styles.Add(new VectorStyle
            {
                Fill = new Brush(Color.FromArgb(48, 120, 60, 160)),
                Line = new Pen(Color.FromArgb(210, 120, 60, 160), 2),
            });
            accuracyFeatures.Add(zone);
            markerLabel = "Approx. zone (beacon)";
        }
        else
        {
            markerLabel = "You are here";
        }

        var marker = new PointFeature(worldX, worldY);
        var markerColor = sample.Source switch
        {
            Source.Satellite => Color.FromArgb(255, 22, 101, 194),
            Source.Beacon => Color.FromArgb(255, 120, 60, 160),
            _ => Color.FromArgb(255, 0, 110, 103),
        };
        marker.Styles.Add(new SymbolStyle
        {
            SymbolType = SymbolType.Ellipse,
            SymbolScale = 1.15,
            Fill = new Brush(markerColor),
            Outline = new Pen(Color.White, 2),
        });
        marker.Styles.Add(new LabelStyle
        {
            Text = markerLabel,
            ForeColor = Color.FromArgb(255, 20, 55, 82),
            BackColor = new Brush(Color.FromArgb(225, 255, 255, 255)),
            Halo = new Pen(Color.White, 2),
            Offset = new Offset(0, -28),
            CollisionDetection = true,
        });
        originFeatures.Add(marker);

        _accuracyLayer.Features = accuracyFeatures;
        _originLayer.Features = originFeatures;
        RefreshGraphics();
    }

    private void ApplyPendingView()
    {
        if (_currentMap is null || _floor is null || !_loaded)
        {
            return;
        }

        if (_pendingFocusRoute is { } route)
        {
            _pendingFocusRoute = null;
            _pendingFocusAssetId = null;
            FocusRoute(route);
            return;
        }

        if (_pendingFocusAssetId is { } assetId && Map?.Assets is not null)
        {
            var asset = Map.Assets.FirstOrDefault(candidate =>
                candidate is not null && string.Equals(candidate.Id, assetId, StringComparison.Ordinal));
            if (asset is not null && string.Equals(asset.FloorId, _floor.Id, StringComparison.Ordinal))
            {
                _pendingFocusAssetId = null;
                ApplyAssetFocus(asset, _floor);
                return;
            }
        }

        FitMap();
    }

    private void ApplyAssetFocus(Asset asset, Floor floor)
    {
        if (_currentMap is null)
        {
            return;
        }

        _pendingFocusAssetId = null;
        _pendingFocusRoute = null;
        _currentMap.Navigator.CenterOnAndZoomTo(
            new MPoint(asset.X, floor.Height - asset.Y),
            ComputeFocusResolution(floor));
        _surface?.ForceUpdate();
    }

    private double ComputeFocusResolution(Floor floor)
    {
        if (_currentMap is null)
        {
            return 0.08d;
        }

        var viewport = _currentMap.Navigator.Viewport;
        var width = viewport.Width > 0d ? viewport.Width : 1d;
        var height = viewport.Height > 0d ? viewport.Height : 1d;
        var fitResolution = Math.Max(floor.Width / width, floor.Height / height);
        return double.IsFinite(fitResolution) && fitResolution > 0d
            ? fitResolution / 2.2d
            : 0.08d;
    }

    private void RefreshGraphics()
    {
        _currentMap?.RefreshGraphics();
        _surface?.ForceUpdate();
    }

    private void OnMapTapped(object? sender, MapEventArgs e)
    {
        if (_surface is null || _assetLayer is null)
        {
            return;
        }

        try
        {
            var info = _surface.GetMapInfo(e.ScreenPosition, new ILayer[] { _assetLayer });
            if (info?.Feature is BaseFeature feature && feature.Data is string assetId && !string.IsNullOrWhiteSpace(assetId))
            {
                var command = AssetTappedCommand;
                if (command?.CanExecute(assetId) == true)
                {
                    command.Execute(assetId);
                }
            }
        }
        catch (Exception)
        {
            // A tap outside a rendered feature is not an error.
        }
    }
}
