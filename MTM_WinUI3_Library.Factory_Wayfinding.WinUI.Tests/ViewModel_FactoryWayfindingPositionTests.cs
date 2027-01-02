using System.Text;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure;
using MTM_WinUI3_Library.Factory_Wayfinding.Services;
using MTM_WinUI3_Library.Factory_Wayfinding.Tests;
using MTM_WinUI3_Library.Factory_Wayfinding.ViewModels;
using Xunit;

namespace MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests;

public sealed class ViewModel_FactoryWayfindingPositionTests : IDisposable
{
    private static readonly DateTimeOffset Origin = new(2027, 1, 2, 8, 0, 0, TimeSpan.Zero);

    private readonly string _root;

    public ViewModel_FactoryWayfindingPositionTests()
    {
        _root = Path.Combine(
            Path.GetTempPath(),
            "factory-wayfinding-winui-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [Fact]
    public async Task SetPositionAsync_WithOnlyStaleReadings_LeavesNoCurrentPositionAndNoRoute()
    {
        using var context = await PositionContext.CreateAsync(_root);
        var viewModel = context.ViewModel;
        viewModel.OnMapAssetTapped("a12");
        await viewModel.TakeMeThereAsync();

        Assert.Equal("a12", viewModel.SelectedAssetId);
        Assert.True(viewModel.IsRouteRequested);

        var now = DateTimeOffset.UtcNow;
        var staleSatellite = new PositionSample(
            Source.Satellite,
            "F1",
            10d,
            50d,
            now.AddMinutes(-2),
            Accuracy: 5d);
        var staleBeacon = new PositionSample(
            Source.Beacon,
            "F1",
            74d,
            30d,
            now.AddSeconds(-9),
            Zone: "Aisle 14",
            BeaconId: "b",
            Rssi: -62d);

        await viewModel.SetPositionAsync(staleSatellite);
        await viewModel.SetPositionAsync(staleBeacon);

        Assert.Null(viewModel.CurrentPosition);
        Assert.Null(viewModel.ActiveRoute);
        Assert.Empty(viewModel.Steps);
        Assert.Equal("Source: none", viewModel.SourceText);
    }

    [Fact]
    public async Task TimerExpiry_WithNoFurtherSample_ClearsPositionRouteAndSteps_AndOffersCheckInOnce()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var context = await PositionContext.CreateAsync(_root, clock);
        var viewModel = context.ViewModel;
        var offered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var startPointRequests = 0;
        viewModel.StartPointRequested += (_, _) =>
        {
            Interlocked.Increment(ref startPointRequests);
            offered.TrySetResult();
        };

        var reading = new PositionSample(Source.Satellite, "F1", 10d, 50d, Origin, Accuracy: 5d);
        await viewModel.SetPositionAsync(reading);
        Assert.Equal(reading, viewModel.CurrentPosition);
        Assert.Equal("Source: Satellite GPS ±5 m", viewModel.SourceText);

        viewModel.OnMapAssetTapped("a12");
        await viewModel.TakeMeThereAsync();
        Assert.NotNull(viewModel.ActiveRoute);
        Assert.NotEmpty(viewModel.Steps);
        Assert.False(offered.Task.IsCompleted);

        clock.Advance(TimeSpan.FromSeconds(16));
        await offered.Task.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Equal(1, Volatile.Read(ref startPointRequests));
        Assert.Null(viewModel.CurrentPosition);
        Assert.Null(viewModel.ActiveRoute);
        Assert.Empty(viewModel.Steps);
        Assert.NotNull(viewModel.SelectedAsset);
        Assert.Equal("a12", viewModel.SelectedAssetId);
        Assert.True(viewModel.IsRouteRequested);
    }

    [Fact]
    public async Task SetPositionAsync_AFutureStampedSample_IsNeverShownOrUsedAsTheStartingPoint()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var context = await PositionContext.CreateAsync(_root, clock);
        var viewModel = context.ViewModel;
        var future = new PositionSample(Source.Satellite, "F1", 10d, 50d, Origin.AddSeconds(1), Accuracy: 5d);

        await viewModel.SetPositionAsync(future);

        Assert.Null(viewModel.CurrentPosition);
        Assert.Equal("Source: none", viewModel.SourceText);

        viewModel.OnMapAssetTapped("a12");
        await viewModel.TakeMeThereAsync();

        Assert.Null(viewModel.ActiveRoute);
        Assert.Empty(viewModel.Steps);
        Assert.Contains("Choose a starting point to calculate the route.", viewModel.RouteMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Expiry_AtTheLimitAndOneTickLater_ClearsTheBoundPositionRouteAndSteps_AndKeepsTheTarget()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var context = await PositionContext.CreateAsync(_root, clock);
        var viewModel = context.ViewModel;
        var offered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var startPointRequests = 0;
        viewModel.StartPointRequested += (_, _) =>
        {
            Interlocked.Increment(ref startPointRequests);
            offered.TrySetResult();
        };

        var reading = new PositionSample(Source.Satellite, "F1", 10d, 50d, Origin, Accuracy: 5d);
        await viewModel.SetPositionAsync(reading);
        viewModel.OnMapAssetTapped("a12");
        await viewModel.TakeMeThereAsync();
        Assert.NotNull(viewModel.ActiveRoute);
        Assert.NotEmpty(viewModel.Steps);

        clock.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal(reading, viewModel.CurrentPosition);
        Assert.NotNull(viewModel.ActiveRoute);
        Assert.NotEmpty(viewModel.Steps);
        Assert.False(offered.Task.IsCompleted);

        clock.Advance(TimeSpan.FromTicks(1));
        await offered.Task.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Equal(1, Volatile.Read(ref startPointRequests));
        Assert.Null(viewModel.CurrentPosition);
        Assert.Null(viewModel.ActiveRoute);
        Assert.Empty(viewModel.Steps);
        Assert.NotNull(viewModel.SelectedAsset);
        Assert.Equal("a12", viewModel.SelectedAssetId);
        Assert.True(viewModel.IsRouteRequested);
        Assert.Contains("Choose a starting point to calculate the route.", viewModel.RouteMessage, StringComparison.Ordinal);
        Assert.Equal("No location selected — search and map still work. Choose a starting point to route.", viewModel.StatusText);
        Assert.Equal("Source: none", viewModel.SourceText);
    }

    [Fact]
    public async Task Expiry_WithNoRouteRequested_RaisesNoStartPointRequest_AndKeepsTheSelection()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var context = await PositionContext.CreateAsync(_root, clock);
        var viewModel = context.ViewModel;
        var startPointRequests = 0;
        viewModel.StartPointRequested += (_, _) => Interlocked.Increment(ref startPointRequests);

        await viewModel.SetPositionAsync(new PositionSample(Source.Satellite, "F1", 10d, 50d, Origin, Accuracy: 5d));
        viewModel.OnMapAssetTapped("a12");

        clock.Advance(TimeSpan.FromSeconds(16));

        Assert.Null(viewModel.CurrentPosition);
        Assert.Equal(0, Volatile.Read(ref startPointRequests));
        Assert.Equal("a12", viewModel.SelectedAssetId);
        Assert.NotNull(viewModel.SelectedAsset);
        Assert.False(viewModel.IsRouteRequested);
    }

