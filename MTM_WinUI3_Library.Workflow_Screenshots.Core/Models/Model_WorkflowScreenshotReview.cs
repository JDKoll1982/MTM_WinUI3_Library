using System.Text.Json.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter<Enum_WorkflowScreenshotReviewDecision>))]
public enum Enum_WorkflowScreenshotReviewDecision
{
    Undecided,
    Keep,
    Result,
    Alternate,
    Duplicate,
    Transient,
    Backtrack,
    MissingEvidence,
}

public sealed class Model_WorkflowScreenshotReviewSidecar
{
    public int SchemaVersion { get; set; } = 1;

    public string WorkflowName { get; set; } = string.Empty;

    /// <summary>True when the author intends to describe the complete workflow rather than an excerpt.</summary>
    public bool ClaimsFullWorkflow { get; set; }

    public List<string> BlockingIssues { get; set; } = [];

    public List<Model_WorkflowScreenshotReviewFrameChoice> Frames { get; set; } = [];
}

public sealed class Model_WorkflowScreenshotReviewFrameChoice
{
    public string Source { get; set; } = string.Empty;

    /// <summary>SHA-256 of the raw PNG this editorial choice belongs to; choices ride with the pixels.</summary>
    public string SourceSha256 { get; set; } = string.Empty;

    public bool Selected { get; set; }

    public Enum_WorkflowScreenshotReviewDecision Decision { get; set; } =
        Enum_WorkflowScreenshotReviewDecision.Undecided;

    public string? VisibleState { get; set; }

    public string? Instruction { get; set; }

    public string? AltText { get; set; }

    public string? PrivacyDisposition { get; set; }

    public string? Issue { get; set; }

    public bool Blocking { get; set; }

    public string? Output { get; set; }
}

public sealed record Model_WorkflowScreenshotReviewFrame(
    string SourceFileName,
    string SourceSha256,
    int? StepNumber,
    string? StepName,
    Enum_WorkflowScreenshotCaptureTrigger? Trigger,
    DateTimeOffset? CapturedAtUtc,
    string RawPath,
    string? RenderedPath,
    Model_WorkflowScreenshotReviewFrameChoice Choice,
    IReadOnlyList<string> Issues) : System.ComponentModel.INotifyPropertyChanged
{
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    public string RowTitle => Choice.VisibleState ?? StepName ?? SourceFileName;

    public void RefreshRow()
    {
        PropertyChanged?.Invoke(this, new(nameof(RowTitle)));
        PropertyChanged?.Invoke(this, new(nameof(DecisionLabel)));
    }

    public bool IsSelected => Choice.Selected;

    public string StepLabel => StepNumber is { } number ? $"Frame {number:000}" : SourceFileName;

    public string DecisionLabel => (Choice.Blocking ? "Flagged • " : Choice.Selected ? "Selected • " : "") + Choice.Decision;
}

public sealed record Model_WorkflowScreenshotReviewState(
    string WorkflowDirectory,
    string WorkflowName,
    Model_WorkflowScreenshotManifest? Manifest,
    string SidecarPath,
    Model_WorkflowScreenshotReviewSidecar Sidecar,
    IReadOnlyList<Model_WorkflowScreenshotReviewFrame> Frames,
    IReadOnlyList<string> BlockingIssues,
    IReadOnlyList<string> Warnings)
{
    public bool IsBlocked => BlockingIssues.Count > 0;

    public bool CanClaimFullWorkflow =>
        Manifest?.Completion == Enum_WorkflowScreenshotWorkflowCompletion.Completed
        && BlockingIssues.Count == 0;

    public IReadOnlyList<Model_WorkflowScreenshotReviewFrame> SelectedFrames =>
        Frames.Where(frame => frame.Choice.Selected).ToList();
}
