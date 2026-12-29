using System.Text.Json.Serialization;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

[JsonConverter(typeof(JsonConverter_WorkflowScreenshotRect))]
public readonly record struct Model_WorkflowScreenshotRect(float X, float Y, float Width, float Height)
{
    public bool IsValid =>
        float.IsFinite(X)
        && float.IsFinite(Y)
        && float.IsFinite(Width)
        && float.IsFinite(Height)
        && Width > 0
        && Height > 0;

    public float Right => X + Width;

    public float Bottom => Y + Height;

    public Model_WorkflowScreenshotRect Offset(float dx, float dy) => new(X + dx, Y + dy, Width, Height);
}

[JsonConverter(typeof(JsonConverter_WorkflowScreenshotPoint))]
public readonly record struct Model_WorkflowScreenshotPoint(float X, float Y)
{
    public Model_WorkflowScreenshotPoint Offset(float dx, float dy) => new(X + dx, Y + dy);
}

public sealed class Model_WorkflowScreenshotAnnotationSpec
{
    public int SchemaVersion { get; set; } = 1;

    public string? Workflow { get; set; }

    public List<Model_WorkflowScreenshotImageAnnotation> Images { get; set; } = [];
}

public sealed class Model_WorkflowScreenshotImageAnnotation
{
    public string Source { get; set; } = string.Empty;

    public string? Output { get; set; }

    public Model_WorkflowScreenshotRect? Crop { get; set; }

    public Model_WorkflowScreenshotTitleBar? TitleBar { get; set; }

    public List<Model_WorkflowScreenshotRedaction> Redactions { get; set; } = [];

    public List<Model_WorkflowScreenshotHighlight> Highlights { get; set; } = [];

    public List<Model_WorkflowScreenshotZoom> Zooms { get; set; } = [];

    public List<Model_WorkflowScreenshotArrow> Arrows { get; set; } = [];

    public List<Model_WorkflowScreenshotCallout> Callouts { get; set; } = [];

    public List<Model_WorkflowScreenshotCaption> Captions { get; set; } = [];
}

public sealed class Model_WorkflowScreenshotTitleBar
{
    public string Text { get; set; } = string.Empty;

    public string? Subtitle { get; set; }

    public string? Accent { get; set; }

    public int Height { get; set; } = 64;
}

public sealed class Model_WorkflowScreenshotRedaction
{
    /// <summary>"pixelate" (default), "blur", or "solid".</summary>
    public string Mode { get; set; } = "pixelate";

    public Model_WorkflowScreenshotRect Box { get; set; }

    public string? Color { get; set; }

    public int BlockSize { get; set; }
}

public sealed class Model_WorkflowScreenshotHighlight
{
    public Model_WorkflowScreenshotRect Box { get; set; }

    public string? Color { get; set; }

    public float StrokeWidth { get; set; } = 3;

    public float FillOpacity { get; set; } = 0.14f;

    public float CornerRadius { get; set; } = 10;
}

public sealed class Model_WorkflowScreenshotCallout
{
    public Model_WorkflowScreenshotRect Box { get; set; }

    public int Number { get; set; }

    public string? Color { get; set; }

    /// <summary>Optional badge top-left position in raw-image pixels; defaults to the left edge of the box.</summary>
    public Model_WorkflowScreenshotPoint? Badge { get; set; }

    public float CornerRadius { get; set; } = 10;
}

public sealed class Model_WorkflowScreenshotArrow
{
    public Model_WorkflowScreenshotPoint From { get; set; }

    public Model_WorkflowScreenshotPoint To { get; set; }

    public string? Color { get; set; }

    public float StrokeWidth { get; set; } = 4;

    public float HeadLength { get; set; } = 16;

    public float HeadWidth { get; set; } = 12;

    public string? Label { get; set; }

    /// <summary>Optional label centre position in raw-image pixels; defaults to the arrow midpoint.</summary>
    public Model_WorkflowScreenshotPoint? LabelPosition { get; set; }
}

public sealed class Model_WorkflowScreenshotCaption
{
    public string Text { get; set; } = string.Empty;

    /// <summary>bottom-left (default), bottom-right, top-left, or top-right, relative to the output image.</summary>
    public string Anchor { get; set; } = "bottom-left";

    /// <summary>Optional top-left corner of the caption panel in raw-image pixels; overrides Anchor.</summary>
    public Model_WorkflowScreenshotPoint? Position { get; set; }

    public string? Color { get; set; }

    public string? Background { get; set; }
}

public sealed class Model_WorkflowScreenshotZoom
{
    /// <summary>Region copied from the raw image, in raw-image pixels.</summary>
    public Model_WorkflowScreenshotRect Source { get; set; }

    /// <summary>Destination rectangle for the enlarged copy, in raw-image pixels.</summary>
    public Model_WorkflowScreenshotRect Target { get; set; }

    public string? Label { get; set; }

    public string? Color { get; set; }

    public bool Connector { get; set; } = true;

    public float BorderWidth { get; set; } = 3;
}
