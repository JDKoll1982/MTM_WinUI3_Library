using System.Globalization;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Models;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit;

public sealed class Helper_WorkflowScreenshotManagementViewTests
{
    private static readonly DateTimeOffset LastActivity = new(2026, 1, 2, 15, 30, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset FirstStepCaptured = new(2026, 1, 2, 14, 10, 22, TimeSpan.Zero);

    [Fact]
    public void ProjectRows_ShouldProjectTheFiveSummaryFieldsInServiceOrder()
    {
        var workflows = new List<Model_WorkflowScreenshotWorkflowSummary>
        {
            new()
            {
                Name = "Receive material",
                DirectoryPath = @"C:\captures\Receive material",
                CaptureMode = Enum_WorkflowScreenshotCaptureMode.Screenshots,
                Completion = Enum_WorkflowScreenshotWorkflowCompletion.Completed,
                StepCount = 4,
                LastActivityUtc = LastActivity,
                Notes = "Scan each rack before receiving.",
                ManifestFileName = "Receive material.json",
                HasManifest = true,
            },
            new()
            {
                Name = "Scan video",
                DirectoryPath = @"C:\captures\Scan video",
                CaptureMode = Enum_WorkflowScreenshotCaptureMode.Video,
                Completion = Enum_WorkflowScreenshotWorkflowCompletion.Incomplete,
                VideoCount = 1,
                LastActivityUtc = null,
                ManifestFileName = "Scan video.json",
                HasManifest = true,
            },
        };

        var rows = Helper_WorkflowScreenshotManagementView.ProjectRows(workflows);

        rows.Should().HaveCount(2);
        rows[0].Name.Should().Be("Receive material");
        rows[0].CaptureModeText.Should().Be("Screenshots");
        rows[0].CompletionText.Should().Be("Completed");
        rows[0].CountText.Should().Be("4");
        rows[0].LastActivityText.Should().Be(
            LastActivity.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        rows[0].DirectoryPath.Should().Be(@"C:\captures\Receive material");
        rows[0].HasManifest.Should().BeTrue();
        rows[0].IsVideo.Should().BeFalse();
        rows[1].Name.Should().Be("Scan video");
        rows[1].CaptureModeText.Should().Be("Video");
        rows[1].CompletionText.Should().Be("Incomplete");
        rows[1].CountText.Should().Be("1");
        rows[1].LastActivityText.Should().BeEmpty();
        rows[1].IsVideo.Should().BeTrue();
    }

    [Fact]
    public void ProjectRowsAndSteps_ShouldExposeRedesignPresentationWithoutChangingTheSourceFacts()
    {
        var completed = Helper_WorkflowScreenshotManagementView.ProjectRow(
            CreateScreenshotWorkflow("Receive material"));
        var video = Helper_WorkflowScreenshotManagementView.ProjectRow(CreateVideoWorkflow("Add container"));

        completed.SecondaryText.Should().StartWith("Screenshots · 4 steps · ");
        completed.SecondaryText.Should().NotContain("Completed");
        completed.CompletedVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Visible);
        completed.IncompleteVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Collapsed);
        completed.ModeGlyph.Should().Be("\uE722");
        video.SecondaryText.Should().StartWith("Video · 1 recording");
        video.ModeGlyph.Should().Be("\uE714");

        var detail = Helper_WorkflowScreenshotManagementView.ProjectDetail(
            CreateScreenshotWorkflow("Receive material"),
            fileName => !fileName.EndsWith(".mp4", StringComparison.Ordinal));
        var manifest = detail.Files.Single(file => file.Role == "Manifest");
        var missingVideo = detail.Files.Single(file => file.Role == "Video");
        manifest.PresentVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Visible);
        manifest.NotPresentVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Collapsed);
        missingVideo.PresentVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Collapsed);
        missingVideo.NotPresentVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Visible);

        var steps = Helper_WorkflowScreenshotManagementView.ProjectSteps(
            new List<Model_WorkflowScreenshotStepListRow>
            {
                new()
                {
                    StepNumber = 3,
                    FileName = "Receive material-003.png",
                    StepName = "Choose label format",
                    Trigger = Enum_WorkflowScreenshotCaptureTrigger.UiChange,
                    CapturedAtUtc = FirstStepCaptured,
                },
            });
        steps[0].ShortNumberText.Should().Be("03");
        steps[0].TriggerDisplayText.Should().Be("UI change");
        steps[0].TriggerText.Should().Be("UiChange");
    }

    [Fact]
    public void ProjectDetail_ShouldProjectNotesFolderPathAndSixFilesInFixedOrder_MarkingAbsentFilesNotPresent()
    {
        var workflow = CreateScreenshotWorkflow("Receive material");

        var detail = Helper_WorkflowScreenshotManagementView.ProjectDetail(
            workflow,
            fileName => !string.Equals(fileName, "Receive material.mp4", StringComparison.Ordinal));

        detail.NotesText.Should().Be("Scan each rack before receiving.");
        detail.FolderPath.Should().Be(@"C:\captures\Receive material");
        detail.HasSteps.Should().BeTrue();
        detail.Files.Select(file => file.Role).Should().Equal(
            "Manifest",
            "Activity",
            "Controls",
            "Review",
            "Annotation",
            "Video");
        detail.Files.Select(file => file.FileName).Should().Equal(
            "Receive material.json",
            "Receive material.activity.json",
            "Receive material.controls.json",
            "Receive material.review.json",
            "Receive material.annotations.json",
            "Receive material.mp4");
        detail.Files.Where(file => !file.IsPresent).Select(file => file.Role).Should().Equal("Video");
        detail.Files.Single(file => file.Role == "Video").PresenceText.Should().Be("Not present");
        detail.Files.Single(file => file.Role == "Manifest").PresenceText.Should().Be("Present");
    }

    [Fact]
    public void ProjectDetail_ShouldShowAClearEmptyState_WhenNotesAreBlank()
    {
        var workflow = CreateScreenshotWorkflow("Receive material");
        workflow = new Model_WorkflowScreenshotWorkflowSummary
        {
            Name = workflow.Name,
            DirectoryPath = workflow.DirectoryPath,
            CaptureMode = workflow.CaptureMode,
            Notes = "   ",
            ManifestFileName = workflow.ManifestFileName,
            ActivityFileName = workflow.ActivityFileName,
            ControlsFileName = workflow.ControlsFileName,
            ReviewFileName = workflow.ReviewFileName,
            AnnotationFileName = workflow.AnnotationFileName,
            VideoFileName = workflow.VideoFileName,
            HasManifest = workflow.HasManifest,
        };

        var detail = Helper_WorkflowScreenshotManagementView.ProjectDetail(workflow, _ => false);

        detail.NotesText.Should().Be(Helper_WorkflowScreenshotManagementView.EmptyNotesText);
        detail.Files.Should().OnlyContain(file => !file.IsPresent);
    }

    [Fact]
    public void FilterRows_ShouldMatchNamesInAnyLetterCase_AndShowTheNoMatchMessageWhenNothingMatches()
    {
        var rows = Helper_WorkflowScreenshotManagementView.ProjectRows(
            new List<Model_WorkflowScreenshotWorkflowSummary>
            {
                CreateScreenshotWorkflow("Receive material"),
                CreateScreenshotWorkflow("Print Single Rack Label"),
                CreateVideoWorkflow("Scan video"),
            });

        Helper_WorkflowScreenshotManagementView.FilterRows(rows, "RACK")
            .Select(row => row.Name).Should().Equal("Print Single Rack Label");

        var noMatches = Helper_WorkflowScreenshotManagementView.FilterRows(rows, "zzz");
        noMatches.Should().BeEmpty();
        Helper_WorkflowScreenshotManagementView.GetListMessage(rows, noMatches, Array.Empty<string>())
            .Should().Be("No workflows match the search.");
        Helper_WorkflowScreenshotManagementView.GetListMessage(rows, rows, Array.Empty<string>())
            .Should().BeEmpty();
        Helper_WorkflowScreenshotManagementView.GetListMessage(
                Array.Empty<Model_WorkflowScreenshotManagementRow>(),
                Array.Empty<Model_WorkflowScreenshotManagementRow>(),
                Array.Empty<string>())
            .Should().Be("No workflows found in the output folder.");
    }

    [Fact]
    public void BuildActions_ShouldDisableEveryActionWhilePausedOrBusy_AndEveryActionCarriesAutomationNames()
    {
        var row = CreateRow("Receive material");

        var paused = Helper_WorkflowScreenshotManagementView.BuildActions(row, isPaused: true, isBusy: false);
        var busy = Helper_WorkflowScreenshotManagementView.BuildActions(row, isPaused: false, isBusy: true);

        paused.Should().OnlyContain(action => !action.IsEnabled);
        busy.Should().OnlyContain(action => !action.IsEnabled);
        paused.Should().OnlyContain(action => !string.IsNullOrWhiteSpace(action.AutomationId));
        paused.Should().OnlyContain(action => action.AutomationId.StartsWith("Workflow.Manager", StringComparison.Ordinal));
        paused.Should().OnlyContain(action => !string.IsNullOrWhiteSpace(action.AutomationName));
        paused.Select(action => action.Label).Should().Equal(
            "Resume capture",
            "Open review",
            "Rename…",
            "Edit steps…",
            "Edit details…",
            "Delete…",
            "Open folder",
            "Manage workflows…");
        Helper_WorkflowScreenshotManagementView.EmptyStepListMessage
            .Should().Be("This workflow has no screenshot steps to edit.");
    }

    [Fact]
    public void BuildActions_ShouldListTheEightActionsInGuideOrder_WithExactLabelsAndIdentifiers()
    {
        var actions = Helper_WorkflowScreenshotManagementView.BuildActions(
            CreateRow("Receive material"),
            isPaused: false,
            isBusy: false);

        actions.Should().HaveCount(8);
        actions.Select(action => action.Label).Should().Equal(
            "Resume capture",
            "Open review",
            "Rename…",
            "Edit steps…",
            "Edit details…",
            "Delete…",
            "Open folder",
            "Manage workflows…");
        actions.Select(action => action.AutomationId).Should().Equal(
            "Workflow.Manager.ResumeCapture",
            "Workflow.Manager.OpenReview",
            "Workflow.Manager.Rename",
            "Workflow.Manager.EditSteps",
            "Workflow.Manager.EditDetails",
            "Workflow.Manager.Delete",
            "Workflow.Manager.OpenFolder",
            "Workflow.Manager.ManageWorkflows");
        actions.Should().OnlyContain(action => action.IsEnabled);
    }

    [Fact]
    public void IsActionEnabled_ShouldApplyVideoDiagnosticsManifestPausedBusyAndNoSelectionRules()
    {
        var idleScreenshot = CreateRow("Receive material");
        var video = CreateRow("Scan video", isVideo: true);
        var diagnostics = new Model_WorkflowScreenshotManagementRow
        {
            Name = "Broken flow",
            HasManifest = true,
            Diagnostics = new List<string> { "The manifest could not be parsed." },
        };
        var missingManifest = new Model_WorkflowScreenshotManagementRow
        {
            Name = "Legacy flow",
            HasManifest = false,
        };

        Helper_WorkflowScreenshotManagementView.IsActionEnabled(
            Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps, video, false, false).Should().BeFalse();
        Helper_WorkflowScreenshotManagementView.IsActionEnabled(
            Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture, video, false, false).Should().BeFalse();
        Helper_WorkflowScreenshotManagementView.IsActionEnabled(
            Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview, video, false, false).Should().BeFalse();
        Helper_WorkflowScreenshotManagementView.IsActionEnabled(
            Enum_WorkflowScreenshotToolbarMenuCommand.Rename, video, false, false).Should().BeTrue();
        Helper_WorkflowScreenshotManagementView.IsActionEnabled(
            Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder, diagnostics, false, false).Should().BeTrue();
        Helper_WorkflowScreenshotManagementView.IsActionEnabled(
            Enum_WorkflowScreenshotToolbarMenuCommand.Rename, diagnostics, false, false).Should().BeFalse();
        Helper_WorkflowScreenshotManagementView.IsActionEnabled(
            Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder, missingManifest, false, false).Should().BeTrue();
        Helper_WorkflowScreenshotManagementView.IsActionEnabled(
            Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture, missingManifest, false, false).Should().BeFalse();
        Helper_WorkflowScreenshotManagementView.IsActionEnabled(
            Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows, null, false, false).Should().BeTrue();
        Helper_WorkflowScreenshotManagementView.IsActionEnabled(
            Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder, null, false, false).Should().BeFalse();
        Helper_WorkflowScreenshotManagementView.IsActionEnabled(
            Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows, idleScreenshot, true, false).Should().BeFalse();
        Helper_WorkflowScreenshotManagementView.IsActionEnabled(
            Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder, idleScreenshot, false, true).Should().BeFalse();
        Helper_WorkflowScreenshotManagementView.IsActionEnabled(
            Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture, idleScreenshot, false, false).Should().BeTrue();
    }

    [Fact]
    public void FindRow_AndResolveSelectionAfterDelete_ShouldKeepExactNameAndPickNearestRemainingRowOrNull()
    {
        var rows = new List<Model_WorkflowScreenshotManagementRow>
        {
            CreateRow("Add container"),
            CreateRow("Print Single Rack Label"),
            CreateRow("Receive material"),
        };

        Helper_WorkflowScreenshotManagementView.FindRow(rows, "Receive material")!.Name
            .Should().Be("Receive material");
        Helper_WorkflowScreenshotManagementView.FindRow(rows, "receive material").Should().BeNull();

        var afterMiddle = Helper_WorkflowScreenshotManagementView.ResolveSelectionAfterDelete(
            rows,
            new List<Model_WorkflowScreenshotManagementRow> { rows[0], rows[2] },
            "Print Single Rack Label");
        afterMiddle!.Name.Should().Be("Receive material");

        var afterLast = Helper_WorkflowScreenshotManagementView.ResolveSelectionAfterDelete(
            rows,
            new List<Model_WorkflowScreenshotManagementRow> { rows[0], rows[1] },
            "Receive material");
        afterLast!.Name.Should().Be("Print Single Rack Label");

        var afterFirst = Helper_WorkflowScreenshotManagementView.ResolveSelectionAfterDelete(
            rows,
            new List<Model_WorkflowScreenshotManagementRow> { rows[1], rows[2] },
            "Add container");
        afterFirst!.Name.Should().Be("Print Single Rack Label");

        Helper_WorkflowScreenshotManagementView.ResolveSelectionAfterDelete(
                rows,
                Array.Empty<Model_WorkflowScreenshotManagementRow>(),
                "Add container")
            .Should().BeNull();
    }

    [Fact]
    public void ValidateRename_ShouldAllowCaseOnlyChange_AndRefuseUnchangedOrInvalidNames()
    {
        var caseOnly = Helper_WorkflowScreenshotManagementView.ValidateRename(
            "Receive material",
            "receive material");
        caseOnly.IsValid.Should().BeTrue();
        caseOnly.IsChanged.Should().BeTrue();
        caseOnly.CanSubmit.Should().BeTrue();
        caseOnly.Message.Should().BeEmpty();

        var unchanged = Helper_WorkflowScreenshotManagementView.ValidateRename(
            "Receive material",
            "Receive material");
        unchanged.IsValid.Should().BeTrue();
        unchanged.IsChanged.Should().BeFalse();
        unchanged.CanSubmit.Should().BeFalse();
        unchanged.Message.Should().Be("Choose a different workflow name.");

        var invalid = Helper_WorkflowScreenshotManagementView.ValidateRename(
            "Receive material",
            "bad/name");
        invalid.IsValid.Should().BeFalse();
        invalid.CanSubmit.Should().BeFalse();
        invalid.Message.Should().Be("Workflow name cannot contain any of these characters: \\ / : * ? \" < > |");

        var blank = Helper_WorkflowScreenshotManagementView.ValidateRename("Receive material", "  ");
        blank.IsValid.Should().BeFalse();
        blank.CanSubmit.Should().BeFalse();
        blank.Message.Should().Be("Enter a workflow name.");
    }

    [Fact]
    public void ProjectRefusal_ShouldProjectTitleTextCleanupNoticeAndLeftoverPath()
    {
        var failure = Model_WorkflowScreenshotManagementResult.Fail(
            "DeleteFailed",
            "The folder is locked.",
            "A held copy could not be removed.",
            @"C:\captures\.mtm-staging\operation");

        var refusal = Helper_WorkflowScreenshotManagementView.ProjectRefusal(failure);

        refusal.IsError.Should().BeTrue();
        refusal.IsOpen.Should().BeTrue();
        refusal.Title.Should().Be("Workflow management");
        refusal.Text.Should().Be("DeleteFailed: The folder is locked.");
        refusal.CleanupNotice.Should().Be("A held copy could not be removed.");
        refusal.LeftoverPath.Should().Be(@"C:\captures\.mtm-staging\operation");

        var success = Helper_WorkflowScreenshotManagementView.ProjectRefusal(
            Model_WorkflowScreenshotManagementResult.Ok("Receive material"));
        success.IsError.Should().BeFalse();
        success.IsOpen.Should().BeFalse();
        success.Text.Should().BeEmpty();
    }

    [Fact]
    public void ProjectSteps_ShouldProjectNumberIndexTriggerLocalTimeAndMoveBounds()
    {
        var steps = new List<Model_WorkflowScreenshotStepListRow>
        {
            new()
            {
                StepNumber = 1,
                FileName = "Receive material-001.png",
                StepName = "Open receiving",
                Trigger = Enum_WorkflowScreenshotCaptureTrigger.SessionStart,
                CapturedAtUtc = FirstStepCaptured,
            },
            new()
            {
                StepNumber = 2,
                FileName = "Receive material-002.png",
                StepName = "Select rack A-12",
                Trigger = Enum_WorkflowScreenshotCaptureTrigger.WorkflowStep,
                CapturedAtUtc = FirstStepCaptured.AddMinutes(1),
            },
            new()
            {
                StepNumber = 3,
                FileName = "Receive material-003.png",
                StepName = "Choose label format",
                Trigger = Enum_WorkflowScreenshotCaptureTrigger.UiChange,
                CapturedAtUtc = FirstStepCaptured.AddMinutes(2),
            },
        };

        var rows = Helper_WorkflowScreenshotManagementView.ProjectSteps(steps);

        rows.Should().HaveCount(3);
        rows[0].StepNumber.Should().Be(1);
        rows[0].StepIndex.Should().Be(0);
        rows[0].FileName.Should().Be("Receive material-001.png");
        rows[0].StepName.Should().Be("Open receiving");
        rows[0].TriggerText.Should().Be("SessionStart");
        rows[0].CapturedAtText.Should().Be(
            FirstStepCaptured.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture));
        rows[0].CanMoveUp.Should().BeFalse();
        rows[0].CanMoveDown.Should().BeTrue();
        rows[1].StepIndex.Should().Be(1);
        rows[1].CanMoveUp.Should().BeTrue();
        rows[1].CanMoveDown.Should().BeTrue();
        rows[2].StepNumber.Should().Be(3);
        rows[2].StepIndex.Should().Be(2);
        rows[2].TriggerText.Should().Be("UiChange");
        rows[2].CanMoveUp.Should().BeTrue();
        rows[2].CanMoveDown.Should().BeFalse();
        Helper_WorkflowScreenshotManagementView.EmptyStepListMessage
            .Should().Be("This workflow has no screenshot steps to edit.");
    }

    [Fact]
    public void ProjectRow_ShouldShowNameScreenshotsCompletedFourStepsAndLocalLastActivity_ForReceiveMaterial()
    {
        var row = Helper_WorkflowScreenshotManagementView.ProjectRow(CreateScreenshotWorkflow("Receive material"));

        row.Name.Should().Be("Receive material");
        row.CaptureModeText.Should().Be("Screenshots");
        row.CompletionText.Should().Be("Completed");
        row.CountText.Should().Be("4");
        row.LastActivityText.Should().Be(
            LastActivity.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        row.SummaryText.Should().Contain("Screenshots")
            .And.Contain("Completed")
            .And.Contain("4")
            .And.Contain(row.LastActivityText);
    }

    [Fact]
    public void ProjectRows_ShouldKeepTheServiceOrder_AcrossFourWorkflows()
    {
        var names = new[] { "Add container", "Print Single Rack Label", "Receive material", "Scan video" };
        var workflows = names.Select((name, index) => new Model_WorkflowScreenshotWorkflowSummary
        {
            Name = name,
            DirectoryPath = Path.Combine(@"C:\captures", name),
            CaptureMode = index == 3
                ? Enum_WorkflowScreenshotCaptureMode.Video
                : Enum_WorkflowScreenshotCaptureMode.Screenshots,
            StepCount = index,
            VideoCount = index == 3 ? 1 : 0,
            HasManifest = true,
        }).ToList();

        Helper_WorkflowScreenshotManagementView.ProjectRows(workflows)
            .Select(row => row.Name).Should().Equal(names);
    }

    [Fact]
    public void FilterRows_ShouldRestoreEveryRow_WhenTheQueryIsCleared()
    {
        var rows = Helper_WorkflowScreenshotManagementView.ProjectRows(
            new List<Model_WorkflowScreenshotWorkflowSummary>
            {
                CreateScreenshotWorkflow("Add container"),
                CreateScreenshotWorkflow("Print Single Rack Label"),
                CreateScreenshotWorkflow("Receive material"),
            });

        var filtered = Helper_WorkflowScreenshotManagementView.FilterRows(rows, "material");
        filtered.Select(row => row.Name).Should().Equal("Receive material");

        var restored = Helper_WorkflowScreenshotManagementView.FilterRows(rows, string.Empty);
        restored.Should().Equal(rows);
        Helper_WorkflowScreenshotManagementView.GetListMessage(rows, restored, Array.Empty<string>()).Should().BeEmpty();
    }

    [Fact]
    public void EmptyList_ShouldExplainNoWorkflows_AndDisableEveryPerWorkflowAction()
    {
        var rows = Array.Empty<Model_WorkflowScreenshotManagementRow>();

        Helper_WorkflowScreenshotManagementView.GetListMessage(rows, rows, Array.Empty<string>())
            .Should().Be("No workflows found in the output folder.");

        var actions = Helper_WorkflowScreenshotManagementView.BuildActions(null, isPaused: false, isBusy: false);
        actions.Where(action => action.Command != Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows)
            .Should().OnlyContain(action => !action.IsEnabled);
        actions.Single(action => action.Command == Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows)
            .IsEnabled.Should().BeTrue();
    }

    [Fact]
    public void FindRow_ShouldKeepTheExactWorkflowName_AcrossARefresh()
    {
        var first = Helper_WorkflowScreenshotManagementView.ProjectRows(
            new List<Model_WorkflowScreenshotWorkflowSummary>
            {
                CreateScreenshotWorkflow("Add container"),
                CreateScreenshotWorkflow("Receive material"),
            });
        var selected = Helper_WorkflowScreenshotManagementView.FindRow(first, "Receive material");

        var refreshed = Helper_WorkflowScreenshotManagementView.ProjectRows(
            new List<Model_WorkflowScreenshotWorkflowSummary>
            {
                CreateScreenshotWorkflow("Add container"),
                CreateScreenshotWorkflow("Receive material"),
                CreateVideoWorkflow("Scan video"),
            });
        var kept = Helper_WorkflowScreenshotManagementView.FindRow(refreshed, selected!.Name);

        kept.Should().NotBeNull();
        kept!.Name.Should().Be("Receive material");
    }

    [Fact]
    public void RowAndStepRows_ShouldConvertToReadableText_WithoutTheRecordDumpOrTheFolderPath()
    {
        var row = Helper_WorkflowScreenshotManagementView.ProjectRow(CreateScreenshotWorkflow("Receive material"));
        var steps = Helper_WorkflowScreenshotManagementView.ProjectSteps(
            new List<Model_WorkflowScreenshotStepListRow>
            {
                new()
                {
                    StepNumber = 1,
                    FileName = "Receive material-001.png",
                    StepName = "Open receiving",
                    Trigger = Enum_WorkflowScreenshotCaptureTrigger.SessionStart,
                    CapturedAtUtc = FirstStepCaptured,
                },
                new()
                {
                    StepNumber = 2,
                    FileName = "Receive material-002.png",
                    StepName = null,
                    Trigger = Enum_WorkflowScreenshotCaptureTrigger.Manual,
                    CapturedAtUtc = FirstStepCaptured.AddMinutes(1),
                },
            });

        row.ToString().Should().Be($"Receive material · {row.SummaryText}");
        row.ToString().Should().NotContain("DirectoryPath").And.NotContain(@"C:\captures");
        steps[0].ToString().Should().Be("Step 01 · Open receiving · Receive material-001.png");
        steps[1].ToString().Should().Be("Step 02 · Receive material-002.png");
    }

    private static Model_WorkflowScreenshotWorkflowSummary CreateScreenshotWorkflow(string name) =>
        new()
        {
            Name = name,
            DirectoryPath = Path.Combine(@"C:\captures", name),
            CaptureMode = Enum_WorkflowScreenshotCaptureMode.Screenshots,
            Completion = Enum_WorkflowScreenshotWorkflowCompletion.Completed,
            StepCount = 4,
            LastActivityUtc = LastActivity,
            Notes = "Scan each rack before receiving.",
            ManifestFileName = $"{name}.json",
            ActivityFileName = $"{name}.activity.json",
            ControlsFileName = $"{name}.controls.json",
            ReviewFileName = $"{name}.review.json",
            AnnotationFileName = $"{name}.annotations.json",
            VideoFileName = $"{name}.mp4",
            HasManifest = true,
        };

    private static Model_WorkflowScreenshotWorkflowSummary CreateVideoWorkflow(string name) =>
        new()
        {
            Name = name,
            DirectoryPath = Path.Combine(@"C:\captures", name),
            CaptureMode = Enum_WorkflowScreenshotCaptureMode.Video,
            Completion = Enum_WorkflowScreenshotWorkflowCompletion.InProgress,
            VideoCount = 1,
            LastActivityUtc = LastActivity,
            ManifestFileName = $"{name}.json",
            VideoFileName = $"{name}.mp4",
            HasManifest = true,
        };

    private static Model_WorkflowScreenshotManagementRow CreateRow(string name, bool isVideo = false) =>
        new()
        {
            Name = name,
            CaptureModeText = isVideo ? "Video" : "Screenshots",
            CompletionText = "In progress",
            CountText = isVideo ? "1" : "4",
            LastActivityText = string.Empty,
            DirectoryPath = Path.Combine(@"C:\captures", name),
            HasManifest = true,
            IsVideo = isVideo,
        };
}
