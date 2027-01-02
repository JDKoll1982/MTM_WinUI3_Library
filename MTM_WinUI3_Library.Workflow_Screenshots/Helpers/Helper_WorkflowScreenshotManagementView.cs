using System.Globalization;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Helpers;

/// <summary>
/// Projects the shared service's list, step and management results into the pure records the
/// workflow management window renders: rows, detail, files, ordered actions with enable rules,
/// search filtering, selection resolution, rename validation, refusal text and step rows.
/// </summary>
public static class Helper_WorkflowScreenshotManagementView
{
    public const string ErrorTitle = "Workflow management";

    public const string NoMatchesMessage = "No workflows match the search.";

    public const string EmptyStepListMessage = "This workflow has no screenshot steps to edit.";

    public const string SameNameMessage = "Choose a different workflow name.";

    public const string EmptyNotesText = "No notes saved for this workflow.";

    private const string LastActivityFormat = "yyyy-MM-dd HH:mm";

    private const string CapturedAtFormat = "HH:mm:ss";

    private static readonly Enum_WorkflowScreenshotToolbarMenuCommand[] OrderedCommands =
    [
        Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture,
        Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview,
        Enum_WorkflowScreenshotToolbarMenuCommand.Rename,
        Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps,
        Enum_WorkflowScreenshotToolbarMenuCommand.EditDetails,
        Enum_WorkflowScreenshotToolbarMenuCommand.Delete,
        Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder,
        Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows,
    ];

    /// <summary>Projects every listed workflow into a row, keeping the service's order.</summary>
    public static IReadOnlyList<Model_WorkflowScreenshotManagementRow> ProjectRows(
        IReadOnlyList<Model_WorkflowScreenshotWorkflowSummary> workflows)
    {
        ArgumentNullException.ThrowIfNull(workflows);
        return workflows.Select(ProjectRow).ToList();
    }

