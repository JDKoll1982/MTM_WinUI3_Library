using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure;
using MTM_WinUI3_Library.Factory_Wayfinding.Services;
using MTM_WinUI3_Library.Factory_Wayfinding.ViewModels;
using MTM_WinUI3_Library.Factory_Wayfinding.Views;

namespace MTM_WinUI3_Library.Factory_Wayfinding.TestHost;

/// <summary>
/// Hosts the production FactoryWayfindingPage plus simulated position and edge-closure
/// controls. Everything is local and synthetic; no radio or network calls are made.
/// </summary>
public sealed partial class MainPage : Page
{
    private readonly string _mapPath;
    private readonly FactoryWayfindingOptions _options;
    private readonly Service_FactoryWayfindingMapProvider _provider;
    private readonly ViewModel_FactoryWayfinding _viewModel;
    private readonly List<LocationChoice> _locations = new();
    private readonly List<bool> _edgeOpen = new();
    private readonly List<CheckBox> _edgeBoxes = new();

    private FactoryWayfindingPage? _page;
    private FactoryMap? _baseMap;
    private Floor? _floor;
    private string? _mapDirectory;
    private bool _hostLoaded;
    private bool _suppressEvents;
    private bool _suppressEdgeEvents;

    public MainPage()
    {
        _mapPath = ResolveMapPath(Environment.GetCommandLineArgs().Skip(1).ToArray());
        _options = new FactoryWayfindingOptions { MapFilePath = _mapPath };
        _provider = new Service_FactoryWayfindingMapProvider(_options);
        _viewModel = new ViewModel_FactoryWayfinding(_provider, _options);
        _viewModel.StartPointRequested += OnStartPointRequested;

        InitializeComponent();
        Loaded += OnHostLoaded;
        Unloaded += OnHostUnloaded;
    }

    private async void OnHostLoaded(object sender, RoutedEventArgs e)
    {
        if (_hostLoaded)
        {
            return;
        }

        _hostLoaded = true;
        await _viewModel.InitializeAsync();

        if (_viewModel.Map is { } map)
        {
            InitializeHostMapState(map, _viewModel.MapDirectory);
            HostStatusText.Text = $"map: {Path.GetFileName(_mapPath)} · site {map.Site} · revision {map.Revision}";
        }
        else
        {
            HostStatusText.Text = "map load failed — see the page banner";
        }

        _page = new FactoryWayfindingPage(_viewModel);
        PageHost.Children.Add(_page);
    }

    private void OnHostUnloaded(object sender, RoutedEventArgs e)
    {
        _viewModel.StartPointRequested -= OnStartPointRequested;
        _viewModel.Dispose();
        _provider.Dispose();
    }

    private void InitializeHostMapState(FactoryMap map, string? mapDirectory)
    {
        _baseMap = map;
        _floor = map.Floors?.FirstOrDefault(floor => floor is not null);
        _mapDirectory = mapDirectory;
        _edgeOpen.Clear();
        if (_floor?.Edges is not null)
        {
            foreach (var edge in _floor.Edges)
            {
                _edgeOpen.Add(edge?.Open ?? false);
            }
        }

        BuildEdgeControls();
        BuildLocationChoices();
    }

    private void BuildEdgeControls()
    {
        EdgesPanel.Children.Clear();
        _edgeBoxes.Clear();
        if (_floor?.Edges is null)
        {
            return;
        }

        _suppressEdgeEvents = true;
        try
        {
            for (var i = 0; i < _floor.Edges.Length; i++)
            {
                var index = i;
                var edge = _floor.Edges[i];
                var checkBox = new CheckBox
                {
                    Content = $"Open {edge.A} ↔ {edge.B} ({WayfindingGeometry.FormatMetres(edge.Metres)} m)",
                    IsChecked = _edgeOpen[index],
                };
                AutomationProperties.SetAutomationId(checkBox, $"TestHarness.Edge.{index}");
                AutomationProperties.SetName(checkBox, $"Open edge {edge.A} to {edge.B}");
                checkBox.Checked += (_, _) => SetEdgeOpen(index, true);
                checkBox.Unchecked += (_, _) => SetEdgeOpen(index, false);
                _edgeBoxes.Add(checkBox);
                EdgesPanel.Children.Add(checkBox);
            }
        }
        finally
        {
            _suppressEdgeEvents = false;
        }
    }

    private void SetEdgeOpen(int index, bool open)
    {
        if (_suppressEdgeEvents || index < 0 || index >= _edgeOpen.Count || _edgeOpen[index] == open)
        {
            return;
        }

        _edgeOpen[index] = open;
        RefreshWorkingMap();
    }

    private void RefreshWorkingMap()
    {
        if (_baseMap is null || _floor is null)
        {
            return;
        }

        var floors = _baseMap.Floors.ToArray();
        var index = Array.FindIndex(
            floors,
            floor => string.Equals(floor?.Id, _floor.Id, StringComparison.Ordinal));
        if (index < 0)
        {
            return;
        }

        var edges = floors[index].Edges?.ToArray() ?? Array.Empty<AisleEdge>();
        for (var i = 0; i < edges.Length && i < _edgeOpen.Count; i++)
        {
            edges[i] = edges[i] with { Open = _edgeOpen[i] };
        }

        floors[index] = floors[index] with { Edges = edges };
        var workingMap = _baseMap with { Floors = floors };
        _viewModel.UpdateMap(workingMap, _mapDirectory);
    }

