using System.Globalization;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using SkiaSharp;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

public sealed record Model_WorkflowScreenshotRenderResult(
    IReadOnlyList<string> RenderedFiles,
    IReadOnlyList<string> Warnings);

public interface IService_WorkflowScreenshotRenderer
{
    Model_WorkflowScreenshotRenderResult Render(
        string rawDirectory,
        string annotatedDirectory,
        Model_WorkflowScreenshotAnnotationSpec spec,
        string? onlySourceFileName = null);

    void RenderImage(
        string rawImagePath,
        string outputImagePath,
        Model_WorkflowScreenshotImageAnnotation annotation);
}

/// <summary>
/// Deterministic SkiaSharp renderer for the agent-authored annotation spec.
/// </summary>
public sealed class Service_WorkflowScreenshotAnnotationRenderer : IService_WorkflowScreenshotRenderer
{
    private static readonly SKColor Accent = new(0x4F, 0xA8, 0xFF);
    private static readonly SKColor Warn = new(0xFF, 0xB9, 0x00);
    private static readonly SKColor Good = new(0x4C, 0xC3, 0x8A);
    private static readonly SKColor Ink = new(0x12, 0x16, 0x1C);
    private static readonly SKColor Panel = new(0x20, 0x25, 0x2C);
    private static readonly SKColor White = new(0xF5, 0xF7, 0xFA);
    private static readonly SKColor MutedText = new(0xB8, 0xC0, 0xCC);
    private static readonly SKColor Black = new(0, 0, 0);