    /// <summary>Projects one workflow summary into a row.</summary>
    public static Model_WorkflowScreenshotManagementRow ProjectRow(
        Model_WorkflowScreenshotWorkflowSummary workflow)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        var isVideo = workflow.CaptureMode == Enum_WorkflowScreenshotCaptureMode.Video;
        return new Model_WorkflowScreenshotManagementRow
        {
            Name = workflow.Name,
            CaptureModeText = isVideo ? "Video" : "Screenshots",
            CompletionText = CompletionTextFor(workflow.Completion),
            CountText = (isVideo ? workflow.VideoCount : workflow.StepCount)
                .ToString(CultureInfo.InvariantCulture),
            LastActivityText = workflow.LastActivityUtc is { } lastActivity
                ? lastActivity.ToLocalTime().ToString(LastActivityFormat, CultureInfo.InvariantCulture)
                : string.Empty,
            DirectoryPath = workflow.DirectoryPath,
            HasManifest = workflow.HasManifest,
            Diagnostics = workflow.Diagnostics,
            IsVideo = isVideo,
        };
    }

    /// <summary>
    /// Projects the selected workflow's detail: notes or the empty state, folder path, the six
    /// manifest and sidecar files in fixed order through the injected presence probe, diagnostics
    /// and the step flag.
    /// </summary>
    public static Model_WorkflowScreenshotManagementDetail ProjectDetail(
        Model_WorkflowScreenshotWorkflowSummary workflow,
        Func<string, bool> fileExists)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        ArgumentNullException.ThrowIfNull(fileExists);
        var notes = string.IsNullOrWhiteSpace(workflow.Notes) ? EmptyNotesText : workflow.Notes!;
        return new Model_WorkflowScreenshotManagementDetail
        {
            NotesText = notes,
            FolderPath = workflow.DirectoryPath,
            Files = new List<Model_WorkflowScreenshotManagementFile>
            {
                ProjectFile("Manifest", workflow.ManifestFileName, fileExists),
                ProjectFile("Activity", workflow.ActivityFileName, fileExists),
                ProjectFile("Controls", workflow.ControlsFileName, fileExists),
                ProjectFile("Review", workflow.ReviewFileName, fileExists),
                ProjectFile("Annotation", workflow.AnnotationFileName, fileExists),
                ProjectFile("Video", workflow.VideoFileName, fileExists),
            },
            Diagnostics = workflow.Diagnostics,
            HasSteps = workflow.CaptureMode == Enum_WorkflowScreenshotCaptureMode.Screenshots,
        };
    }

    /// <summary>Filters rows by a case-insensitive name substring; a blank query keeps every row.</summary>
    public static IReadOnlyList<Model_WorkflowScreenshotManagementRow> FilterRows(
        IReadOnlyList<Model_WorkflowScreenshotManagementRow> rows,
        string? query)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var trimmed = (query ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return rows;
        }

        return rows.Where(row => row.Name.Contains(trimmed, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    /// <summary>
    /// Returns the message shown under the list: empty when rows are visible, the no-match message
    /// when the filter hides every workflow, and the empty-folder or diagnostic message when no
    /// workflow exists.
    /// </summary>
    public static string GetListMessage(
        IReadOnlyList<Model_WorkflowScreenshotManagementRow> allRows,
        IReadOnlyList<Model_WorkflowScreenshotManagementRow> visibleRows,
        IReadOnlyList<string> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(allRows);
        ArgumentNullException.ThrowIfNull(visibleRows);
        ArgumentNullException.ThrowIfNull(diagnostics);
        if (visibleRows.Count > 0)
        {
            return string.Empty;
        }

        if (allRows.Count == 0)
        {
            return diagnostics.Count > 0
                ? string.Join(" ", diagnostics)
                : Helper_WorkflowScreenshotToolbarMenu.NoWorkflowsMessage;
        }

        return NoMatchesMessage;
    }

    /// <summary>Builds the eight-action command row in guide order with its enable rules.</summary>
    public static IReadOnlyList<Model_WorkflowScreenshotManagementAction> BuildActions(
        Model_WorkflowScreenshotManagementRow? row,
        bool isPaused,
        bool isBusy) =>
        OrderedCommands.Select(command => new Model_WorkflowScreenshotManagementAction
        {
            Command = command,
            Label = LabelFor(command),
            AutomationId = AutomationIdFor(command),
            AutomationName = AutomationNameFor(command),
            IsEnabled = IsActionEnabled(command, row, isPaused, isBusy),
        }).ToList();

    /// <summary>Applies the paused, busy, video, diagnostic, manifest and no-selection enable rules.</summary>
    public static bool IsActionEnabled(
        Enum_WorkflowScreenshotToolbarMenuCommand command,
        Model_WorkflowScreenshotManagementRow? row,
        bool isPaused,
        bool isBusy)
    {
        if (isPaused || isBusy)
        {
            return false;
        }

        if (command == Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows)
        {
            return true;
        }

        if (row is null)
        {
            return false;
        }

        if (command == Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder)
        {
            return true;
        }

        if (!row.HasManifest || row.Diagnostics.Count > 0)
        {
            return false;
        }

        if (row.IsVideo
            && command is Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture
                or Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview
                or Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps)
        {
            return false;
        }

        return true;
    }

    /// <summary>Finds the row whose name matches exactly (ordinal), or null.</summary>
    public static Model_WorkflowScreenshotManagementRow? FindRow(
        IReadOnlyList<Model_WorkflowScreenshotManagementRow> rows,
        string? name)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (name is null)
        {
            return null;
        }

        return rows.FirstOrDefault(row => string.Equals(row.Name, name, StringComparison.Ordinal));
    }

    /// <summary>
    /// Picks the nearest remaining row after a delete: the row that takes the deleted row's
    /// position, or null when nothing remains.
    /// </summary>
    public static Model_WorkflowScreenshotManagementRow? ResolveSelectionAfterDelete(
        IReadOnlyList<Model_WorkflowScreenshotManagementRow> previousRows,
        IReadOnlyList<Model_WorkflowScreenshotManagementRow> remainingRows,
        string deletedName)
    {
        ArgumentNullException.ThrowIfNull(previousRows);
        ArgumentNullException.ThrowIfNull(remainingRows);
        if (remainingRows.Count == 0)
        {
            return null;
        }

        var index = 0;
        for (var position = 0; position < previousRows.Count; position++)
        {
            if (string.Equals(previousRows[position].Name, deletedName, StringComparison.Ordinal))
            {
                index = position;
                break;
            }
        }

        return remainingRows[Math.Min(index, remainingRows.Count - 1)];
    }

    /// <summary>
    /// Validates a rename draft through <c>Helper_WorkflowScreenshotName.TryNormalize</c> and an
    /// ordinal comparison against the current name, so a letter-case-only change is allowed.
    /// </summary>
    public static Model_WorkflowScreenshotManagementRenameValidation ValidateRename(
        string currentName,
        string? draft)
    {
        if (!Helper_WorkflowScreenshotName.TryNormalize(draft, out var normalized, out var error))
        {
            return new Model_WorkflowScreenshotManagementRenameValidation
            {
                IsValid = false,
                IsChanged = false,
                Message = error,
                CanSubmit = false,
            };
        }

        var changed = !string.Equals(normalized, (currentName ?? string.Empty).Trim(), StringComparison.Ordinal);
        return new Model_WorkflowScreenshotManagementRenameValidation
        {
            IsValid = true,
            IsChanged = changed,
            Message = changed ? string.Empty : SameNameMessage,
            CanSubmit = changed,
        };
    }

    /// <summary>Projects a management result into the InfoBar refusal record.</summary>
    public static Model_WorkflowScreenshotManagementRefusal ProjectRefusal(
        Model_WorkflowScreenshotManagementResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var isError = !result.Success;
        return new Model_WorkflowScreenshotManagementRefusal
        {
            IsError = isError,
            Title = ErrorTitle,
            Text = isError ? $"{result.ErrorCode}: {result.ErrorMessage}" : string.Empty,
            CleanupNotice = result.CleanupNotice,
            LeftoverPath = result.LeftoverPath,
            IsOpen = isError,
        };
    }

    /// <summary>Projects an error code and message into the InfoBar refusal record.</summary>
    public static Model_WorkflowScreenshotManagementRefusal ProjectRefusal(string errorCode, string errorMessage) =>
        new()
        {
            IsError = true,
            Title = ErrorTitle,
            Text = $"{errorCode}: {errorMessage}",
            IsOpen = true,
        };

    /// <summary>
    /// Builds the delete confirmation identity from the exact workflow name and folder path the
    /// operator saw; confirmed is true only after the destructive button is chosen.
    /// </summary>
    public static Model_WorkflowScreenshotDestructiveRequest CreateDeleteConfirmation(
        string workflowName,
        string folderPath,
        bool confirmed) =>
        new(
            Model_WorkflowScreenshotDestructiveRequest.DeleteAction,
            workflowName ?? string.Empty,
            folderPath ?? string.Empty,
            confirmed);

    /// <summary>Projects the listed steps into step rows with the 0-based index and move bounds.</summary>
    public static IReadOnlyList<Model_WorkflowScreenshotManagementStepRow> ProjectSteps(
        IReadOnlyList<Model_WorkflowScreenshotStepListRow> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var rows = new List<Model_WorkflowScreenshotManagementStepRow>(steps.Count);
        for (var index = 0; index < steps.Count; index++)
        {
            var step = steps[index];
            rows.Add(new Model_WorkflowScreenshotManagementStepRow
            {
                StepNumber = step.StepNumber,
                StepIndex = step.StepNumber - 1,
                FileName = step.FileName,
                StepName = step.StepName ?? string.Empty,
                TriggerText = step.Trigger.ToString(),
                CapturedAtText = step.CapturedAtUtc.ToLocalTime()
                    .ToString(CapturedAtFormat, CultureInfo.InvariantCulture),
                CanMoveUp = index > 0,
                CanMoveDown = index < steps.Count - 1,
            });
        }

        return rows;
    }

    private static Model_WorkflowScreenshotManagementFile ProjectFile(
        string role,
        string fileName,
        Func<string, bool> fileExists)
    {
        var name = fileName ?? string.Empty;
        return new Model_WorkflowScreenshotManagementFile
        {
            Role = role,
            FileName = name,
            IsPresent = name.Length > 0 && fileExists(name),
        };
    }

    private static string CompletionTextFor(Enum_WorkflowScreenshotWorkflowCompletion completion) => completion switch
    {
        Enum_WorkflowScreenshotWorkflowCompletion.Completed => "Completed",
        Enum_WorkflowScreenshotWorkflowCompletion.Incomplete => "Incomplete",
        _ => "In progress",
    };

    private static string LabelFor(Enum_WorkflowScreenshotToolbarMenuCommand command) => command switch
    {
        Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture => "Resume capture",
        Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview => "Open review",
        Enum_WorkflowScreenshotToolbarMenuCommand.Rename => "Rename…",
        Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps => "Edit steps…",
        Enum_WorkflowScreenshotToolbarMenuCommand.EditDetails => "Edit details…",
        Enum_WorkflowScreenshotToolbarMenuCommand.Delete => "Delete…",
        Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder => "Open folder",
        Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows => "Manage workflows…",
        _ => string.Empty,
    };

    private static string AutomationNameFor(Enum_WorkflowScreenshotToolbarMenuCommand command) => command switch
    {
        Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture => "Resume capture",
        Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview => "Open review",
        Enum_WorkflowScreenshotToolbarMenuCommand.Rename => "Rename",
        Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps => "Edit steps",
        Enum_WorkflowScreenshotToolbarMenuCommand.EditDetails => "Edit details",
        Enum_WorkflowScreenshotToolbarMenuCommand.Delete => "Delete",
        Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder => "Open folder",
        Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows => "Manage workflows",
        _ => string.Empty,
    };

    private static string AutomationIdFor(Enum_WorkflowScreenshotToolbarMenuCommand command) => command switch
    {
        Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture => "Workflow.Manager.ResumeCapture",
        Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview => "Workflow.Manager.OpenReview",
        Enum_WorkflowScreenshotToolbarMenuCommand.Rename => "Workflow.Manager.Rename",
        Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps => "Workflow.Manager.EditSteps",
        Enum_WorkflowScreenshotToolbarMenuCommand.EditDetails => "Workflow.Manager.EditDetails",
        Enum_WorkflowScreenshotToolbarMenuCommand.Delete => "Workflow.Manager.Delete",
        Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder => "Workflow.Manager.OpenFolder",
        Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows => "Workflow.Manager.ManageWorkflows",
        _ => string.Empty,
    };
}
