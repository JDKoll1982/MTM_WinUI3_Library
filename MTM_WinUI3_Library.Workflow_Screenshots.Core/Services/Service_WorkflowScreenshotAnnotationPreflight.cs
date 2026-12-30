using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

public sealed record Model_WorkflowScreenshotPreflightResult(IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
}

/// <summary>
/// Shared annotation preflight used by both the CLI and the renderer so nothing is written when
/// any image would render out of bounds, over a mask, or into a conflicting output file.
/// </summary>
public static class Service_WorkflowScreenshotAnnotationPreflight
{
    public const int SupportedSchemaVersion = 1;
    private const float Tolerance = 0.5f;

    public static Model_WorkflowScreenshotPreflightResult Validate(
        string rawDirectory,
        Model_WorkflowScreenshotAnnotationSpec spec,
        string? onlySourceFileName = null)
    {
        var errors = new List<string>();
        if (spec is null)
        {
            errors.Add("The annotation spec is empty.");
            return new(errors);
        }

        if (spec.SchemaVersion != SupportedSchemaVersion)
        {
            errors.Add($"Unsupported schemaVersion {spec.SchemaVersion}. Only schemaVersion {SupportedSchemaVersion} is supported.");
        }

        var images = spec.Images ?? [];
        if (!string.IsNullOrWhiteSpace(onlySourceFileName)
            && !images.Any(image => image is not null
                && string.Equals(image.Source, onlySourceFileName, StringComparison.OrdinalIgnoreCase)))
        {
            errors.Add($"No annotation spec entry matched source '{onlySourceFileName}'.");
        }

        var sources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var outputs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var image in images)
        {
            if (image is null || string.IsNullOrWhiteSpace(image.Source))
            {
                errors.Add("An image entry is missing 'source'.");
                continue;
            }

            var source = image.Source.Trim();
            if (!IsLeafFileName(source))
            {
                errors.Add($"Image '{source}': 'source' must be a file name in the raw folder.");
                continue;
            }

            if (!sources.Add(source))
            {
                errors.Add($"Duplicate image entry for '{source}'.");
            }

            var output = string.IsNullOrWhiteSpace(image.Output) ? source : image.Output.Trim();
            if (!IsLeafFileName(output))
            {
                errors.Add($"Image '{source}': output file name '{output}' is invalid.");
            }
            else if (!outputs.Add(output))
            {
                errors.Add($"Duplicate output file name '{output}' (file names are compared case-insensitively).");
            }

            var rawPath = Path.Combine(rawDirectory, source);
            if (!File.Exists(rawPath))
            {
                errors.Add($"Raw screenshot not found: {rawPath}");
                continue;
            }

            errors.AddRange(ValidateImage(rawPath, source, image).Errors);
        }

