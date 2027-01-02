using Microsoft.UI.Xaml;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Models;

/// <summary>One workflow row projected for the management window list.</summary>
public sealed record Model_WorkflowScreenshotManagementRow
{
    /// <summary>Exact workflow name; selection key and search key.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Capture mode text: <c>Screenshots</c> or <c>Video</c>.</summary>
    public string CaptureModeText { get; init; } = string.Empty;

    /// <summary>Completion text: <c>In progress</c>, <c>Completed</c> or <c>Incomplete</c>.</summary>
    public string CompletionText { get; init; } = string.Empty;

    /// <summary>Step count for a screenshot workflow or video count for a video workflow.</summary>
    public string CountText { get; init; } = string.Empty;

    /// <summary>Local last-activity date and time; empty when the workflow has no activity time.</summary>
    public string LastActivityText { get; init; } = string.Empty;

    /// <summary>Exact workflow folder path.</summary>
    public string DirectoryPath { get; init; } = string.Empty;

    /// <summary>True when the workflow carries a readable manifest.</summary>
    public bool HasManifest { get; init; }

    /// <summary>Visible discovery diagnostics for the workflow.</summary>
    public IReadOnlyList<string> Diagnostics { get; init; } = [];

    /// <summary>True for a video workflow.</summary>
    public bool IsVideo { get; init; }

    /// <summary>One-line summary of the four non-name summary fields for the list row.</summary>
    public string SummaryText
    {
        get
        {
            var parts = new List<string> { CaptureModeText, CompletionText, CountText };
            if (!string.IsNullOrEmpty(LastActivityText))
            {
                parts.Add(LastActivityText);
            }

            return string.Join(" · ", parts);
        }
    }

    /// <summary>Secondary list-row text: mode, count and last activity; completion is shown as a pill.</summary>
    public string SecondaryText
    {
        get
        {
            var parts = new List<string> { CaptureModeText };
            if (!string.IsNullOrEmpty(CountText))
            {
                parts.Add(IsVideo
                    ? $"{CountText} {(CountText == "1" ? "recording" : "recordings")}"
                    : $"{CountText} {(CountText == "1" ? "step" : "steps")}");
            }

            if (!string.IsNullOrEmpty(LastActivityText))
            {
                parts.Add(LastActivityText);
            }

            return string.Join(" · ", parts);
        }
    }

    /// <summary>True when the workflow completion is Completed.</summary>
    public bool IsCompleted => string.Equals(CompletionText, "Completed", StringComparison.Ordinal);

    /// <summary>True when the workflow completion is Incomplete.</summary>
    public bool IsIncomplete => string.Equals(CompletionText, "Incomplete", StringComparison.Ordinal);

    /// <summary>Visibility of the green Completed pill.</summary>
    public Visibility CompletedVisibility => IsCompleted ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Visibility of the amber Incomplete pill.</summary>
    public Visibility IncompleteVisibility => IsIncomplete ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Visibility of the neutral In progress pill.</summary>
    public Visibility InProgressVisibility =>
        IsCompleted || IsIncomplete ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Segoe Fluent glyph for the capture mode icon.</summary>
    public string ModeGlyph => IsVideo ? "\uE714" : "\uE722";

    /// <summary>
    /// Readable list-row text for accessibility and logs; never the generated record dump, which
    /// would expose the folder path as the row's accessible name.
    /// </summary>
    public override string ToString() =>
        string.IsNullOrEmpty(SummaryText) ? Name : $"{Name} · {SummaryText}";
}

/// <summary>One manifest or sidecar file shown in the management detail pane.</summary>
public sealed record Model_WorkflowScreenshotManagementFile
{
    /// <summary>File role: <c>Manifest</c>, <c>Activity</c>, <c>Controls</c>, <c>Review</c>, <c>Annotation</c> or <c>Video</c>.</summary>
    public string Role { get; init; } = string.Empty;

    /// <summary>Exact file name from the workflow summary; never invented.</summary>
    public string FileName { get; init; } = string.Empty;

    /// <summary>Result of the injected presence probe; false renders a not-present mark.</summary>
    public bool IsPresent { get; init; }

    /// <summary>Readable presence text for the detail pane.</summary>
    public string PresenceText => IsPresent ? "Present" : "Not present";

    /// <summary>Visibility of the green Present status.</summary>
    public Visibility PresentVisibility => IsPresent ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Visibility of the muted Not present status.</summary>
    public Visibility NotPresentVisibility => IsPresent ? Visibility.Collapsed : Visibility.Visible;
}

