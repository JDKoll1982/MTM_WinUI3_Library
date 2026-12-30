using Microsoft.UI.Xaml;
using MTM_WinUI3_Library.Factory_Wayfinding.Controls;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using MTM_WinUI3_Library.Factory_Wayfinding.Services;
using SkiaSharp;
using Svg.Skia;

namespace MTM_WinUI3_Library.Factory_Wayfinding.TestHost;

/// <summary>
/// Milestone 2 corner and pin projection verification. Samples the local Mapsui snapshot at
/// computed floor->screen positions across several zoom levels and confirms every map layer is
/// an in-memory layer.
/// </summary>
internal static class VerificationRunner
{
    private const int InsideOutsideOffsetDips = 12;

    public static async Task RunAsync(string[] args)
    {
        var lines = new List<string>();
        var failed = false;

        void Record(bool passed, string message)
        {
            if (!passed)
            {
                failed = true;
            }

            lines.Add($"{(passed ? "PASS" : "FAIL")} {message}");
        }

        try
        {
            var mapPath = ResolveMapPath(args);
            var mapDirectory = Path.GetDirectoryName(Path.GetFullPath(mapPath))
                ?? throw new InvalidOperationException("Map path has no parent directory.");
            var store = new Service_FactoryMapStore(mapDirectory);
            var map = await store.LoadFileAsync(mapPath);
            var floor = map.Floors.FirstOrDefault()
                ?? throw new InvalidDataException("Map has no floor.");

            var control = new FactoryMapControl
            {
                Map = map,
                MapDirectory = mapDirectory,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
            };
            var window = new Window
            {
                Title = "Factory Wayfinding M2 verification",
                Content = control,
            };
            window.AppWindow.Resize(new Windows.Graphics.SizeInt32(1200, 800));
            window.Activate();
            await Task.Delay(1600);
            control.FitMap();
            await Task.Delay(500);

            Record(control.ActualWidth > 100d && control.ActualHeight > 100d,
                $"control laid out at {control.ActualWidth:0.#}x{control.ActualHeight:0.#} DIPs; {control.ViewportSummary}");
            Record(!control.HasNonMemoryLayer,
                $"all layers are in-memory (no tile, network or remote layer); layers=[{string.Join(", ", control.LayerNames)}]");

            var rasterDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MTM_WinUI3_Library",
                "Factory_Wayfinding_TestHost",
                "m2-raster-plan");
            Directory.CreateDirectory(rasterDirectory);
            var rasterPlanPath = WriteRasterPlan(Path.Combine(mapDirectory, floor.Plan), rasterDirectory);
            var variantPlans = new (string Name, string PlanFileName, string Directory)[]
            {
                ("svg-sanitized", floor.Plan, mapDirectory),
                ("raster-png", Path.GetFileName(rasterPlanPath), rasterDirectory),
            };

            foreach (var variant in variantPlans)
            {
                var variantFloor = floor with { Plan = variant.PlanFileName };
                var variantMap = map with
                {
                    Floors = map.Floors
                        .Select(candidate => candidate is not null && string.Equals(candidate.Id, floor.Id, StringComparison.Ordinal) ? variantFloor : candidate!)
                        .ToArray(),
                };
                var activeFloor = variantMap.Floors.First(candidate =>
                    string.Equals(candidate?.Id, floor.Id, StringComparison.Ordinal));

                control.Map = null;
                await Task.Delay(120);
                control.MapDirectory = variant.Directory;
                control.Map = variantMap;
                await Task.Delay(900);
                control.FitMap();
                await Task.Delay(450);

                Record(!control.HasNonMemoryLayer,
                    $"variant {variant.Name}: all layers in-memory; layers=[{string.Join(", ", control.LayerNames)}]");

                var profiles = new (string Name, Action Apply)[]
                {
                    ("fit", control.FitMap),
                    ("zoom-in-2", () => { control.FitMap(); control.ZoomIn(); control.ZoomIn(); }),
                    ("zoom-in-5", () => { control.FitMap(); for (var i = 0; i < 5; i++) { control.ZoomIn(); } }),
                    ("zoom-out-3", () => { control.FitMap(); for (var i = 0; i < 3; i++) { control.ZoomOut(); } }),
                };
                var assets = variantMap.Assets.Where(asset =>
                    asset is not null &&
                    string.Equals(asset.FloorId, activeFloor.Id, StringComparison.Ordinal)).ToArray();
                var corners = new[]
                {
                    (Name: "NW", X: 0d, Y: 0d),
                    (Name: "NE", X: activeFloor.Width, Y: 0d),
                    (Name: "SW", X: 0d, Y: activeFloor.Height),
                    (Name: "SE", X: activeFloor.Width, Y: activeFloor.Height),
                };

                foreach (var profile in profiles)
                {
                    var label = $"variant {variant.Name} profile {profile.Name}";
                    profile.Apply();
                    await Task.Delay(450);
                    var resolution = control.CurrentResolution;
                    Record(double.IsFinite(resolution) && resolution > 0d,
                        $"{label}: viewport={control.ViewportSummary}");

                    var pinPasses = 0;
                    var pinNotes = new List<string>();
                    foreach (var asset in assets)
                    {
                        control.CenterOnFloorPoint(asset.X, asset.Y);
                        await Task.Delay(220);
                        using var bitmap = DecodeSnapshot(control);
                        if (bitmap is null || !control.TryFloorToScreen(asset.X, asset.Y, out var screenX, out var screenY))
                        {
                            Record(false, $"{label}: {asset.Code} snapshot/projection unavailable");
                            continue;
                        }

                        var scaleX = bitmap.Width / Math.Max(1d, control.ActualWidth);
                        var scaleY = bitmap.Height / Math.Max(1d, control.ActualHeight);
                        var hasPixel = TryAveragePatch(bitmap, screenX, screenY, scaleX, scaleY, 1, out var actual);
                        var expected = PinColor(asset.Type);
                        var distance = hasPixel ? ColorDistance(actual, expected) : int.MaxValue;
                        var passed = hasPixel && distance <= 90;
                        if (!passed && hasPixel)
                        {
                            // At very low zoom, constant-size pins can overlap; accept a co-located
                            // pin's color when that pin's projected center is within its symbol size.
                            foreach (var other in assets)
                            {
                                if (string.Equals(other.Id, asset.Id, StringComparison.Ordinal) ||
                                    !control.TryFloorToScreen(other.X, other.Y, out var otherX, out var otherY))
                                {
                                    continue;
                                }

                                var separation = Math.Sqrt(
                                    ((otherX - screenX) * (otherX - screenX)) +
                                    ((otherY - screenY) * (otherY - screenY)));
                                if (separation <= 18d && ColorDistance(actual, PinColor(other.Type)) <= 90)
                                {
                                    passed = true;
                                    pinNotes.Add($"{asset.Code} covered by {other.Code} at {separation:0.#} DIPs");
                                    break;
                                }
                            }
                        }

                        pinPasses += passed ? 1 : 0;
                        if (!passed)
                        {
                            Record(false,
                                $"{label}: pin {asset.Code} ({asset.Type}) at screen ({screenX:0.#},{screenY:0.#}) actual={Hex(actual)} expected={Hex(expected)} distance={distance}");
                        }
                    }

                    var pinNote = pinNotes.Count == 0 ? string.Empty : $" ({string.Join("; ", pinNotes)})";
                    Record(pinPasses == assets.Length,
                        $"{label}: {pinPasses}/{assets.Length} pins rendered at projected positions{pinNote}");

                    var cornerPasses = 0;
                    foreach (var corner in corners)
                    {
                        control.CenterOnFloorPoint(corner.X, corner.Y);
                        await Task.Delay(220);
                        using var bitmap = DecodeSnapshot(control);
                        if (bitmap is null ||
                            !control.TryFloorToScreen(corner.X, corner.Y, out var cornerX, out var cornerY) ||
                            !control.TryFloorToScreen(activeFloor.Width / 2d, activeFloor.Height / 2d, out var centerX, out var centerY))
                        {
                            Record(false, $"{label}: corner {corner.Name} snapshot/projection unavailable");
                            continue;
                        }

                        var scaleX = bitmap.Width / Math.Max(1d, control.ActualWidth);
                        var scaleY = bitmap.Height / Math.Max(1d, control.ActualHeight);
                        var dx = centerX - cornerX;
                        var dy = centerY - cornerY;
                        var length = Math.Sqrt((dx * dx) + (dy * dy));
                        if (length <= 1e-6)
                        {
                            Record(false, $"{label}: corner {corner.Name} projection collapsed");
                            continue;
                        }

                        dx /= length;
                        dy /= length;
                        var insideX = cornerX + (dx * InsideOutsideOffsetDips);
                        var insideY = cornerY + (dy * InsideOutsideOffsetDips);
                        var outsideX = cornerX - (dx * InsideOutsideOffsetDips);
                        var outsideY = cornerY - (dy * InsideOutsideOffsetDips);
                        var insideOk = TryAveragePatch(bitmap, insideX, insideY, scaleX, scaleY, 2, out var inside);
                        var outsideOk = TryAveragePatch(bitmap, outsideX, outsideY, scaleX, scaleY, 2, out var outside);
                        if (!insideOk || !outsideOk)
                        {
                            Record(false,
                                $"{label}: corner {corner.Name} sample outside snapshot at ({cornerX:0.#},{cornerY:0.#})");
                            continue;
                        }

                        var distance = ColorDistance(inside, outside);
                        var passed = distance >= 30;
                        cornerPasses += passed ? 1 : 0;
                        if (!passed)
                        {
                            Record(false,
                                $"{label}: corner {corner.Name} inside={Hex(inside)} outside={Hex(outside)} distance={distance}");
                        }
                    }

                    Record(cornerPasses == corners.Length,
                        $"{label}: {cornerPasses}/{corners.Length} floor-plan corners aligned with projected bounds");
                }
            }

            var snapshot = control.CaptureSnapshot();
            Record(snapshot is { Length: > 0 }, $"final snapshot bytes={(snapshot?.Length ?? 0)}");
        }
        catch (Exception ex)
        {
            Record(false, $"verification exception: {ex}");
        }
        finally
        {
            lines.Add(failed ? "RESULT=FAIL" : "RESULT=PASS");
            var outputPath = ResolveOutputPath(args);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
                File.WriteAllLines(outputPath, lines);
            }
            catch (Exception)
            {
            }