    [Fact]
    public async Task ManualCheckIn_StaysCurrentWhileTheClockPassesBothSensorLimits()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var context = await PositionContext.CreateAsync(_root, clock);
        var viewModel = context.ViewModel;
        var manual = new PositionSample(Source.Manual, "F1", 10d, 50d, Origin, CheckpointId: "d");
        var resolved = manual with { Zone = "W" };

        await viewModel.SetPositionAsync(manual);
        Assert.Equal(resolved, viewModel.CurrentPosition);
        Assert.Equal("Source: Manual · D-01 Receiving dock", viewModel.SourceText);

        clock.Advance(TimeSpan.FromSeconds(16));

        Assert.Equal(resolved, viewModel.CurrentPosition);
        Assert.Equal("Source: Manual · D-01 Receiving dock", viewModel.SourceText);
    }

    [Fact]
    public async Task RejectedSampleForASource_DropsItsReadingAtOnce_AndAFreshReadingOfAnotherSourceBecomesCurrent()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var context = await PositionContext.CreateAsync(_root, clock);
        var viewModel = context.ViewModel;

        await viewModel.SetPositionAsync(new PositionSample(
            Source.Beacon, "F1", 74d, 30d, Origin.AddSeconds(-1), Zone: "Aisle 14", BeaconId: "b", Rssi: -62d));
        Assert.Equal("Source: Beacon · B-14 approx. Aisle 14", viewModel.SourceText);

        await viewModel.SetPositionAsync(new PositionSample(Source.Satellite, "F1", 10d, 50d, Origin, Accuracy: 5d));
        Assert.Equal("Source: Satellite GPS ±5 m", viewModel.SourceText);

        await viewModel.SetPositionAsync(new PositionSample(Source.Satellite, "F1", 10d, 50d, Origin, Accuracy: 80d));

        Assert.NotNull(viewModel.CurrentPosition);
        Assert.Equal(Source.Beacon, viewModel.CurrentPosition!.Source);
        Assert.Equal("Source: Beacon · B-14 approx. Aisle 14", viewModel.SourceText);
    }

    [Fact]
    public async Task AcceptedReadings_KeepTheSourceLabels_AndARejectedSampleKeepsTheOriginRejectionText()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var context = await PositionContext.CreateAsync(_root, clock);
        var viewModel = context.ViewModel;

        await viewModel.SetPositionAsync(new PositionSample(Source.Manual, "F1", 10d, 50d, Origin, CheckpointId: "d"));
        Assert.Equal("Source: Manual · D-01 Receiving dock", viewModel.SourceText);

        await viewModel.SetPositionAsync(new PositionSample(
            Source.Beacon, "F1", 74d, 30d, Origin, Zone: "Aisle 14", BeaconId: "b", Rssi: -62d));
        Assert.Equal("Source: Beacon · B-14 approx. Aisle 14", viewModel.SourceText);

        await viewModel.SetPositionAsync(new PositionSample(Source.Satellite, "F1", 10d, 50d, Origin, Accuracy: 5d));
        Assert.Equal("Source: Satellite GPS ±5 m", viewModel.SourceText);

        await viewModel.SetPositionAsync(new PositionSample(Source.Satellite, "F1", 10d, 50d, Origin, Accuracy: 80d));
        Assert.Equal("Source: Beacon · B-14 approx. Aisle 14", viewModel.SourceText);

        await viewModel.SetPositionAsync(new PositionSample(
            Source.Beacon, "F1", 74d, 30d, Origin, BeaconId: "missing", Rssi: -62d));
        Assert.Equal("Source: Manual · D-01 Receiving dock", viewModel.SourceText);

        await viewModel.SetPositionAsync(new PositionSample(Source.Manual, "F1", 10d, 50d, Origin, CheckpointId: "unknown"));

        Assert.Null(viewModel.CurrentPosition);
        Assert.Equal("Source: none", viewModel.SourceText);
        Assert.Equal(
            "Manual location rejected: checkpoint 'unknown' was not found on this floor. Choose a checkpoint.",
            viewModel.StatusText);
    }

    [Fact]
    public async Task TwoWindowsWithSeparateClocks_ExpireIndependently()
    {
        using var firstClock = new FakeTimeProvider(Origin);
        using var secondClock = new FakeTimeProvider(Origin);
        using var first = await PositionContext.CreateAsync(_root, firstClock);
        using var second = await PositionContext.CreateAsync(_root, secondClock);
        var reading = new PositionSample(Source.Satellite, "F1", 10d, 50d, Origin, Accuracy: 5d);

        await first.ViewModel.SetPositionAsync(reading);
        await second.ViewModel.SetPositionAsync(reading);
        Assert.NotNull(first.ViewModel.CurrentPosition);
        Assert.NotNull(second.ViewModel.CurrentPosition);

        firstClock.Advance(TimeSpan.FromSeconds(16));

        Assert.Null(first.ViewModel.CurrentPosition);
        Assert.Equal("Source: none", first.ViewModel.SourceText);
        Assert.NotNull(second.ViewModel.CurrentPosition);
        Assert.Equal("Source: Satellite GPS ±5 m", second.ViewModel.SourceText);

        secondClock.Advance(TimeSpan.FromSeconds(16));

        Assert.Null(second.ViewModel.CurrentPosition);
    }

    [Fact]
    public async Task ReloadMapAsync_KeepsAStillValidReading_AndDropsOneTheReloadedMapRejects()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var context = await PositionContext.CreateAsync(_root, clock);
        var viewModel = context.ViewModel;
        var reading = new PositionSample(Source.Satellite, "F1", 10d, 50d, Origin, Accuracy: 5d);

        await viewModel.SetPositionAsync(reading);
        Assert.Equal(reading, viewModel.CurrentPosition);

        await viewModel.ReloadMapAsync();

        Assert.Equal(reading, viewModel.CurrentPosition);
        Assert.Equal("Source: Satellite GPS ±5 m", viewModel.SourceText);

        File.WriteAllText(
            context.MapFilePath,
            FactoryMapJson.Serialize(RenamedFloor(DemoMaps.Load(), "F2")),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        await viewModel.ReloadMapAsync();

        Assert.Null(viewModel.CurrentPosition);
        Assert.Equal("Source: none", viewModel.SourceText);
        Assert.Equal("The selected floor is not part of the loaded map. Choose a starting point.", viewModel.StatusText);
    }

    [Fact]
    public async Task EndPositionSessionAndDispose_ClearTheShownPosition_AndStopTheTimer()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var context = await PositionContext.CreateAsync(_root, clock);
        var viewModel = context.ViewModel;
        var startPointRequests = 0;
        viewModel.StartPointRequested += (_, _) => Interlocked.Increment(ref startPointRequests);

        await viewModel.SetPositionAsync(new PositionSample(Source.Satellite, "F1", 10d, 50d, Origin, Accuracy: 5d));
        Assert.NotNull(viewModel.CurrentPosition);

        viewModel.EndPositionSession();

        Assert.Null(viewModel.CurrentPosition);
        Assert.Equal("Source: none", viewModel.SourceText);
        Assert.Equal(
            "No location selected — search and map still work. Choose a starting point to route.",
            viewModel.StatusText);

        clock.Advance(TimeSpan.FromHours(1));

        Assert.Null(viewModel.CurrentPosition);
        Assert.Equal(0, Volatile.Read(ref startPointRequests));

        await viewModel.SetPositionAsync(new PositionSample(
            Source.Satellite, "F1", 10d, 50d, clock.GetUtcNow(), Accuracy: 5d));
        Assert.NotNull(viewModel.CurrentPosition);

        viewModel.Dispose();
        clock.Advance(TimeSpan.FromHours(1));

        Assert.Null(viewModel.CurrentPosition);
        Assert.Equal("Source: none", viewModel.SourceText);
        Assert.Equal(0, Volatile.Read(ref startPointRequests));
    }

    [Fact]
    public async Task LoadWithoutAMap_LeavesNothingShown_AndRaisesNothingAsTheClockAdvances()
    {
        using var clock = new FakeTimeProvider(Origin);
        var options = new FactoryWayfindingOptions { MapFilePath = Path.Combine(_root, "missing-map", "map.json") };
        using var provider = new Service_FactoryWayfindingMapProvider(options);
        using var viewModel = new ViewModel_FactoryWayfinding(provider, options, clock);
        var startPointRequests = 0;
        viewModel.StartPointRequested += (_, _) => Interlocked.Increment(ref startPointRequests);

        await viewModel.InitializeAsync();
        Assert.False(viewModel.HasMap);
        Assert.Null(viewModel.CurrentPosition);

        await viewModel.SetPositionAsync(new PositionSample(Source.Satellite, "F1", 10d, 50d, Origin, Accuracy: 5d));
        clock.Advance(TimeSpan.FromHours(1));

        Assert.Null(viewModel.CurrentPosition);
        Assert.Equal("Source: none", viewModel.SourceText);
        Assert.Equal("No local map is loaded.", viewModel.StatusText);
        Assert.Equal(0, Volatile.Read(ref startPointRequests));
    }

    [Fact]
    public async Task LossWhileARouteCalculationIsRunning_LeavesNoRoutePublished()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var context = await PositionContext.CreateAsync(_root, clock);
        var viewModel = context.ViewModel;

        await viewModel.SetPositionAsync(new PositionSample(Source.Satellite, "F1", 10d, 50d, Origin, Accuracy: 5d));
        viewModel.OnMapAssetTapped("a12");

        var inFlight = viewModel.TakeMeThereAsync();
        var loss = viewModel.SetPositionAsync(new PositionSample(Source.Satellite, "F1", 10d, 50d, Origin, Accuracy: 80d));
        await Task.WhenAll(inFlight, loss);

        Assert.Null(viewModel.CurrentPosition);
        Assert.Null(viewModel.ActiveRoute);
        Assert.Empty(viewModel.Steps);
        Assert.Equal("a12", viewModel.SelectedAssetId);
        Assert.True(viewModel.IsRouteRequested);
        Assert.Contains("Satellite GPS fix rejected", viewModel.RouteMessage, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private sealed class PositionContext : IDisposable
    {
        private readonly Service_FactoryWayfindingMapProvider _provider;

        private PositionContext(Service_FactoryWayfindingMapProvider provider, ViewModel_FactoryWayfinding viewModel)
        {
            _provider = provider;
            ViewModel = viewModel;
        }

        public ViewModel_FactoryWayfinding ViewModel { get; }

        public string MapFilePath { get; private set; } = string.Empty;

        public static async Task<PositionContext> CreateAsync(string root, TimeProvider? clock = null)
        {
            var folder = Path.Combine(root, "map-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var mapFilePath = Path.Combine(folder, "map.json");
            File.WriteAllText(
                mapFilePath,
                FactoryMapJson.Serialize(DemoMaps.Load()),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.WriteAllText(
                Path.Combine(folder, "floor.svg"),
                File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "floor.svg")),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            var options = new FactoryWayfindingOptions { MapFilePath = mapFilePath };
            var provider = new Service_FactoryWayfindingMapProvider(options);
            var viewModel = new ViewModel_FactoryWayfinding(provider, options, clock);
            await viewModel.InitializeAsync();
            return new PositionContext(provider, viewModel) { MapFilePath = mapFilePath };
        }

        public void Dispose()
        {
            ViewModel.Dispose();
            _provider.Dispose();
        }
    }

    private static FactoryMap RenamedFloor(FactoryMap map, string floorId) =>
        map with
        {
            Floors = map.Floors.Select(floor => floor with { Id = floorId }).ToArray(),
            Assets = map.Assets.Select(asset => asset with { FloorId = floorId }).ToArray(),
        };
}