    private void OnResetClosuresClicked(object sender, RoutedEventArgs e)
    {
        _suppressEdgeEvents = true;
        try
        {
            for (var i = 0; i < _edgeOpen.Count; i++)
            {
                _edgeOpen[i] = true;
                if (i < _edgeBoxes.Count)
                {
                    _edgeBoxes[i].IsChecked = true;
                }
            }
        }
        finally
        {
            _suppressEdgeEvents = false;
        }

        RefreshWorkingMap();
    }

    private async void OnReloadMapClicked(object sender, RoutedEventArgs e)
    {
        await _viewModel.ReloadMapAsync();
        if (_viewModel.Map is { } map)
        {
            InitializeHostMapState(map, _viewModel.MapDirectory);
            HostStatusText.Text = $"map reloaded: {Path.GetFileName(_mapPath)} · revision {map.Revision}";
        }
        else
        {
            HostStatusText.Text = "map load failed — see the page banner";
        }
    }

    private void BuildLocationChoices()
    {
        _locations.Clear();
        if (_baseMap is null || _floor is null)
        {
            _suppressEvents = true;
            LocationCombo.ItemsSource = null;
            _suppressEvents = false;
            return;
        }

        _locations.Add(new LocationChoice { Label = "No location" });

        var checkpoints = _baseMap.Assets
            .Where(asset => asset is not null &&
                string.Equals(asset.Type, AssetTypes.Checkpoint, StringComparison.Ordinal) &&
                string.Equals(asset.FloorId, _floor.Id, StringComparison.Ordinal))
            .ToArray();

        foreach (var checkpoint in checkpoints)
        {
            _locations.Add(new LocationChoice
            {
                Label = $"Manual checkpoint · {checkpoint.Code} {checkpoint.Name}",
                Sample = new PositionSample(
                    Source.Manual,
                    checkpoint.FloorId,
                    checkpoint.X,
                    checkpoint.Y,
                    DateTimeOffset.Now,
                    CheckpointId: checkpoint.Id),
            });
        }

        var dock = checkpoints.FirstOrDefault(checkpoint =>
                string.Equals(checkpoint.Code, "D-01", StringComparison.Ordinal))
            ?? checkpoints.FirstOrDefault();
        if (dock is not null)
        {
            _locations.Add(new LocationChoice
            {
                Label = $"Simulated GPS · 5 m accuracy ({dock.Code})",
                Sample = new PositionSample(
                    Source.Satellite,
                    dock.FloorId,
                    dock.X,
                    dock.Y,
                    DateTimeOffset.Now,
                    Accuracy: 5d),
            });
            _locations.Add(new LocationChoice
            {
                Label = $"Simulated GPS · 80 m accuracy ({dock.Code}, rejected)",
                Sample = new PositionSample(
                    Source.Satellite,
                    dock.FloorId,
                    dock.X,
                    dock.Y,
                    DateTimeOffset.Now,
                    Accuracy: 80d),
            });
        }

        var beacon = _baseMap.Assets.FirstOrDefault(asset =>
            asset is not null &&
            string.Equals(asset.Type, AssetTypes.Beacon, StringComparison.Ordinal) &&
            string.Equals(asset.FloorId, _floor.Id, StringComparison.Ordinal));
        if (beacon is not null)
        {
            _locations.Add(new LocationChoice
            {
                Label = $"Simulated Bluetooth · {beacon.Code} approx. {beacon.Location}",
                Sample = new PositionSample(
                    Source.Beacon,
                    beacon.FloorId,
                    beacon.X,
                    beacon.Y,
                    DateTimeOffset.Now,
                    Zone: beacon.Location,
                    BeaconId: beacon.Id,
                    Rssi: -62d),
            });
        }

        _suppressEvents = true;
        try
        {
            LocationCombo.ItemsSource = null;
            LocationCombo.ItemsSource = _locations;
            LocationCombo.SelectedIndex = 0;
        }
        finally
        {
            _suppressEvents = false;
        }

        ApplyLocation(_locations[0]);
    }

    private void OnLocationChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents)
        {
            return;
        }

        ApplyLocation(LocationCombo.SelectedItem as LocationChoice);
    }

    private void ApplyLocation(LocationChoice? choice)
    {
        if (choice is null)
        {
            return;
        }

        _ = _viewModel.SetPositionAsync(choice.Sample);
    }

    private void OnStartPointRequested(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_hostLoaded)
            {
                LocationCombo.Focus(FocusState.Programmatic);
            }
        });
    }

    private static string ResolveMapPath(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--map", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                return ResolveMapInput(args[i + 1]);
            }
        }

        var first = args.FirstOrDefault(argument => !argument.StartsWith("--", StringComparison.Ordinal));
        return !string.IsNullOrWhiteSpace(first)
            ? ResolveMapInput(first)
            : Path.Combine(AppContext.BaseDirectory, "maps", "demo", "map.json");
    }

    private static string ResolveMapInput(string input)
    {
        var fullPath = Path.GetFullPath(input);
        return Directory.Exists(fullPath) ? Path.Combine(fullPath, "map.json") : fullPath;
    }

    private sealed class LocationChoice
    {
        public required string Label { get; init; }

        public PositionSample? Sample { get; init; }

        public override string ToString() => Label;
    }
}