        return new(errors);
    }

    public static Model_WorkflowScreenshotPreflightResult ValidateImage(
        string rawImagePath,
        string sourceName,
        Model_WorkflowScreenshotImageAnnotation annotation)
    {
        var errors = new List<string>();
        var label = string.IsNullOrWhiteSpace(sourceName) ? annotation.Source ?? string.Empty : sourceName;
        void Error(string message) => errors.Add($"Image '{label}': {message}");

        if (!File.Exists(rawImagePath))
        {
            errors.Add($"Raw screenshot not found: {rawImagePath}");
            return new(errors);
        }

        int rawWidth;
        int rawHeight;
        try
        {
            using var bitmap = Helper_WorkflowScreenshotBitmap.Load(rawImagePath);
            rawWidth = bitmap.Width;
            rawHeight = bitmap.Height;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            errors.Add($"Raw screenshot could not be decoded: {rawImagePath} ({ex.Message})");
            return new(errors);
        }

        if (rawWidth <= 0 || rawHeight <= 0)
        {
            Error("the raw image has no drawable pixels.");
            return new(errors);
        }

        var titleBar = annotation.TitleBar;
        var hasTitleBar = titleBar is not null && !string.IsNullOrWhiteSpace(titleBar.Text);
        var titleBarHeight = hasTitleBar
            ? Math.Clamp(titleBar!.Height <= 0 ? 64 : titleBar.Height, 32, 200)
            : 0;

        var contentRect = new Model_WorkflowScreenshotRect(0, 0, rawWidth, rawHeight);
        var contentWidth = rawWidth;
        var contentHeight = rawHeight;
        if (annotation.Crop is { } requestedCrop)
        {
            if (!requestedCrop.IsValid)
            {
                Error("crop must be [x, y, width, height] with positive width and height.");
            }
            else if (!IsWithin(requestedCrop, contentRect))
            {
                Error($"crop {FormatRect(requestedCrop)} is outside the {rawWidth}x{rawHeight} raw image.");
            }
            else
            {
                contentRect = requestedCrop;
                contentWidth = (int)MathF.Round(requestedCrop.Width);
                contentHeight = (int)MathF.Round(requestedCrop.Height);
                if (contentWidth < 1 || contentHeight < 1)
                {
                    Error($"crop {FormatRect(requestedCrop)} rounds to a zero-size output.");
                }
            }
        }

        var canvasWidth = Math.Max(1, contentWidth);
        var canvasHeight = Math.Max(1, contentHeight + titleBarHeight);
        var dx = -contentRect.X;
        var dy = titleBarHeight - contentRect.Y;

        var maskBoxes = new List<Model_WorkflowScreenshotRect>();
        foreach (var redaction in annotation.Redactions ?? [])
        {
            if (redaction is null || !redaction.Box.IsValid)
            {
                Error("redactions[].box must be [x, y, width, height] with positive width and height.");
                continue;
            }

            maskBoxes.Add(redaction.Box);
            RequireInside(redaction.Box, contentRect, "redactions[].box", Error);
        }

        foreach (var highlight in annotation.Highlights ?? [])
        {
            if (highlight is null || !highlight.Box.IsValid)
            {
                Error("highlights[].box must be [x, y, width, height] with positive width and height.");
                continue;
            }

            RequireInside(highlight.Box, contentRect, "highlights[].box", Error);
        }

        foreach (var zoom in annotation.Zooms ?? [])
        {
            if (zoom is null || !zoom.Source.IsValid || !zoom.Target.IsValid)
            {
                Error("zooms[].source and zooms[].target must have positive width and height.");
                continue;
            }

            if (!HasPositiveRoundedSize(zoom.Source) || !HasPositiveRoundedSize(zoom.Target))
            {
                Error("zooms[].source and zooms[].target must round to at least one pixel.");
            }

            RequireInside(zoom.Source, contentRect, "zooms[].source", Error);
            RequireInside(zoom.Target, contentRect, "zooms[].target", Error);
            if (maskBoxes.Any(mask => Overlaps(zoom.Source, mask) || Overlaps(zoom.Target, mask)))
            {
                Error("zooms[] source or target overlaps a redaction mask; relocating the zoom or the mask is required.");
            }
        }

        foreach (var arrow in annotation.Arrows ?? [])
        {
            if (arrow is null)
            {
                continue;
            }

            if (!IsFinitePoint(arrow.From) || !IsFinitePoint(arrow.To))
            {
                Error("arrows[] from/to must be finite points.");
                continue;
            }

            if (MathF.Abs(arrow.From.X - arrow.To.X) < 1f && MathF.Abs(arrow.From.Y - arrow.To.Y) < 1f)
            {
                Error("arrow 'from' and 'to' must be different points.");
            }

            RequirePointInside(arrow.From, contentRect, "arrows[].from", Error);
            RequirePointInside(arrow.To, contentRect, "arrows[].to", Error);
            if (arrow.LabelPosition is { } labelPosition)
            {
                if (!IsFinitePoint(labelPosition))
                {
                    Error("arrows[].labelPosition must be a finite point.");
                }
                else
                {
                    RequirePointInside(labelPosition, contentRect, "arrows[].labelPosition", Error);
                }
            }
        }

        foreach (var callout in annotation.Callouts ?? [])
        {
            if (callout is null || !callout.Box.IsValid)
            {
                Error("callouts[].box must be [x, y, width, height] with positive width and height.");
                continue;
            }

            RequireInside(callout.Box, contentRect, "callouts[].box", Error);
            if (callout.Number <= 0)
            {
                Error("callouts[].number must be a positive integer.");
            }

            var badge = GetBadgeRect(callout);
            if (!IsFiniteRect(badge))
            {
                Error("callouts[].badge must be a finite point.");
            }
            else
            {
                RequireInside(badge, contentRect, "callouts[].badge", Error);
            }
        }

        foreach (var caption in annotation.Captions ?? [])
        {
            if (caption is null || string.IsNullOrWhiteSpace(caption.Text))
            {
                continue;
            }

            var panel = Helper_WorkflowScreenshotAnnotationLayout.MeasureCaptionPanel(caption.Text);
            float panelX;
            float panelY;
            if (caption.Position is { } position)
            {
                if (!IsFinitePoint(position))
                {
                    Error("captions[].position must be a finite point.");
                    continue;
                }

                panelX = position.X + dx;
                panelY = position.Y + dy;
            }
            else
            {
                const float margin = 12f;
                var anchor = (caption.Anchor ?? "bottom-left").Trim().ToLowerInvariant();
                panelX = anchor.EndsWith("-right", StringComparison.Ordinal)
                    ? canvasWidth - panel.Width - margin
                    : margin;
                panelY = anchor.StartsWith("top", StringComparison.Ordinal)
                    ? titleBarHeight + margin
                    : canvasHeight - panel.Height - margin;
            }

            if (panelX < -Tolerance
                || panelY < titleBarHeight - Tolerance
                || panelX + panel.Width > canvasWidth + Tolerance
                || panelY + panel.Height > canvasHeight + Tolerance)
            {
                Error(
                    $"captions[] panel ({panel.Width:0}x{panel.Height:0} at {panelX:0},{panelY:0}) does not fit inside the {canvasWidth}x{canvasHeight} output image below the title bar.");
            }
        }

        return new(errors);
    }

    public static void EnsureValid(
        string rawDirectory,
        Model_WorkflowScreenshotAnnotationSpec spec,
        string? onlySourceFileName = null)
    {
        var result = Validate(rawDirectory, spec, onlySourceFileName);
        if (!result.IsValid)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, result.Errors));
        }
    }

    public static void EnsureValidImage(
        string rawImagePath,
        string sourceName,
        Model_WorkflowScreenshotImageAnnotation annotation)
    {
        var result = ValidateImage(rawImagePath, sourceName, annotation);
        if (!result.IsValid)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, result.Errors));
        }
    }

    public static bool IsLeafFileName(string value) =>
        !string.IsNullOrWhiteSpace(value)
        && value is not "." and not ".."
        && value.IndexOfAny(['/', '\\']) < 0
        && value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    private static Model_WorkflowScreenshotRect GetBadgeRect(Model_WorkflowScreenshotCallout callout)
    {
        var size = Helper_WorkflowScreenshotAnnotationLayout.BadgeSize;
        if (callout.Badge is { } custom)
        {
            return new Model_WorkflowScreenshotRect(custom.X, custom.Y, size, size);
        }

        if (callout.Box.X >= 40f)
        {
            return new Model_WorkflowScreenshotRect(
                callout.Box.X - 34f,
                callout.Box.Y + callout.Box.Height / 2f - size / 2f,
                size,
                size);
        }

        return new Model_WorkflowScreenshotRect(
            MathF.Max(callout.Box.X - 12f, 2f),
            MathF.Max(callout.Box.Y - 12f, 2f),
            size,
            size);
    }

    private static void RequireInside(
        Model_WorkflowScreenshotRect rect,
        Model_WorkflowScreenshotRect container,
        string fieldName,
        Action<string> error)
    {
        if (!IsWithin(rect, container))
        {
            error($"{fieldName} {FormatRect(rect)} is outside the image area {FormatRect(container)}.");
        }
    }

    private static void RequirePointInside(
        Model_WorkflowScreenshotPoint point,
        Model_WorkflowScreenshotRect container,
        string fieldName,
        Action<string> error)
    {
        if (point.X < container.X - Tolerance
            || point.Y < container.Y - Tolerance
            || point.X > container.Right + Tolerance
            || point.Y > container.Bottom + Tolerance)
        {
            error($"{fieldName} ({point.X}, {point.Y}) is outside the image {FormatRect(container)}.");
        }
    }

    private static bool IsWithin(Model_WorkflowScreenshotRect rect, Model_WorkflowScreenshotRect container) =>
        rect.X >= container.X - Tolerance
        && rect.Y >= container.Y - Tolerance
        && rect.Right <= container.Right + Tolerance
        && rect.Bottom <= container.Bottom + Tolerance;

    private static bool Overlaps(Model_WorkflowScreenshotRect first, Model_WorkflowScreenshotRect second) =>
        first.X < second.Right && second.X < first.Right && first.Y < second.Bottom && second.Y < first.Bottom;

    private static bool HasPositiveRoundedSize(Model_WorkflowScreenshotRect rect) =>
        MathF.Round(rect.Width) >= 1f && MathF.Round(rect.Height) >= 1f;

    private static bool IsFinitePoint(Model_WorkflowScreenshotPoint point) =>
        float.IsFinite(point.X) && float.IsFinite(point.Y);

    private static bool IsFiniteRect(Model_WorkflowScreenshotRect rect) =>
        float.IsFinite(rect.X)
        && float.IsFinite(rect.Y)
        && float.IsFinite(rect.Width)
        && float.IsFinite(rect.Height);

    private static string FormatRect(Model_WorkflowScreenshotRect rect) =>
        FormattableString.Invariant($"[{rect.X}, {rect.Y}, {rect.Width}, {rect.Height}]");
}