    private static readonly SKTypeface s_boldTypeface =
        SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold) ?? SKTypeface.Default;

    private static readonly SKTypeface s_regularTypeface =
        SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Normal) ?? SKTypeface.Default;

    private static readonly SKSamplingOptions s_linearSampling =
        new(SKFilterMode.Linear, SKMipmapMode.Linear);

    private static readonly SKSamplingOptions s_nearestSampling =
        new(SKFilterMode.Nearest, SKMipmapMode.None);

    public Model_WorkflowScreenshotRenderResult Render(
        string rawDirectory,
        string annotatedDirectory,
        Model_WorkflowScreenshotAnnotationSpec spec,
        string? onlySourceFileName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(annotatedDirectory);
        ArgumentNullException.ThrowIfNull(spec);

        var images = spec.Images ?? [];
        if (images.Count == 0)
        {
            Directory.CreateDirectory(annotatedDirectory);
            return new Model_WorkflowScreenshotRenderResult(
                [],
                ["The annotation spec contains no images."]);
        }

        foreach (var image in images)
        {
            if (image is null || string.IsNullOrWhiteSpace(image.Source))
            {
                continue;
            }

            var sourceFileName = image.Source.Trim();
            if (!string.IsNullOrWhiteSpace(onlySourceFileName)
                && !string.Equals(sourceFileName, onlySourceFileName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (sourceFileName.IndexOfAny(['/', '\\']) < 0)
            {
                var rawPath = Path.Combine(rawDirectory, sourceFileName);
                if (!File.Exists(rawPath))
                {
                    throw new FileNotFoundException($"Raw screenshot was not found: {rawPath}", rawPath);
                }
            }
        }

        var preflight = Service_WorkflowScreenshotAnnotationPreflight.Validate(rawDirectory, spec, onlySourceFileName);
        if (!preflight.IsValid)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, preflight.Errors));
        }

        var stagingDirectory = Path.Combine(
            Path.GetTempPath(),
            "mtm-workflow-shots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stagingDirectory);
        var rendered = new List<string>();
        var staged = new List<(string StagedPath, string OutputPath)>();

        try
        {
            var matchedRequestedImage = string.IsNullOrWhiteSpace(onlySourceFileName);
            foreach (var image in images)
            {
                if (image is null || string.IsNullOrWhiteSpace(image.Source))
                {
                    continue;
                }

                var sourceFileName = image.Source.Trim();
                if (!string.IsNullOrWhiteSpace(onlySourceFileName)
                    && !string.Equals(sourceFileName, onlySourceFileName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                matchedRequestedImage = true;
                var rawPath = Path.Combine(rawDirectory, sourceFileName);
                var outputFileName = string.IsNullOrWhiteSpace(image.Output)
                    ? sourceFileName
                    : image.Output.Trim();
                var outputPath = Path.Combine(annotatedDirectory, outputFileName);
                var stagedPath = Path.Combine(stagingDirectory, outputFileName);
                RenderImageCore(rawPath, stagedPath, image);
                staged.Add((stagedPath, outputPath));
            }

            if (!matchedRequestedImage)
            {
                throw new InvalidOperationException($"No annotation spec entry matched source '{onlySourceFileName}'.");
            }

            Directory.CreateDirectory(annotatedDirectory);
            foreach (var item in staged)
            {
                var outputDirectory = Path.GetDirectoryName(item.OutputPath);
                if (!string.IsNullOrEmpty(outputDirectory))
                {
                    Directory.CreateDirectory(outputDirectory);
                }

                File.Move(item.StagedPath, item.OutputPath, overwrite: true);
                rendered.Add(item.OutputPath);
            }
        }
        finally
        {
            try
            {
                if (Directory.Exists(stagingDirectory))
                {
                    Directory.Delete(stagingDirectory, recursive: true);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Best-effort cleanup of the temporary staging folder.
            }
        }

        return new Model_WorkflowScreenshotRenderResult(rendered, []);
    }

    public void RenderImage(
        string rawImagePath,
        string outputImagePath,
        Model_WorkflowScreenshotImageAnnotation annotation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawImagePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputImagePath);
        ArgumentNullException.ThrowIfNull(annotation);

        if (!File.Exists(rawImagePath))
        {
            throw new FileNotFoundException($"Raw screenshot was not found: {rawImagePath}", rawImagePath);
        }

        Service_WorkflowScreenshotAnnotationPreflight.EnsureValidImage(
            rawImagePath,
            annotation.Source ?? Path.GetFileName(rawImagePath),
            annotation);
        RenderImageCore(rawImagePath, outputImagePath, annotation);
    }

    private void RenderImageCore(
        string rawImagePath,
        string outputImagePath,
        Model_WorkflowScreenshotImageAnnotation annotation)
    {
        using var sourceBitmap = Helper_WorkflowScreenshotBitmap.Load(rawImagePath);
        using var sourceImage = SKImage.FromBitmap(sourceBitmap);

        using var sanitizedBitmap = new SKBitmap(new SKImageInfo(
            sourceBitmap.Width,
            sourceBitmap.Height,
            SKColorType.Bgra8888,
            SKAlphaType.Premul));
        using (var sanitizedCanvas = new SKCanvas(sanitizedBitmap))
        {
            sanitizedCanvas.Clear(Black);
            sanitizedCanvas.DrawImage(sourceImage, 0, 0, s_linearSampling, null);
            DrawRedactions(
                sanitizedCanvas,
                sourceImage,
                annotation,
                0f,
                0f,
                sourceBitmap.Width,
                sourceBitmap.Height,
                0);
            sanitizedCanvas.Flush();
        }

        using var sanitizedImage = SKImage.FromBitmap(sanitizedBitmap);

        var hasTitleBar = annotation.TitleBar is not null
            && !string.IsNullOrWhiteSpace(annotation.TitleBar.Text);
        var titleBarHeight = hasTitleBar
            ? Math.Clamp(annotation.TitleBar!.Height <= 0 ? 64 : annotation.TitleBar.Height, 32, 200)
            : 0;

        Model_WorkflowScreenshotRect? crop = null;
        if (annotation.Crop is { } requestedCrop)
        {
            if (!requestedCrop.IsValid
                || requestedCrop.X < 0
                || requestedCrop.Y < 0
                || requestedCrop.Right > sourceBitmap.Width + 0.5f
                || requestedCrop.Bottom > sourceBitmap.Height + 0.5f)
            {
                throw new InvalidOperationException(
                    $"Image '{annotation.Source}': crop {FormatRect(requestedCrop)} is outside the {sourceBitmap.Width}x{sourceBitmap.Height} raw image.");
            }

            crop = requestedCrop;
        }

        var contentWidth = (int)MathF.Round(crop?.Width ?? sourceBitmap.Width);
        var contentHeight = (int)MathF.Round(crop?.Height ?? sourceBitmap.Height);
        var canvasWidth = contentWidth;
        var canvasHeight = contentHeight + titleBarHeight;

        using var resultBitmap = new SKBitmap(new SKImageInfo(
            canvasWidth,
            canvasHeight,
            SKColorType.Bgra8888,
            SKAlphaType.Premul));
        using var canvas = new SKCanvas(resultBitmap);
        canvas.Clear(Black);

        var sourceRect = crop is { } c
            ? SKRect.Create(c.X, c.Y, c.Width, c.Height)
            : SKRect.Create(0, 0, sourceBitmap.Width, sourceBitmap.Height);
        canvas.DrawImage(
            sanitizedImage,
            sourceRect,
            SKRect.Create(0, titleBarHeight, contentWidth, contentHeight),
            s_linearSampling,
            null);

        var dx = crop is { } cropValue ? -cropValue.X : 0f;
        var dy = titleBarHeight + (crop is { } cropValue2 ? -cropValue2.Y : 0f);

        DrawHighlights(canvas, annotation, dx, dy);
        DrawZooms(canvas, sanitizedImage, annotation, dx, dy);
        DrawArrows(canvas, annotation, dx, dy);
        DrawCallouts(canvas, annotation, dx, dy);
        DrawCaptions(canvas, annotation, dx, dy, canvasWidth, canvasHeight, titleBarHeight);
        DrawRedactions(canvas, sanitizedImage, annotation, dx, dy, canvasWidth, canvasHeight, titleBarHeight);

        if (hasTitleBar)
        {
            DrawTitleBar(canvas, annotation.TitleBar!, canvasWidth, titleBarHeight);
        }

        canvas.Flush();

        var outputDirectory = Path.GetDirectoryName(outputImagePath);
        if (!string.IsNullOrEmpty(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }

        using var resultImage = SKImage.FromBitmap(resultBitmap);
        using var data = resultImage.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.Create(outputImagePath);
        data.SaveTo(stream);
    }

    private static void DrawRedactions(
        SKCanvas canvas,
        SKImage sourceImage,
        Model_WorkflowScreenshotImageAnnotation annotation,
        float dx,
        float dy,
        int canvasWidth,
        int canvasHeight,
        int titleBarHeight)
    {
        foreach (var redaction in annotation.Redactions ?? [])
        {
            ValidateRect(annotation.Source, redaction.Box, "redactions[].box");
            var rect = OffsetAndClamp(redaction.Box, dx, dy, canvasWidth, canvasHeight, titleBarHeight);
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                continue;
            }

            var mode = (redaction.Mode ?? "pixelate").Trim().ToLowerInvariant();
            if (mode == "solid")
            {
                using var solidPaint = new SKPaint
                {
                    Color = ParseColor(redaction.Color, Panel),
                    Style = SKPaintStyle.Fill,
                };
                canvas.DrawRect(rect, solidPaint);
                continue;
            }

            var isBlur = mode == "blur";
            var blockSize = redaction.BlockSize > 0
                ? Math.Clamp(redaction.BlockSize, 2, 64)
                : (isBlur ? 8 : 12);
            var columns = Math.Max(1, (int)MathF.Ceiling(rect.Width / blockSize));
            var rows = Math.Max(1, (int)MathF.Ceiling(rect.Height / blockSize));

            // Map the output-space redaction rectangle back to raw-image coordinates.
            var rawLeft = rect.Left - dx;
            var rawTop = rect.Top - dy;
            var rawRect = SKRect.Create(rawLeft, rawTop, rect.Width, rect.Height);

            using var smallBitmap = new SKBitmap(new SKImageInfo(
                columns,
                rows,
                SKColorType.Bgra8888,
                SKAlphaType.Premul));
            using (var smallCanvas = new SKCanvas(smallBitmap))
            {
                smallCanvas.DrawImage(
                    sourceImage,
                    rawRect,
                    SKRect.Create(0, 0, columns, rows),
                    s_linearSampling,
                    null);
            }

            using var smallImage = SKImage.FromBitmap(smallBitmap);
            canvas.DrawImage(
                smallImage,
                SKRect.Create(0, 0, columns, rows),
                rect,
                isBlur ? s_linearSampling : s_nearestSampling,
                null);
        }
    }

    private static void DrawHighlights(
        SKCanvas canvas,
        Model_WorkflowScreenshotImageAnnotation annotation,
        float dx,
        float dy)
    {
        foreach (var highlight in annotation.Highlights ?? [])
        {
            ValidateRect(annotation.Source, highlight.Box, "highlights[].box");
            var box = highlight.Box.Offset(dx, dy);
            var color = ParseColor(highlight.Color, Accent);
            var radius = Math.Max(0, highlight.CornerRadius);

            if (highlight.FillOpacity > 0)
            {
                using var fillPaint = new SKPaint
                {
                    Color = color.WithAlpha(ToAlpha(highlight.FillOpacity)),
                    Style = SKPaintStyle.Fill,
                    IsAntialias = true,
                };
                canvas.DrawRoundRect(SkRect(box), radius, radius, fillPaint);
            }

            if (highlight.StrokeWidth > 0)
            {
                using var strokePaint = new SKPaint
                {
                    Color = color,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = highlight.StrokeWidth,
                    IsAntialias = true,
                };
                canvas.DrawRoundRect(SkRect(box), radius, radius, strokePaint);
            }
        }
    }

    private static void DrawZooms(
        SKCanvas canvas,
        SKImage sourceImage,
        Model_WorkflowScreenshotImageAnnotation annotation,
        float dx,
        float dy)
    {
        foreach (var zoom in annotation.Zooms ?? [])
        {
            ValidateRect(annotation.Source, zoom.Source, "zooms[].source");
            ValidateRect(annotation.Source, zoom.Target, "zooms[].target");
            var color = ParseColor(zoom.Color, Accent);
            var sourceCenter = new Model_WorkflowScreenshotPoint(zoom.Source.X + zoom.Source.Width / 2f, zoom.Source.Y + zoom.Source.Height / 2f);
            var targetCenter = new Model_WorkflowScreenshotPoint(zoom.Target.X + zoom.Target.Width / 2f, zoom.Target.Y + zoom.Target.Height / 2f);

            if (zoom.Connector)
            {
                using var connectorPaint = new SKPaint
                {
                    Color = color.WithAlpha(160),
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = 2,
                    IsAntialias = true,
                };
                canvas.DrawLine(
                    sourceCenter.Offset(dx, dy).X,
                    sourceCenter.Offset(dx, dy).Y,
                    targetCenter.Offset(dx, dy).X,
                    targetCenter.Offset(dx, dy).Y,
                    connectorPaint);
            }

            var targetRect = SkRect(zoom.Target.Offset(dx, dy));
            canvas.DrawImage(
                sourceImage,
                SkRect(zoom.Source),
                targetRect,
                s_linearSampling,
                null);

            using var borderPaint = new SKPaint
            {
                Color = color,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = Math.Max(1, zoom.BorderWidth),
                IsAntialias = true,
            };
            canvas.DrawRect(targetRect, borderPaint);

            if (!string.IsNullOrWhiteSpace(zoom.Label))
            {
                const float labelSize = 15f;
                var width = MeasureText(zoom.Label!, labelSize, bold: true);
                var chipX = Math.Clamp(targetRect.Left + 6, 2, Math.Max(2, targetRect.Right - width - 26));
                var chipY = Math.Clamp(targetRect.Top + 6, 2, Math.Max(2, targetRect.Bottom - labelSize - 16));
                DrawChip(canvas, zoom.Label!, chipX, chipY, labelSize, Panel.WithAlpha(235), White, color);
            }
        }
    }

    private static void DrawArrows(
        SKCanvas canvas,
        Model_WorkflowScreenshotImageAnnotation annotation,
        float dx,
        float dy)
    {
        foreach (var arrow in annotation.Arrows ?? [])
        {
            var from = arrow.From.Offset(dx, dy);
            var to = arrow.To.Offset(dx, dy);
            var vx = to.X - from.X;
            var vy = to.Y - from.Y;
            var length = MathF.Sqrt(vx * vx + vy * vy);
            if (length < 1f)
            {
                continue;
            }

            var color = ParseColor(arrow.Color, Accent);
            var ux = vx / length;
            var uy = vy / length;
            var headLength = MathF.Min(Math.Max(arrow.HeadLength, 4), length);
            var headWidth = Math.Max(arrow.HeadWidth, 2);
            var baseX = to.X - ux * headLength;
            var baseY = to.Y - uy * headLength;
            var perpendicularX = -uy;
            var perpendicularY = ux;

            using var strokePaint = new SKPaint
            {
                Color = color,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = Math.Max(1, arrow.StrokeWidth),
                StrokeCap = SKStrokeCap.Round,
                IsAntialias = true,
            };
            canvas.DrawLine(from.X, from.Y, baseX, baseY, strokePaint);

            using var headPath = new SKPath();
            headPath.MoveTo(to.X, to.Y);
            headPath.LineTo(baseX + perpendicularX * headWidth / 2f, baseY + perpendicularY * headWidth / 2f);
            headPath.LineTo(baseX - perpendicularX * headWidth / 2f, baseY - perpendicularY * headWidth / 2f);
            headPath.Close();
            using var headPaint = new SKPaint
            {
                Color = color,
                Style = SKPaintStyle.Fill,
                IsAntialias = true,
            };
            canvas.DrawPath(headPath, headPaint);

            if (!string.IsNullOrWhiteSpace(arrow.Label))
            {
                const float labelSize = 15f;
                var width = MeasureText(arrow.Label!, labelSize, bold: true);
                var labelX = arrow.LabelPosition is { } labelPosition
                    ? labelPosition.Offset(dx, dy).X - width / 2f - 10
                    : (from.X + to.X) / 2f + 8;
                var labelY = arrow.LabelPosition is { } position2
                    ? position2.Offset(dx, dy).Y - labelSize
                    : (from.Y + to.Y) / 2f - labelSize - 6;
                DrawChip(canvas, arrow.Label!, labelX, labelY, labelSize, Panel.WithAlpha(235), White, color);
            }
        }
    }

    private static void DrawCallouts(
        SKCanvas canvas,
        Model_WorkflowScreenshotImageAnnotation annotation,
        float dx,
        float dy)
    {
        foreach (var callout in annotation.Callouts ?? [])
        {
            ValidateRect(annotation.Source, callout.Box, "callouts[].box");
            var rect = SkRect(callout.Box.Offset(dx, dy));
            var color = ParseColor(callout.Color, Accent);
            var radius = Math.Max(0, callout.CornerRadius);

            using var fillPaint = new SKPaint
            {
                Color = color.WithAlpha(34),
                Style = SKPaintStyle.Fill,
                IsAntialias = true,
            };
            canvas.DrawRoundRect(rect, radius, radius, fillPaint);

            using var strokePaint = new SKPaint
            {
                Color = color,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 3,
                IsAntialias = true,
            };
            canvas.DrawRoundRect(rect, radius, radius, strokePaint);

            const float badgeSize = 30f;
            float badgeX;
            float badgeY;
            if (callout.Badge is { } customBadge)
            {
                var offset = customBadge.Offset(dx, dy);
                badgeX = offset.X;
                badgeY = offset.Y;
            }
            else if (callout.Box.X >= 40)
            {
                badgeX = callout.Box.X - 34;
                badgeY = callout.Box.Y + callout.Box.Height / 2f - badgeSize / 2f;
            }
            else
            {
                badgeX = Math.Max(callout.Box.X - 12, 2);
                badgeY = Math.Max(callout.Box.Y - 12, 2);
            }

            if (callout.Badge is null)
            {
                badgeX += dx;
                badgeY += dy;
            }

            DrawBadge(canvas, badgeX, badgeY, badgeSize, callout.Number, color);
        }
    }

    private static void DrawCaptions(
        SKCanvas canvas,
        Model_WorkflowScreenshotImageAnnotation annotation,
        float dx,
        float dy,
        int canvasWidth,
        int canvasHeight,
        int titleBarHeight)
    {
        const float fontSize = Helper_WorkflowScreenshotAnnotationLayout.CaptionFontSize;
        const float paddingHorizontal = Helper_WorkflowScreenshotAnnotationLayout.CaptionPaddingHorizontal;
        const float paddingVertical = Helper_WorkflowScreenshotAnnotationLayout.CaptionPaddingVertical;
        const float lineHeight = Helper_WorkflowScreenshotAnnotationLayout.CaptionLineHeight;

        foreach (var caption in annotation.Captions ?? [])
        {
            if (string.IsNullOrWhiteSpace(caption.Text))
            {
                continue;
            }

            var lines = caption.Text.Replace("\r\n", "\n").Split('\n');
            var panelSize = Helper_WorkflowScreenshotAnnotationLayout.MeasureCaptionPanel(caption.Text);
            var panelWidth = panelSize.Width;
            var panelHeight = panelSize.Height;

            float x;
            float y;
            if (caption.Position is { } position)
            {
                var offset = position.Offset(dx, dy);
                x = offset.X;
                y = offset.Y;
            }
            else
            {
                const float margin = 12f;
                var anchor = (caption.Anchor ?? "bottom-left").Trim().ToLowerInvariant();
                x = anchor.EndsWith("-right", StringComparison.Ordinal)
                    ? canvasWidth - panelWidth - margin
                    : margin;
                y = anchor.StartsWith("top", StringComparison.Ordinal)
                    ? titleBarHeight + margin
                    : canvasHeight - panelHeight - margin;
            }

            var background = ParseColor(caption.Background, Panel);
            var border = ParseColor(caption.Color, Accent);
            var rect = SKRect.Create(x, y, panelWidth, panelHeight);

            using (var backgroundPaint = new SKPaint
            {
                Color = background.WithAlpha(235),
                Style = SKPaintStyle.Fill,
                IsAntialias = true,
            })
            {
                canvas.DrawRoundRect(rect, 8, 8, backgroundPaint);
            }

            using (var borderPaint = new SKPaint
            {
                Color = border,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 2,
                IsAntialias = true,
            })
            {
                canvas.DrawRoundRect(rect, 8, 8, borderPaint);
            }

            using var textPaint = new SKPaint
            {
                Color = White,
                IsAntialias = true,
            };
            using var font = new SKFont(s_boldTypeface, fontSize);
            for (var i = 0; i < lines.Length; i++)
            {
                canvas.DrawText(
                    lines[i],
                    x + paddingHorizontal,
                    y + paddingVertical + fontSize * 0.82f + i * lineHeight,
                    font,
                    textPaint);
            }
        }
    }

    private static void DrawTitleBar(
        SKCanvas canvas,
        Model_WorkflowScreenshotTitleBar titleBar,
        int width,
        int height)
    {
        using var backgroundPaint = new SKPaint { Color = Panel, Style = SKPaintStyle.Fill };
        canvas.DrawRect(0, 0, width, height, backgroundPaint);

        var accent = ParseColor(titleBar.Accent, Accent);
        using var accentPaint = new SKPaint { Color = accent, Style = SKPaintStyle.Fill };
        canvas.DrawRect(0, 0, 6, height, accentPaint);
        canvas.DrawRect(0, height - 2, width, 2, accentPaint);

        var hasSubtitle = !string.IsNullOrWhiteSpace(titleBar.Subtitle);
        var titleSize = MathF.Min(22f, height * 0.4f);
        using var titleFont = new SKFont(s_boldTypeface, titleSize);
        using var titlePaint = new SKPaint { Color = White, IsAntialias = true };
        var titleBaseline = hasSubtitle
            ? height * 0.46f + titleSize * 0.35f
            : height / 2f + titleSize * 0.35f;
        canvas.DrawText(titleBar.Text, 20, titleBaseline, titleFont, titlePaint);

        if (hasSubtitle)
        {
            using var subtitleFont = new SKFont(s_regularTypeface, 13f);
            using var subtitlePaint = new SKPaint { Color = MutedText, IsAntialias = true };
            canvas.DrawText(titleBar.Subtitle!, 20, height - 12f, subtitleFont, subtitlePaint);
        }
    }

    private static void DrawBadge(
        SKCanvas canvas,
        float x,
        float y,
        float size,
        int number,
        SKColor color)
    {
        var centerX = x + size / 2f;
        var centerY = y + size / 2f;
        using var fillPaint = new SKPaint { Color = color, Style = SKPaintStyle.Fill, IsAntialias = true };
        using var outlinePaint = new SKPaint
        {
            Color = Black,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2,
            IsAntialias = true,
        };
        canvas.DrawCircle(centerX, centerY, size / 2f, fillPaint);
        canvas.DrawCircle(centerX, centerY, size / 2f, outlinePaint);

        var label = number.ToString(CultureInfo.InvariantCulture);
        using var font = new SKFont(s_boldTypeface, 19f);
        using var textPaint = new SKPaint { Color = Ink, IsAntialias = true };
        var textWidth = font.MeasureText(label, out _);
        var metrics = font.Metrics;
        var baseline = centerY - (metrics.Ascent + metrics.Descent) / 2f;
        canvas.DrawText(label, centerX - textWidth / 2f, baseline, font, textPaint);
    }

    private static void DrawChip(
        SKCanvas canvas,
        string text,
        float x,
        float y,
        float fontSize,
        SKColor background,
        SKColor foreground,
        SKColor border)
    {
        using var font = new SKFont(s_boldTypeface, fontSize);
        var textWidth = font.MeasureText(text, out _);
        var rect = SKRect.Create(x, y, textWidth + 20f, fontSize + 12f);

        using var backgroundPaint = new SKPaint { Color = background, Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawRoundRect(rect, 6, 6, backgroundPaint);

        using var borderPaint = new SKPaint
        {
            Color = border,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.5f,
            IsAntialias = true,
        };
        canvas.DrawRoundRect(rect, 6, 6, borderPaint);

        using var textPaint = new SKPaint { Color = foreground, IsAntialias = true };
        var metrics = font.Metrics;
        var baseline = y + (rect.Height - (metrics.Descent - metrics.Ascent)) / 2f - metrics.Ascent;
        canvas.DrawText(text, x + 10f, baseline, font, textPaint);
    }

    private static float MeasureText(string text, float fontSize, bool bold)
    {
        using var font = new SKFont(bold ? s_boldTypeface : s_regularTypeface, fontSize);
        return font.MeasureText(text, out _);
    }

    private static SKRect SkRect(Model_WorkflowScreenshotRect rect) =>
        SKRect.Create(rect.X, rect.Y, rect.Width, rect.Height);

    private static SKRect OffsetAndClamp(
        Model_WorkflowScreenshotRect rect,
        float dx,
        float dy,
        int canvasWidth,
        int canvasHeight,
        int titleBarHeight)
    {
        var left = Math.Clamp(rect.X + dx, 0, canvasWidth);
        var top = Math.Clamp(rect.Y + dy, titleBarHeight, canvasHeight);
        var right = Math.Clamp(rect.Right + dx, 0, canvasWidth);
        var bottom = Math.Clamp(rect.Bottom + dy, titleBarHeight, canvasHeight);
        return SKRect.Create(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
    }

    private static void ValidateRect(string source, Model_WorkflowScreenshotRect rect, string fieldName)
    {
        if (!rect.IsValid)
        {
            throw new InvalidOperationException(
                $"Image '{source}': {fieldName} must be [x, y, width, height] with positive width and height (got {FormatRect(rect)}).");
        }
    }

    private static string FormatRect(Model_WorkflowScreenshotRect rect) =>
        FormattableString.Invariant($"[{rect.X}, {rect.Y}, {rect.Width}, {rect.Height}]");

    private static byte ToAlpha(float opacity) =>
        (byte)Math.Clamp((int)MathF.Round(opacity * 255f), 0, 255);

    private static SKColor ParseColor(string? value, SKColor fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        var hex = value.Trim().TrimStart('#');
        if (hex.Length != 6)
        {
            return fallback;
        }

        if (byte.TryParse(hex.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r)
            && byte.TryParse(hex.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g)
            && byte.TryParse(hex.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
        {
            return new SKColor(r, g, b);
        }

        return fallback;
    }
}