            Environment.Exit(failed ? 1 : 0);
        }
    }

    private static string WriteRasterPlan(string sourceSvgPath, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        var outputPath = Path.Combine(outputDirectory, "floor.png");
        using var svg = new SKSvg();
        var picture = svg.Load(sourceSvgPath);
        if (picture is null)
        {
            throw new InvalidDataException("Could not load the source SVG plan for raster verification.");
        }

        using var stream = File.Create(outputPath);
        if (!svg.Save(stream, SKColors.White, SKEncodedImageFormat.Png, 100, 1f, 1f))
        {
            throw new InvalidDataException("Could not rasterize the source SVG plan.");
        }

        return outputPath;
    }

    private static SKBitmap? DecodeSnapshot(FactoryMapControl control)
    {
        var bytes = control.CaptureSnapshot();
        return bytes is null || bytes.Length == 0 ? null : SKBitmap.Decode(bytes);
    }

    private static bool TryAveragePatch(
        SKBitmap bitmap,
        double screenX,
        double screenY,
        double scaleX,
        double scaleY,
        int radius,
        out SKColor average)
    {
        average = default;
        var centerX = (int)Math.Round(screenX * scaleX);
        var centerY = (int)Math.Round(screenY * scaleY);
        if (centerX - radius < 0 ||
            centerY - radius < 0 ||
            centerX + radius >= bitmap.Width ||
            centerY + radius >= bitmap.Height)
        {
            return false;
        }

        long red = 0;
        long green = 0;
        long blue = 0;
        var count = 0;
        for (var y = centerY - radius; y <= centerY + radius; y++)
        {
            for (var x = centerX - radius; x <= centerX + radius; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                red += pixel.Red;
                green += pixel.Green;
                blue += pixel.Blue;
                count++;
            }
        }

        average = new SKColor((byte)(red / count), (byte)(green / count), (byte)(blue / count));
        return true;
    }

    private static SKColor PinColor(string? type) => type switch
    {
        AssetTypes.Rack => new SKColor(40, 88, 155),
        AssetTypes.Press => new SKColor(166, 85, 12),
        AssetTypes.Checkpoint => new SKColor(0, 110, 103),
        AssetTypes.Beacon => new SKColor(120, 60, 160),
        AssetTypes.Equipment => new SKColor(108, 68, 164),
        AssetTypes.Zone => new SKColor(71, 85, 105),
        _ => new SKColor(90, 90, 90),
    };

    private static int ColorDistance(SKColor left, SKColor right) =>
        Math.Abs(left.Red - right.Red) + Math.Abs(left.Green - right.Green) + Math.Abs(left.Blue - right.Blue);

    private static string Hex(SKColor color) => $"#{color.Red:X2}{color.Green:X2}{color.Blue:X2}";

    private static string ResolveMapPath(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--map", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                var fullPath = Path.GetFullPath(args[i + 1]);
                return Directory.Exists(fullPath) ? Path.Combine(fullPath, "map.json") : fullPath;
            }
        }

        return Path.Combine(AppContext.BaseDirectory, "maps", "demo", "map.json");
    }

    private static string ResolveOutputPath(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--verify-output", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                return Path.GetFullPath(args[i + 1]);
            }
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MTM_WinUI3_Library",
            "Factory_Wayfinding_TestHost",
            "m2-verification.log");
    }
}
