using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotPopupComposerTests
{
    private const int BaseLeft = 100;
    private const int BaseTop = 100;
    private readonly Service_WorkflowScreenshotPopupComposer _composer = new();

    [Fact]
    public void Compose_ShouldOverlayPopupAtRelativeScreenPosition_WhenPopupIsInsideBaseWindow()
    {
        var basePng = TestImages.CreatePng(60, 40, SKColors.White);
        var overlayPng = TestImages.CreatePng(20, 10, SKColors.Red);

        var result = _composer.Compose(
            basePng,
            BaseLeft,
            BaseTop,
            [new Model_WorkflowScreenshotPopupOverlay(overlayPng, BaseLeft + 10, BaseTop + 5)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.Width.Should().Be(60);
        bitmap.Height.Should().Be(40);
        bitmap.GetPixel(12, 7).Should().Be(SKColors.Red);
        bitmap.GetPixel(1, 1).Should().Be(SKColors.White);
    }

    [Fact]
    public void Compose_ShouldExpandCanvas_WhenPopupExtendsBeyondBaseWindow()
    {
        var basePng = TestImages.CreatePng(40, 30, SKColors.White);
        var overlayPng = TestImages.CreatePng(20, 10, SKColors.Red);

        var result = _composer.Compose(
            basePng,
            BaseLeft,
            BaseTop,
            [new Model_WorkflowScreenshotPopupOverlay(overlayPng, BaseLeft + 30, BaseTop + 20)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.Width.Should().Be(50);
        bitmap.Height.Should().Be(30);
        bitmap.GetPixel(35, 25).Should().Be(SKColors.Red);
        bitmap.GetPixel(5, 5).Should().Be(SKColors.White);
        bitmap.GetPixel(45, 5).Should().Be(new SKColor(0, 0, 0, 0));
    }

    [Fact]
    public void Compose_ShouldDrawLaterOverlayOnTop_WhenOverlaysOverlap()
    {
        var basePng = TestImages.CreatePng(40, 40, SKColors.White);
        var red = TestImages.CreatePng(20, 20, SKColors.Red);
        var blue = TestImages.CreatePng(20, 20, SKColors.Blue);

        var result = _composer.Compose(
            basePng,
            BaseLeft,
            BaseTop,
            [
                new Model_WorkflowScreenshotPopupOverlay(red, BaseLeft + 5, BaseTop + 5),
                new Model_WorkflowScreenshotPopupOverlay(blue, BaseLeft + 10, BaseTop + 10),
            ]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.GetPixel(7, 7).Should().Be(SKColors.Red);
        bitmap.GetPixel(18, 18).Should().Be(SKColors.Blue);
    }

    [Fact]
    public void Compose_ShouldKeepBasePixelsUnderTransparentPopupCorners_WhenPopupHasRoundedEdges()
    {
        var basePng = TestImages.CreatePng(40, 40, SKColors.White);
        var overlayPng = TestImages.CreatePng(20, 20, SKColors.Transparent, canvas =>
        {
            using var paint = new SKPaint { Color = SKColors.Green, Style = SKPaintStyle.Fill };
            canvas.DrawRect(4, 4, 12, 12, paint);
        });

        var result = _composer.Compose(
            basePng,
            BaseLeft,
            BaseTop,
            [new Model_WorkflowScreenshotPopupOverlay(overlayPng, BaseLeft + 10, BaseTop + 10)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.GetPixel(10, 10).Should().Be(SKColors.White);
        bitmap.GetPixel(18, 18).Should().Be(SKColors.Green);
    }

    [Fact]
    public void Compose_ShouldRevealBaseUnderPrintWindowBlackCorners_WhenPopupHasRoundedCornerRadius()
    {
        var background = new SKColor(46, 46, 46);
        var basePng = TestImages.CreatePng(60, 60, SKColors.White);
        var overlayPng = TestImages.CreatePng(40, 40, SKColors.Black, canvas =>
        {
            using var paint = new SKPaint
            {
                Color = background,
                IsAntialias = true,
                Style = SKPaintStyle.Fill,
            };
            canvas.DrawRoundRect(new SKRect(0, 0, 40, 40), 8, 8, paint);
        });

        var result = _composer.Compose(
            basePng,
            BaseLeft,
            BaseTop,
            [new Model_WorkflowScreenshotPopupOverlay(overlayPng, BaseLeft + 10, BaseTop + 10, 8)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.GetPixel(10, 10).Should().Be(SKColors.White);
        bitmap.GetPixel(11, 11).Should().Be(SKColors.White);
        bitmap.GetPixel(30, 30).Should().Be(background);
    }

    [Fact]
    public void Compose_ShouldRevealHostThroughMeasuredBlackBand_WhileKeepingBodyAndBlackGlyphIntact()
    {
        var host = new SKColor(43, 43, 43);
        var surface = new SKColor(54, 54, 54);
        var basePng = TestImages.CreatePng(1380, 725, host);
        var popupPng = TestImages.CreatePng(120, 200, SKColors.Black, canvas =>
        {
            using var body = new SKPaint { Color = surface, Style = SKPaintStyle.Fill };
            canvas.DrawRect(0, 0, 110, 200, body);
            using var glyph = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill };
            canvas.DrawRect(20, 30, 6, 10, glyph);
        });

        var result = _composer.Compose(
            basePng,
            0,
            0,
            [new Model_WorkflowScreenshotPopupOverlay(popupPng, 270, 100, 0)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.Width.Should().Be(1380);
        bitmap.Height.Should().Be(725);
        for (var x = 380; x < 390; x++)
        {
            bitmap.GetPixel(x, 150).Should().Be(host, "the measured pure-black band must reveal the host at x={0}", x);
        }

        bitmap.GetPixel(300, 150).Should().Be(surface);
        bitmap.GetPixel(292, 132).Should().Be(new SKColor(0, 0, 0, 255));
        bitmap.GetPixel(100, 100).Should().Be(host);
        bitmap.GetPixel(1379, 724).Should().Be(host);
    }

    [Fact]
    public void Compose_ShouldTrimPureBlackMargin_OnEveryEdge_AndKeepContentExact()
    {
        var host = new SKColor(43, 43, 43);
        var surface = new SKColor(54, 54, 54);
        var basePng = TestImages.CreatePng(160, 140, host);
        var popupPng = TestImages.CreatePng(100, 80, SKColors.Black, canvas =>
        {
            using var body = new SKPaint { Color = surface, Style = SKPaintStyle.Fill };
            canvas.DrawRect(12, 10, 76, 60, body);
            using var glyph = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill };
            canvas.DrawRect(30, 20, 8, 12, glyph);
        });

        var result = _composer.Compose(
            basePng,
            0,
            0,
            [new Model_WorkflowScreenshotPopupOverlay(popupPng, 20, 20, 0)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.GetPixel(25, 25).Should().Be(host, "top-left margin");
        bitmap.GetPixel(70, 25).Should().Be(host, "top margin");
        bitmap.GetPixel(25, 60).Should().Be(host, "left margin");
        bitmap.GetPixel(115, 60).Should().Be(host, "right margin");
        bitmap.GetPixel(70, 95).Should().Be(host, "bottom margin");
        bitmap.GetPixel(80, 70).Should().Be(surface, "interior surface");
        bitmap.GetPixel(54, 46).Should().Be(new SKColor(0, 0, 0, 255), "pure-black glyph stays opaque");
    }

    [Fact]
    public void Compose_ShouldGiveRoundedCornersFractionalCoverage_WithoutPureBlackHalo()
    {
        var host = new SKColor(43, 43, 43);
        var surface = new SKColor(54, 54, 54);
        var basePng = TestImages.CreatePng(80, 80, host);
        var popupPng = TestImages.CreatePng(60, 60, SKColors.Black, canvas =>
        {
            using var paint = new SKPaint
            {
                Color = surface,
                IsAntialias = true,
                Style = SKPaintStyle.Fill,
            };
            canvas.DrawRoundRect(new SKRect(10, 10, 50, 50), 8, 8, paint);
        });

        var result = _composer.Compose(
            basePng,
            0,
            0,
            [new Model_WorkflowScreenshotPopupOverlay(popupPng, 0, 0, 8)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.GetPixel(30, 10).Should().Be(surface, "top edge of the content shape");
        bitmap.GetPixel(30, 30).Should().Be(surface, "interior of the content shape");
        bitmap.GetPixel(10, 10).Should().Be(host, "corner cut-out reveals the host");

        var fractional = 0;
        for (var y = 10; y < 50; y++)
        {
            for (var x = 10; x < 50; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                pixel.Red.Should().BeGreaterThan((byte)(host.Red / 2), "no pure-black halo at {0},{1}", x, y);
                pixel.Red.Should().Be(pixel.Green).And.Be(pixel.Blue);
                if (pixel.Red > host.Red && pixel.Red < surface.Red)
                {
                    fractional++;
                }
            }
        }

        fractional.Should().BeGreaterThan(0, "the rounded boundary carries fractional coverage");
    }

    [Fact]
    public void Compose_ShouldKeepContentIdenticalOverLightAndDarkHosts()
    {
        var surface = new SKColor(54, 54, 54);
        var lightHost = new SKColor(240, 240, 240);
        var darkHost = new SKColor(43, 43, 43);
        var popupPng = TestImages.CreatePng(60, 60, SKColors.Black, canvas =>
        {
            using var paint = new SKPaint { Color = surface, IsAntialias = true, Style = SKPaintStyle.Fill };
            canvas.DrawRoundRect(new SKRect(10, 10, 50, 50), 8, 8, paint);
            using var glyph = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill };
            canvas.DrawRect(25, 25, 10, 8, glyph);
        });

        var overLight = _composer.Compose(
            TestImages.CreatePng(80, 80, lightHost),
            0,
            0,
            [new Model_WorkflowScreenshotPopupOverlay(popupPng, 0, 0, 8)]);
        var overDark = _composer.Compose(
            TestImages.CreatePng(80, 80, darkHost),
            0,
            0,
            [new Model_WorkflowScreenshotPopupOverlay(popupPng, 0, 0, 8)]);

        using var light = SKBitmap.Decode(overLight);
        using var dark = SKBitmap.Decode(overDark);
        light.GetPixel(10, 10).Should().Be(lightHost);
        dark.GetPixel(10, 10).Should().Be(darkHost);
        light.GetPixel(30, 40).Should().Be(surface);
        dark.GetPixel(30, 40).Should().Be(surface);
        light.GetPixel(28, 28).Should().Be(new SKColor(0, 0, 0, 255));
        dark.GetPixel(28, 28).Should().Be(new SKColor(0, 0, 0, 255));

        var differsOnlyAtEdges = false;
        for (var y = 20; y < 40; y++)
        {
            for (var x = 20; x < 40; x++)
            {
                light.GetPixel(x, y).Should().Be(dark.GetPixel(x, y), "interior must not depend on the host at {0},{1}", x, y);
            }
        }

        for (var i = 10; i < 30; i++)
        {
            if (light.GetPixel(i, i) != dark.GetPixel(i, i))
            {
                differsOnlyAtEdges = true;
            }
        }

        differsOnlyAtEdges.Should().BeTrue("the rounded boundary blends with the host behind it");
    }

    [Fact]
    public void Compose_ShouldReturnTheBasePngUnchanged_WhenNoOverlayDecodes()
    {
        var basePng = TestImages.CreatePng(30, 20, new SKColor(43, 43, 43));

        _composer.Compose(basePng, 0, 0, []).Should().BeSameAs(basePng);
        _composer.Compose(basePng, 0, 0, [new Model_WorkflowScreenshotPopupOverlay([1, 2, 3], 0, 0, 0)])
            .Should().BeSameAs(basePng);
    }

    [Fact]
    public void Compose_ShouldLeaveEveryBasePixelOutsidePopupContentByteIdentical()
    {
        var basePng = TestImages.CreatePng(80, 60, new SKColor(10, 20, 30), canvas =>
        {
            using var block = new SKPaint { Color = new SKColor(200, 100, 50), Style = SKPaintStyle.Fill };
            canvas.DrawRect(5, 5, 30, 20, block);
            using var stripe = new SKPaint { Color = new SKColor(90, 180, 30), Style = SKPaintStyle.Fill };
            canvas.DrawRect(40, 0, 6, 60, stripe);
        });
        var popupPng = TestImages.CreatePng(20, 20, new SKColor(54, 54, 54));

        var result = _composer.Compose(
            basePng,
            0,
            0,
            [new Model_WorkflowScreenshotPopupOverlay(popupPng, 30, 20, 0)]);

        using var baseBitmap = SKBitmap.Decode(basePng);
        using var composed = SKBitmap.Decode(result);
        var compared = 0;
        for (var y = 0; y < baseBitmap.Height; y++)
        {
            for (var x = 0; x < baseBitmap.Width; x++)
            {
                if (x >= 30 && x < 50 && y >= 20 && y < 40)
                {
                    continue;
                }

                composed.GetPixel(x, y).Should().Be(baseBitmap.GetPixel(x, y), "base pixel {0},{1}", x, y);
                compared++;
            }
        }

        compared.Should().Be(baseBitmap.Width * baseBitmap.Height - 400);
    }

    [Fact]
    public void Compose_ShouldPlacePopupAtScreenOffset_WhenScreenOriginsAreNegative()
    {
        var host = new SKColor(43, 43, 43);
        var surface = new SKColor(54, 54, 54);
        var basePng = TestImages.CreatePng(60, 40, host);
        var popupPng = CreatePopupPng(40, 30, 6, 8, surface);

        var result = _composer.Compose(
            basePng,
            -500,
            -300,
            [new Model_WorkflowScreenshotPopupOverlay(popupPng, -520, -310, 8)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.Width.Should().Be(80);
        bitmap.Height.Should().Be(50);
        bitmap.GetPixel(20, 15).Should().Be(surface, "popup content placed at the difference of screen coordinates");
        bitmap.GetPixel(2, 2).Should().Be(new SKColor(0, 0, 0, 0), "outside both captures stays transparent");
        bitmap.GetPixel(40, 30).Should().Be(host, "base pixel at its screen offset is unchanged");
    }

    [Fact]
    public void Compose_ShouldClipAtBaseEdge_AndExpandCanvasWithTransparentOuterArea()
    {
        var host = new SKColor(43, 43, 43);
        var surface = new SKColor(54, 54, 54);
        var basePng = TestImages.CreatePng(40, 30, host);
        var popupPng = CreatePopupPng(60, 50, 8, 8, surface);

        var result = _composer.Compose(
            basePng,
            0,
            0,
            [new Model_WorkflowScreenshotPopupOverlay(popupPng, 20, 10, 8)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.Width.Should().Be(80);
        bitmap.Height.Should().Be(60);
        bitmap.GetPixel(25, 15).Should().Be(host, "popup margin over the base reveals the base");
        bitmap.GetPixel(38, 28).Should().Be(surface, "popup content inside the base area");
        bitmap.GetPixel(60, 40).Should().Be(surface, "popup content in the expanded area");
        bitmap.GetPixel(25, 55).Should().Be(new SKColor(0, 0, 0, 0), "expanded area outside base and content is transparent");
        bitmap.GetPixel(2, 2).Should().Be(host, "base outside the popup is unchanged");
    }

    [Theory]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2.0)]
    public void Compose_ShouldHoldDpiScaledCaptures_WithScaledCornerRadius(double scale)
    {
        var host = new SKColor(43, 43, 43);
        var surface = new SKColor(54, 54, 54);
        var width = (int)Math.Round(80 * scale);
        var height = (int)Math.Round(60 * scale);
        var margin = (int)Math.Round(8 * scale);
        var radius = (float)(8 * scale);
        var basePng = TestImages.CreatePng(400, 300, host);
        var popupPng = CreatePopupPng(width, height, margin, radius, surface);

        var result = _composer.Compose(
            basePng,
            0,
            0,
            [new Model_WorkflowScreenshotPopupOverlay(popupPng, 10, 10, radius)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.GetPixel(10 + margin, 10 + margin).Should().Be(host, "corner cut-out reveals the host at scale {0}", scale);
        bitmap.GetPixel(10 + (width / 2), 10 + (height / 2)).Should().Be(surface);
        bitmap.GetPixel(10 + width + 5, 10 + height + 5).Should().Be(host);

        var fractional = 0;
        for (var y = 10 + margin; y < 10 + height - margin; y++)
        {
            for (var x = 10 + margin; x < 10 + width - margin; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                pixel.Red.Should().BeGreaterThan((byte)(host.Red / 2), "no pure-black halo at {0},{1} for scale {2}", x, y, scale);
                if (pixel.Red > host.Red && pixel.Red < surface.Red)
                {
                    fractional++;
                }
            }
        }

        fractional.Should().BeGreaterThan(0, "scaled rounded corners carry fractional coverage");
    }

    [Fact]
    public void Compose_ShouldDrawStackedOverlays_InEnumerationOrder()
    {
        var white = new SKColor(255, 255, 255);
        var basePng = TestImages.CreatePng(80, 80, white);
        var red = TestImages.CreatePng(30, 30, SKColors.Red);
        var blue = TestImages.CreatePng(30, 30, SKColors.Blue);
        var green = TestImages.CreatePng(30, 30, SKColors.Green);

        var result = _composer.Compose(
            basePng,
            0,
            0,
            [
                new Model_WorkflowScreenshotPopupOverlay(red, 10, 10, 0),
                new Model_WorkflowScreenshotPopupOverlay(blue, 20, 20, 0),
                new Model_WorkflowScreenshotPopupOverlay(green, 30, 30, 0),
            ]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.GetPixel(12, 12).Should().Be(SKColors.Red);
        bitmap.GetPixel(25, 25).Should().Be(SKColors.Blue);
        bitmap.GetPixel(50, 50).Should().Be(SKColors.Green);
        bitmap.GetPixel(70, 10).Should().Be(white);
    }

    [Theory]
    [InlineData("dark", 43, 54, 48, 40, 50)]
    [InlineData("light", 240, 250, 252, 248, 246)]
    public void Compose_ShouldCompositeSimultaneousPopupKinds_InBothThemes(
        string theme,
        byte hostLevel,
        byte comboLevel,
        byte flyoutLevel,
        byte menuFlyoutLevel,
        byte contextMenuLevel)
    {
        var host = new SKColor(hostLevel, hostLevel, hostLevel);
        var basePng = TestImages.CreatePng(400, 300, host);
        var combo = CreatePopupPng(120, 90, 10, 8, new SKColor(comboLevel, comboLevel, comboLevel));
        var flyout = CreatePopupPng(100, 80, 12, 8, new SKColor(flyoutLevel, flyoutLevel, flyoutLevel));
        var menuFlyout = CreatePopupPng(90, 120, 8, 8, new SKColor(menuFlyoutLevel, menuFlyoutLevel, menuFlyoutLevel));
        var contextMenu = CreatePopupPng(80, 100, 6, 6, new SKColor(contextMenuLevel, contextMenuLevel, contextMenuLevel));

        var result = _composer.Compose(
            basePng,
            0,
            0,
            [
                new Model_WorkflowScreenshotPopupOverlay(combo, 20, 20, 8),
                new Model_WorkflowScreenshotPopupOverlay(flyout, 100, 60, 8),
                new Model_WorkflowScreenshotPopupOverlay(menuFlyout, 200, 40, 8),
                new Model_WorkflowScreenshotPopupOverlay(contextMenu, 260, 120, 6),
            ]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.GetPixel(20 + 10 + 20, 20 + 10 + 20).Should().Be(new SKColor(comboLevel, comboLevel, comboLevel), theme);
        bitmap.GetPixel(100 + 12 + 20, 60 + 12 + 20).Should().Be(new SKColor(flyoutLevel, flyoutLevel, flyoutLevel), theme);
        bitmap.GetPixel(200 + 8 + 20, 40 + 8 + 20).Should().Be(new SKColor(menuFlyoutLevel, menuFlyoutLevel, menuFlyoutLevel), theme);
        bitmap.GetPixel(260 + 6 + 20, 120 + 6 + 20).Should().Be(new SKColor(contextMenuLevel, contextMenuLevel, contextMenuLevel), theme);

        bitmap.GetPixel(80, 23).Should().Be(host, "combo margin over host " + theme);
        bitmap.GetPixel(195, 135).Should().Be(host, "flyout margin over host " + theme);
        bitmap.GetPixel(245, 43).Should().Be(host, "menu flyout margin over host " + theme);
        bitmap.GetPixel(336, 170).Should().Be(host, "context menu margin over host " + theme);

        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                bitmap.GetPixel(x, y).Red.Should().BeGreaterThan((byte)0, "no pure-black halo at {0},{1} in {2}", x, y, theme);
            }
        }
    }

    [Fact]
    public void Compose_ShouldKeepSquareCorners_AndClampARadiusLargerThanHalfTheShape()
    {
        var host = new SKColor(43, 43, 43);
        var surface = new SKColor(54, 54, 54);
        var basePng = TestImages.CreatePng(120, 120, host);
        var square = TestImages.CreatePng(20, 20, surface);
        var round = CreatePopupPng(40, 40, 10, 10, surface);

        var result = _composer.Compose(
            basePng,
            0,
            0,
            [
                new Model_WorkflowScreenshotPopupOverlay(square, 10, 10, 0),
                new Model_WorkflowScreenshotPopupOverlay(round, 60, 20, 50),
            ]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.GetPixel(10, 10).Should().Be(surface, "square corners stay opaque");
        bitmap.GetPixel(29, 29).Should().Be(surface);
        bitmap.GetPixel(60 + 10, 20 + 10).Should().Be(host, "clamped radius keeps the corner cut-out");
        bitmap.GetPixel(80, 40).Should().Be(surface, "centre of a fully rounded shape is opaque");
    }

    [Fact]
    public void Compose_ShouldKeepPixelEvidence_ForHostVisibilityRoundedCornersAndIntactNearBlackInteriors()
    {
        var host = new SKColor(43, 43, 43);
        var surface = new SKColor(54, 54, 54);
        var inner = new SKColor(40, 40, 40);
        var basePng = TestImages.CreatePng(120, 120, host);
        var popupPng = TestImages.CreatePng(80, 70, SKColors.Black, canvas =>
        {
            using var body = new SKPaint { Color = surface, IsAntialias = true, Style = SKPaintStyle.Fill };
            canvas.DrawRoundRect(new SKRect(10, 8, 70, 62), 8, 8, body);
            using var panel = new SKPaint { Color = inner, Style = SKPaintStyle.Fill };
            canvas.DrawRect(28, 22, 24, 20, panel);
            using var glyph = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill };
            canvas.DrawRect(32, 28, 10, 6, glyph);
        });

        var result = _composer.Compose(
            basePng,
            0,
            0,
            [new Model_WorkflowScreenshotPopupOverlay(popupPng, 20, 20, 8)]);

        using var bitmap = SKBitmap.Decode(result);

        for (var x = 21; x < 99; x++)
        {
            bitmap.GetPixel(x, 23).Should().Be(host, "top margin reveals the host at x={0}", x);
            bitmap.GetPixel(x, 86).Should().Be(host, "bottom margin reveals the host at x={0}", x);
        }

        for (var y = 30; y < 80; y++)
        {
            bitmap.GetPixel(23, y).Should().Be(host, "left margin reveals the host at y={0}", y);
            bitmap.GetPixel(96, y).Should().Be(host, "right margin reveals the host at y={0}", y);
        }

        bitmap.GetPixel(30, 28).Should().Be(host, "top-left corner cut-out");
        bitmap.GetPixel(89, 28).Should().Be(host, "top-right corner cut-out");
        bitmap.GetPixel(30, 81).Should().Be(host, "bottom-left corner cut-out");
        bitmap.GetPixel(89, 81).Should().Be(host, "bottom-right corner cut-out");

        var fractional = 0;
        for (var y = 28; y < 82; y++)
        {
            for (var x = 30; x < 90; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.Red > host.Red && pixel.Red < surface.Red)
                {
                    fractional++;
                }
            }
        }

        fractional.Should().BeGreaterThan(0, "rounded corners carry fractional coverage");

        bitmap.GetPixel(40, 60).Should().Be(surface, "rgb(54,54,54) surface stays exact");
        bitmap.GetPixel(50, 44).Should().Be(inner, "near-black rgb(40,40,40) panel stays exact");
        bitmap.GetPixel(56, 50).Should().Be(new SKColor(0, 0, 0, 255), "pure-black glyph stays opaque");
    }

    [Fact]
    public void Compose_ShouldBlendRealAlphaPopups_WithFractionalCornerCoverage()
    {
        var basePng = TestImages.CreatePng(60, 60, SKColors.White);
        var popupPng = TestImages.CreatePng(40, 40, SKColors.Transparent, canvas =>
        {
            using var paint = new SKPaint { Color = SKColors.Green, IsAntialias = true, Style = SKPaintStyle.Fill };
            canvas.DrawRoundRect(new SKRect(0, 0, 40, 40), 8, 8, paint);
        });

        var result = _composer.Compose(
            basePng,
            0,
            0,
            [new Model_WorkflowScreenshotPopupOverlay(popupPng, 10, 10, 8)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.GetPixel(10, 10).Should().Be(SKColors.White, "corner cut-out reveals the base");
        bitmap.GetPixel(30, 30).Should().Be(SKColors.Green, "interior keeps the captured content");
        var fractional = 0;
        for (var y = 10; y < 50; y++)
        {
            for (var x = 10; x < 50; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.Red > 0 && pixel.Red < 250)
                {
                    fractional++;
                }
            }
        }

        fractional.Should().BeGreaterThan(0, "a real-alpha rounded popup blends at its corners");
    }

    private static byte[] CreatePopupPng(int width, int height, int margin, float radius, SKColor surface)
    {
        return TestImages.CreatePng(width, height, SKColors.Black, canvas =>
        {
            using var paint = new SKPaint { Color = surface, IsAntialias = true, Style = SKPaintStyle.Fill };
            var content = new SKRect(margin, margin, width - margin, height - margin);
            if (radius > 0)
            {
                canvas.DrawRoundRect(content, radius, radius, paint);
            }
            else
            {
                canvas.DrawRect(content, paint);
            }
        });
    }
}