/// <summary>One selected workflow projected for the management detail pane.</summary>
public sealed record Model_WorkflowScreenshotManagementDetail
{
    /// <summary>Workflow notes, or a clear empty state text when the notes are blank.</summary>
    public string NotesText { get; init; } = string.Empty;

    /// <summary>Full selectable workflow folder path.</summary>
    public string FolderPath { get; init; } = string.Empty;

    /// <summary>The six manifest and sidecar file records in fixed order.</summary>
    public IReadOnlyList<Model_WorkflowScreenshotManagementFile> Files { get; init; } = [];

    /// <summary>Visible discovery diagnostics for the workflow.</summary>
    public IReadOnlyList<string> Diagnostics { get; init; } = [];

    /// <summary>True when the workflow has screenshot steps to edit.</summary>
    public bool HasSteps { get; init; }
}

/// <summary>One command button of the management window command row.</summary>
public sealed record Model_WorkflowScreenshotManagementAction
{
    /// <summary>Shared toolbar menu command this action dispatches.</summary>
    public Enum_WorkflowScreenshotToolbarMenuCommand Command { get; init; }

    /// <summary>Exact button label.</summary>
    public string Label { get; init; } = string.Empty;

    /// <summary>Stable automation identifier beginning <c>Workflow.Manager</c>.</summary>
    public string AutomationId { get; init; } = string.Empty;

    /// <summary>Readable automation name.</summary>
    public string AutomationName { get; init; } = string.Empty;

    /// <summary>True when the action may be dispatched now.</summary>
    public bool IsEnabled { get; init; }
}

/// <summary>One screenshot step projected for the step editor.</summary>
public sealed record Model_WorkflowScreenshotManagementStepRow
{
    /// <summary>1-based step number.</summary>
    public int StepNumber { get; init; }

    /// <summary>0-based manifest index the step edit request expects.</summary>
    public int StepIndex { get; init; }

    /// <summary>Exact step file name.</summary>
    public string FileName { get; init; } = string.Empty;

    /// <summary>Step name, or empty when the step has none.</summary>
    public string StepName { get; init; } = string.Empty;

    /// <summary>Trigger text.</summary>
    public string TriggerText { get; init; } = string.Empty;

    /// <summary>Local capture time text.</summary>
    public string CapturedAtText { get; init; } = string.Empty;

    /// <summary>False on the first step.</summary>
    public bool CanMoveUp { get; init; }

    /// <summary>False on the last step.</summary>
    public bool CanMoveDown { get; init; }

    /// <summary>Zero-padded step number text for the step list.</summary>
    public string NumberText => StepNumber.ToString("D3", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Two-digit step number for the redesigned step table and delete dialog.</summary>
    public string ShortNumberText => StepNumber.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Plain-English trigger label for the step table; TriggerText stays the raw enum value.</summary>
    public string TriggerDisplayText => TriggerText switch
    {
        "SessionStart" => "Session start",
        "WorkflowStep" => "Step report",
        "UiChange" => "UI change",
        "Manual" => "Manual",
        _ => TriggerText,
    };

    /// <summary>Readable step-row text for accessibility and logs; never the generated record dump.</summary>
    public override string ToString() =>
        string.IsNullOrEmpty(StepName)
            ? $"Step {ShortNumberText} · {FileName}"
            : $"Step {ShortNumberText} · {StepName} · {FileName}";
}

/// <summary>A service refusal projected for an InfoBar.</summary>
public sealed record Model_WorkflowScreenshotManagementRefusal
{
    /// <summary>True when the projected result is a refusal.</summary>
    public bool IsError { get; init; }

    /// <summary>InfoBar title (<c>Workflow management</c>).</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>InfoBar text in the form <c>{code}: {message}</c>.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Honest cleanup notice, empty when nothing remains.</summary>
    public string CleanupNotice { get; init; } = string.Empty;

    /// <summary>Location of held data that remains on disk, empty when nothing is left behind.</summary>
    public string LeftoverPath { get; init; } = string.Empty;

    /// <summary>True when the InfoBar must be shown.</summary>
    public bool IsOpen { get; init; }
}

/// <summary>Rename draft validation projected from the current workflow name and the draft.</summary>
public sealed record Model_WorkflowScreenshotManagementRenameValidation
{
    /// <summary>True when the draft passes <c>Helper_WorkflowScreenshotName.TryNormalize</c>.</summary>
    public bool IsValid { get; init; }

    /// <summary>True when the normalized draft differs ordinally from the current name.</summary>
    public bool IsChanged { get; init; }

    /// <summary>Normalization error, the unchanged-name message, or empty.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Drives the Enter path and the primary button.</summary>
    public bool CanSubmit { get; init; }
}
