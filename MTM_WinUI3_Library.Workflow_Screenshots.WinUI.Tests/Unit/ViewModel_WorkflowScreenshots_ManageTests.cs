using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit;

public sealed class ViewModel_WorkflowScreenshots_ManageTests
{
    [Fact]
    public async Task ReloadAsync_ShouldKeepTheSelectedWorkflowByExactName_AndSeedTheNotesDraft()
    {
        var service = RecordingService.Create()
            .WithWorkflow("Receive material", notes: "Scan each rack before receiving.")
            .WithWorkflow("Scan video", Enum_WorkflowScreenshotCaptureMode.Video, videoCount: 1);
        using var viewModel = CreateViewModel(service);

        await viewModel.ReloadAsync();

        viewModel.Rows.Should().HaveCount(2);
        viewModel.SelectedWorkflow = viewModel.Rows[0];
        viewModel.DraftNotes.Should().Be("Scan each rack before receiving.");
        viewModel.SelectedDetail!.FolderPath.Should().Be(Path.Combine("captures", "Receive material"));

        await viewModel.ReloadAsync();

        viewModel.SelectedWorkflow.Should().NotBeNull();
        viewModel.SelectedWorkflow!.Name.Should().Be("Receive material");
        viewModel.DraftNotes.Should().Be("Scan each rack before receiving.");
        viewModel.SelectedDetail!.FolderPath.Should().Be(Path.Combine("captures", "Receive material"));
    }

    [Fact]
    public async Task Commands_ShouldDispatchThroughTheSharedManagementCommands_AndNeverBypassThem()
    {
        var service = RecordingService.Create()
            .WithWorkflow("Receive material", notes: "Scan each rack.")
            .WithStep("Open receiving")
            .WithStep("Select rack A-12");
        using var viewModel = CreateViewModel(service);
        await viewModel.ReloadAsync();
        viewModel.SelectedWorkflow = viewModel.Rows.Single();
        var name = viewModel.SelectedWorkflow!.Name;

        await viewModel.ResumeCaptureCommand.ExecuteAsync(null);
        await viewModel.OpenReviewCommand.ExecuteAsync(null);
        await viewModel.OpenFolderCommand.ExecuteAsync(null);
        await viewModel.OpenStepEditorCommand.ExecuteAsync(null);
        viewModel.DraftStepName = "Change the label";
        await viewModel.SaveStepNameCommand.ExecuteAsync(null);
        viewModel.DraftNotes = "Updated notes";
        await viewModel.SaveNotesCommand.ExecuteAsync(null);
        viewModel.PrepareDetails();
        viewModel.DetailsNotes = "Updated details notes";
        await viewModel.CommitDetailsAsync();
        viewModel.PrepareRename();
        await viewModel.CommitRenameAsync("Renamed material");
        await viewModel.ManageWorkflowsCommand.ExecuteAsync(null);
        viewModel.PrepareDelete();
        await viewModel.ConfirmDeleteAsync();

        service.Calls.Should().Contain(call => call == $"ResumeWorkflowAsync:{name}");
        service.Calls.Should().Contain(call => call == $"OpenReviewAsync:{name}");
        service.Calls.Should().Contain(call => call == $"OpenWorkflowFolderAsync:{name}");
        service.Calls.Should().Contain(call => call == $"ListWorkflowStepsAsync:{name}");
        service.Calls.Should().Contain(call => call == $"EditWorkflowStepsAsync:{name}:0:Rename:Change the label:False");
        service.Calls.Should().Contain(call => call == $"EditWorkflowDetailsAsync:{name}::Updated notes:");
        service.Calls.Should().Contain(call => call == $"EditWorkflowDetailsAsync:{name}:{name}:Updated details notes:InProgress");
        service.Calls.Should().Contain(call => call == $"RenameWorkflowAsync:{name}:Renamed material");
        service.Calls.Should().Contain("OpenManagementWindow");
        service.Calls.Should().Contain(call => call == "DeleteWorkflowAsync:Renamed material");

        var missingWorkflowService = RecordingService.Create().WithWorkflow("Removed flow");
        using var secondViewModel = CreateViewModel(missingWorkflowService);
        await secondViewModel.ReloadAsync();
        secondViewModel.SelectedWorkflow = secondViewModel.Rows.Single();
        missingWorkflowService.RemoveWorkflowQuietly("Removed flow");

        await secondViewModel.OpenFolderCommand.ExecuteAsync(null);

        missingWorkflowService.Calls.Should().BeEmpty();
        secondViewModel.Error!.Text.Should().Be(
            "TargetMissing: The workflow \"Removed flow\" was not found.");
    }

    [Fact]
    public async Task IsCapturing_ShouldLockEveryCommand_RefuseDispatches_AndReEnableOnTheNextStateChange()
    {
        var service = RecordingService.Create()
            .WithWorkflow("Receive material", notes: "Scan each rack.")
            .WithStep("Open receiving")
            .WithStep("Select rack A-12");
        using var viewModel = CreateViewModel(service);
        await viewModel.ReloadAsync();
        viewModel.SelectedWorkflow = viewModel.Rows.Single();
        await viewModel.OpenStepEditorCommand.ExecuteAsync(null);

        viewModel.ResumeCaptureCommand.CanExecute(null).Should().BeTrue();
        viewModel.OpenReviewCommand.CanExecute(null).Should().BeTrue();
        viewModel.OpenFolderCommand.CanExecute(null).Should().BeTrue();
        viewModel.ManageWorkflowsCommand.CanExecute(null).Should().BeTrue();
        viewModel.SaveNotesCommand.CanExecute(null).Should().BeTrue();
        viewModel.OpenStepEditorCommand.CanExecute(null).Should().BeTrue();
        viewModel.SaveStepNameCommand.CanExecute(null).Should().BeTrue();
        viewModel.MoveStepDownCommand.CanExecute(null).Should().BeTrue();

        service.IsCapturing = true;
        service.RaiseStateChanged();

        viewModel.IsPaused.Should().BeTrue();
        viewModel.ResumeCaptureCommand.CanExecute(null).Should().BeFalse();
        viewModel.OpenReviewCommand.CanExecute(null).Should().BeFalse();
        viewModel.OpenFolderCommand.CanExecute(null).Should().BeFalse();
        viewModel.ManageWorkflowsCommand.CanExecute(null).Should().BeFalse();
        viewModel.SaveNotesCommand.CanExecute(null).Should().BeFalse();
        viewModel.OpenStepEditorCommand.CanExecute(null).Should().BeFalse();
        viewModel.SaveStepNameCommand.CanExecute(null).Should().BeFalse();
        viewModel.MoveStepUpCommand.CanExecute(null).Should().BeFalse();
        viewModel.MoveStepDownCommand.CanExecute(null).Should().BeFalse();

        var callsBeforeDispatch = service.Calls.Count;
        await viewModel.ResumeCaptureCommand.ExecuteAsync(null);

        viewModel.Error.Should().NotBeNull();
        viewModel.Error!.Text.Should().Be(
            $"SessionActive: {Service_WorkflowScreenshotManagementCommands.SessionActiveMessage}");
        service.Calls.Should().HaveCount(callsBeforeDispatch);

        service.IsCapturing = false;
        service.RaiseStateChanged();

        viewModel.IsPaused.Should().BeFalse();
        viewModel.ResumeCaptureCommand.CanExecute(null).Should().BeTrue();
        viewModel.OpenReviewCommand.CanExecute(null).Should().BeTrue();
        viewModel.OpenFolderCommand.CanExecute(null).Should().BeTrue();
        viewModel.ManageWorkflowsCommand.CanExecute(null).Should().BeTrue();
        viewModel.SaveNotesCommand.CanExecute(null).Should().BeTrue();
        viewModel.OpenStepEditorCommand.CanExecute(null).Should().BeTrue();
        viewModel.SaveStepNameCommand.CanExecute(null).Should().BeTrue();
        viewModel.MoveStepDownCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task NotesEditingState_ShouldStartOnEditNotes_AndResetOnCancelAndSuccessfulSave()
    {
        var service = RecordingService.Create()
            .WithWorkflow("Receive material", notes: "Scan each rack before receiving.");
        using var viewModel = CreateViewModel(service);
        await viewModel.ReloadAsync();
        viewModel.SelectedWorkflow = viewModel.Rows.Single();

        viewModel.IsEditingNotes.Should().BeFalse();
        viewModel.NotesDisplayVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Visible);
        viewModel.NotesEditorVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Collapsed);

        viewModel.BeginEditNotesCommand.Execute(null);
        viewModel.IsEditingNotes.Should().BeTrue();
        viewModel.NotesDisplayVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Collapsed);
        viewModel.NotesEditorVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Visible);

        viewModel.DraftNotes = "Discarded edit";
        viewModel.CancelNotesCommand.Execute(null);
        viewModel.IsEditingNotes.Should().BeFalse();
        viewModel.DraftNotes.Should().Be("Scan each rack before receiving.");

        viewModel.BeginEditNotesCommand.Execute(null);
        viewModel.DraftNotes = "Updated notes";
        await viewModel.SaveNotesCommand.ExecuteAsync(null);
        viewModel.IsEditingNotes.Should().BeFalse();
        viewModel.DetailNotesText.Should().Be("Updated notes");
    }

    [Fact]
    public async Task ReloadAsync_ShouldKeepAnOpenNotesDraft_ForTheSameWorkflow_AndResetItForAnotherSelection()
    {
        var service = RecordingService.Create()
            .WithWorkflow("Receive material", notes: "Scan each rack before receiving.")
            .WithWorkflow("Print Single Rack Label", notes: "Check the printer first.");
        using var viewModel = CreateViewModel(service);
        await viewModel.ReloadAsync();
        viewModel.SelectedWorkflow = viewModel.Rows.Single(row => row.Name == "Receive material");
        viewModel.BeginEditNotesCommand.Execute(null);
        viewModel.DraftNotes = "Typed before a reload";

        await viewModel.ReloadAsync();

        viewModel.IsEditingNotes.Should().BeTrue();
        viewModel.DraftNotes.Should().Be("Typed before a reload");
        viewModel.HasUnsavedNotes.Should().BeTrue();

        viewModel.SelectedWorkflow = viewModel.Rows.Single(row => row.Name == "Print Single Rack Label");

        viewModel.IsEditingNotes.Should().BeFalse();
        viewModel.DraftNotes.Should().Be("Check the printer first.");
        viewModel.HasUnsavedNotes.Should().BeFalse();
    }

    [Fact]
    public async Task ActivationReloadPolicy_ShouldSkipLossOfActivationAndAnyEditInProgress()
    {
        var service = RecordingService.Create()
            .WithWorkflow("Receive material", notes: "Scan each rack before receiving.")
            .WithStep("Open receiving");
        using var viewModel = CreateViewModel(service);
        await viewModel.ReloadAsync();
        viewModel.SelectedWorkflow = viewModel.Rows.Single();

        viewModel.ShouldReloadOnActivation(isActive: false).Should().BeFalse();
        viewModel.ShouldReloadOnActivation(isActive: true).Should().BeTrue();

        viewModel.BeginEditNotesCommand.Execute(null);
        viewModel.ShouldReloadOnActivation(isActive: true).Should().BeFalse();
        viewModel.DraftNotes = "Unsaved edit";
        viewModel.CancelNotesCommand.Execute(null);
        viewModel.ShouldReloadOnActivation(isActive: true).Should().BeTrue();

        viewModel.DraftNotes = "Typed but not saved";
        viewModel.ShouldReloadOnActivation(isActive: true).Should().BeFalse();
        viewModel.CancelNotesCommand.Execute(null);
        viewModel.ShouldReloadOnActivation(isActive: true).Should().BeTrue();

        await viewModel.OpenStepEditorCommand.ExecuteAsync(null);
        viewModel.ShouldReloadOnActivation(isActive: true).Should().BeFalse();
        viewModel.CloseStepEditorCommand.Execute(null);
        viewModel.ShouldReloadOnActivation(isActive: true).Should().BeTrue();

        viewModel.IsBusy = true;
        viewModel.ShouldReloadOnActivation(isActive: true).Should().BeFalse();
    }

    [Fact]
    public async Task StepEditorPresentation_ShouldUseTheFullWidthState_WithTitlePositionAndRestoredFooter()
    {
        var service = RecordingService.Create()
            .WithWorkflow("Receive material")
            .WithStep("Open receiving")
            .WithStep("Select rack A-12");
        using var viewModel = CreateViewModel(service);
        await viewModel.ReloadAsync();
        viewModel.SelectedWorkflow = viewModel.Rows.Single();

        await viewModel.OpenStepEditorCommand.ExecuteAsync(null);

        viewModel.StepEditorVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Visible);
        viewModel.ListPanelVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Collapsed);
        viewModel.WorkflowDetailCardVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Collapsed);
        viewModel.WorkflowFooterVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Collapsed);
        viewModel.StepEditorTitle.Should().Be("Edit steps — Receive material");
        viewModel.StepPositionText.Should().Be("Step 01 of 2 · Open receiving");

        viewModel.CloseStepEditorCommand.Execute(null);

        viewModel.StepEditorVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Collapsed);
        viewModel.ListPanelVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Visible);
        viewModel.WorkflowDetailCardVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Visible);
        viewModel.WorkflowFooterVisibility.Should().Be(Microsoft.UI.Xaml.Visibility.Visible);
    }

    [Fact]
    public async Task ActionRow_ShouldReflectGuideOrderLabelsAndEnableRules_ForIdleVideoDiagnosticAndEmptySelection()
    {
        var service = RecordingService.Create()
            .WithWorkflow("Receive material")
            .WithWorkflow("Scan video", Enum_WorkflowScreenshotCaptureMode.Video, videoCount: 1)
            .WithWorkflow("Broken flow", diagnostics: new[] { "The manifest could not be read." })
            .WithWorkflow("Legacy flow", hasManifest: false);
        using var viewModel = CreateViewModel(service);
        await viewModel.ReloadAsync();

        viewModel.SelectedWorkflow = viewModel.Rows.Single(row => row.Name == "Receive material");
        viewModel.Actions.Select(action => action.Label).Should().Equal(
            "Resume capture",
            "Open review",
            "Rename…",
            "Edit steps…",
            "Edit details…",
            "Delete…",
            "Open folder",
            "Manage workflows…");
        viewModel.Actions.Should().OnlyContain(action => action.IsEnabled);

        viewModel.SelectedWorkflow = viewModel.Rows.Single(row => row.Name == "Scan video");
        IsEnabled("Resume capture").Should().BeFalse();
        IsEnabled("Open review").Should().BeFalse();
        IsEnabled("Edit steps…").Should().BeFalse();
        IsEnabled("Rename…").Should().BeTrue();
        IsEnabled("Edit details…").Should().BeTrue();
        IsEnabled("Delete…").Should().BeTrue();
        IsEnabled("Open folder").Should().BeTrue();
        IsEnabled("Manage workflows…").Should().BeTrue();

        viewModel.SelectedWorkflow = viewModel.Rows.Single(row => row.Name == "Broken flow");
        PerWorkflowEnabled().Should().Equal("Open folder");

        viewModel.SelectedWorkflow = viewModel.Rows.Single(row => row.Name == "Legacy flow");
        PerWorkflowEnabled().Should().Equal("Open folder");

        viewModel.SelectedWorkflow = null;
        PerWorkflowEnabled().Should().BeEmpty();
        IsEnabled("Manage workflows…").Should().BeTrue();

        bool IsEnabled(string label) => viewModel.Actions.Single(action => action.Label == label).IsEnabled;
        IEnumerable<string> PerWorkflowEnabled() =>
            viewModel.Actions.Where(action => action.IsEnabled && action.Label != "Manage workflows…").Select(a => a.Label);
    }

    [Fact]
    public async Task StepEditorCommands_ShouldMoveRenameAndDeleteThroughTheSharedLayer_WithBoundsSelectionAndAnnouncements()
    {
        var service = RecordingService.Create()
            .WithWorkflow("Receive material", notes: "Scan each rack.")
            .WithStep("Open receiving")
            .WithStep("Select rack A-12");
        using var viewModel = CreateViewModel(service);
        await viewModel.ReloadAsync();
        viewModel.SelectedWorkflow = viewModel.Rows.Single();

        await viewModel.OpenStepEditorCommand.ExecuteAsync(null);

        viewModel.Steps.Should().HaveCount(2);
        viewModel.SelectedStep!.StepNumber.Should().Be(1);
        viewModel.DraftStepName.Should().Be("Open receiving");
        viewModel.MoveStepUpCommand.CanExecute(null).Should().BeFalse();
        viewModel.MoveStepDownCommand.CanExecute(null).Should().BeTrue();
        viewModel.SaveStepNameCommand.CanExecute(null).Should().BeTrue();

        viewModel.DraftStepName = "Renamed open receiving";
        await viewModel.SaveStepNameCommand.ExecuteAsync(null);

        service.Calls.Should().Contain("EditWorkflowStepsAsync:Receive material:0:Rename:Renamed open receiving:False");
        viewModel.SelectedWorkflow!.Name.Should().Be("Receive material");
        viewModel.Steps[0].StepName.Should().Be("Renamed open receiving");
        viewModel.SelectedStep!.StepName.Should().Be("Renamed open receiving");
        viewModel.StatusAnnouncement.Should().Be("Step name saved.");

        viewModel.SelectedStep = viewModel.Steps[1];
        viewModel.MoveStepDownCommand.CanExecute(null).Should().BeFalse();
        viewModel.MoveStepUpCommand.CanExecute(null).Should().BeTrue();

        await viewModel.MoveStepUpCommand.ExecuteAsync(null);

        service.Calls.Should().Contain("EditWorkflowStepsAsync:Receive material:1:MoveUp::False");
        viewModel.SelectedStep!.StepNumber.Should().Be(1);
        viewModel.SelectedStep.StepName.Should().Be("Select rack A-12");
        viewModel.Steps.Select(step => step.StepName).Should().Equal("Select rack A-12", "Renamed open receiving");
        viewModel.StatusAnnouncement.Should().Be("Step moved to position 1.");

        viewModel.SelectedStep = viewModel.Steps[1];
        await viewModel.MoveStepDownCommand.ExecuteAsync(null);
        service.Calls.Should().NotContain("EditWorkflowStepsAsync:Receive material:1:MoveDown::False");

        viewModel.SelectedStep = viewModel.Steps[0];
        viewModel.PrepareDeleteStep();
        await viewModel.ConfirmDeleteStepAsync();

        service.Calls.Should().Contain("EditWorkflowStepsAsync:Receive material:0:Delete::True");
        service.LastStepEditRequest!.Confirmed.Should().BeTrue();
        viewModel.Steps.Should().ContainSingle();
        viewModel.SelectedWorkflow!.Name.Should().Be("Receive material");
        viewModel.StatusAnnouncement.Should().Be("Step deleted.");
    }


    [Fact]
    public async Task RenameDetailsDeleteAndNotes_ShouldCommitOnceKeepDraftsOnRefusalAndSelectTheRightRow()
    {
        var service = RecordingService.Create()
            .WithWorkflow("Add container")
            .WithWorkflow("Receive material", notes: "Scan each rack before receiving.")
            .WithWorkflow("Print Single Rack Label");
        using var viewModel = CreateViewModel(service);
        await viewModel.ReloadAsync();
        viewModel.SelectedWorkflow = viewModel.Rows.Single(row => row.Name == "Receive material");

        viewModel.PrepareRename();
        viewModel.RenameDraft.Should().Be("Receive material");
        viewModel.RenameDraft = "receive material";
        viewModel.RenameValidation.CanSubmit.Should().BeTrue();
        viewModel.RenameDraft = "bad/name";
        viewModel.RenameValidation.CanSubmit.Should().BeFalse();
        viewModel.RenameDraft = "Renamed material";
        (await viewModel.CommitRenameAsync(viewModel.RenameDraft)).Should().BeTrue();
        service.Calls.Should().ContainSingle(call => call == "RenameWorkflowAsync:Receive material:Renamed material");
        viewModel.SelectedWorkflow!.Name.Should().Be("Renamed material");
        viewModel.StatusAnnouncement.Should().Be("Renamed workflow to Renamed material.");

        service.Calls.Clear();
        service.ManagementResult = Model_WorkflowScreenshotManagementResult.Fail("SameName", "That name already exists.");
        viewModel.PrepareRename();
        viewModel.RenameDraft = "Add container";
        (await viewModel.CommitRenameAsync(viewModel.RenameDraft)).Should().BeFalse();
        service.Calls.Should().ContainSingle(call => call == "RenameWorkflowAsync:Renamed material:Add container");
        viewModel.RenameError.Should().NotBeNull();
        viewModel.RenameError!.Text.Should().Be("SameName: That name already exists.");
        viewModel.Error.Should().BeNull();
        viewModel.RenameDraft.Should().Be("Add container");
        viewModel.SelectedWorkflow!.Name.Should().Be("Renamed material");

        service.ManagementResult = Model_WorkflowScreenshotManagementResult.Ok();
        service.Calls.Clear();
        viewModel.PrepareDetails();
        viewModel.DetailsDisplayName.Should().Be("Renamed material");
        viewModel.DetailsNotes.Should().Be("Scan each rack before receiving.");
        viewModel.DetailsCaptureModeText.Should().Be("Screenshots");
        viewModel.DetailsCompletionIndex = 1;
        viewModel.DetailsDisplayName = "Receiving";
        viewModel.DetailsNotes = "Updated notes";
        (await viewModel.CommitDetailsAsync()).Should().BeTrue();
        service.Calls.Should().ContainSingle(call =>
            call == "EditWorkflowDetailsAsync:Renamed material:Receiving:Updated notes:Completed");
        viewModel.SelectedWorkflow!.Name.Should().Be("Receiving");
        viewModel.DetailNotesText.Should().Be("Updated notes");
        viewModel.StatusAnnouncement.Should().Be("Workflow details saved.");

        service.Calls.Clear();
        viewModel.PrepareDetails();
        viewModel.DetailsDisplayName = "bad/name";
        service.ManagementResult = Model_WorkflowScreenshotManagementResult.Fail("InvalidName", "Invalid workflow name.");
        (await viewModel.CommitDetailsAsync()).Should().BeFalse();
        viewModel.DetailsNameError.Should().Be("Invalid workflow name.");
        viewModel.DetailsError!.Text.Should().Be("InvalidName: Invalid workflow name.");
        viewModel.Error.Should().BeNull();

        service.ManagementResult = Model_WorkflowScreenshotManagementResult.Ok();
        service.Calls.Clear();
        viewModel.PrepareDelete();
        viewModel.DeleteWorkflowName.Should().Be("Receiving");
        viewModel.DeleteFolderPath.Should().Be(Path.Combine("captures", "Receiving"));
        viewModel.CancelDelete();
        viewModel.DeleteWorkflowName.Should().BeEmpty();
        service.Calls.Should().BeEmpty();

        viewModel.PrepareDelete();
        (await viewModel.ConfirmDeleteAsync()).Should().BeTrue();
        service.Calls.Should().Contain("DeleteWorkflowAsync:Receiving");
        service.LastConfirmation!.Action.Should().Be(Model_WorkflowScreenshotDestructiveRequest.DeleteAction);
        service.LastConfirmation.WorkflowName.Should().Be("Receiving");
        service.LastConfirmation.ExpectedFolderPath.Should().Be(Path.Combine("captures", "Receiving"));
        service.LastConfirmation.Confirmed.Should().BeTrue();
        viewModel.SelectedWorkflow!.Name.Should().Be("Print Single Rack Label");
        viewModel.StatusAnnouncement.Should().Be("Deleted workflow Receiving.");

        service.ManagementResult = Model_WorkflowScreenshotManagementResult.Fail("DeleteFailed", "The folder is locked.");
        viewModel.PrepareDelete();
        (await viewModel.ConfirmDeleteAsync()).Should().BeFalse();
        viewModel.SelectedWorkflow!.Name.Should().Be("Print Single Rack Label");
        viewModel.DeleteError!.Text.Should().Be("DeleteFailed: The folder is locked.");
        viewModel.Error.Should().BeNull();
    }

    [Fact]
    public async Task ErrorsAndDispose_ShouldPreserveDraftsProjectRefusalsAndIgnorePostedCallbacksAfterClose()
    {
        var service = RecordingService.Create()
            .WithWorkflow("Receive material", notes: "Saved notes");
        using var viewModel = CreateViewModel(service);
        await viewModel.ReloadAsync();
        viewModel.SelectedWorkflow = viewModel.Rows.Single();

        viewModel.SearchQuery = "rec";
        viewModel.DraftNotes = "Typed notes";
        viewModel.PrepareRename();
        viewModel.RenameDraft = "bad/name";
        service.ManagementResult = Model_WorkflowScreenshotManagementResult.Fail("InvalidName", "Enter a workflow name.");
        (await viewModel.CommitRenameAsync(viewModel.RenameDraft)).Should().BeFalse();

        viewModel.RenameError!.Text.Should().Be("InvalidName: Enter a workflow name.");
        viewModel.Error.Should().BeNull();
        viewModel.DraftNotes.Should().Be("Typed notes");
        viewModel.SearchQuery.Should().Be("rec");
        viewModel.SelectedWorkflow!.Name.Should().Be("Receive material");
        viewModel.RenameDraft.Should().Be("bad/name");

        viewModel.DismissError();
        viewModel.Error.Should().BeNull();
        viewModel.DraftNotes.Should().Be("Typed notes");
        viewModel.SelectedWorkflow!.Name.Should().Be("Receive material");

        viewModel.DraftNotes = "Saved from editor";
        service.ManagementResult = Model_WorkflowScreenshotManagementResult.Fail("SaveFailed", "The notes could not be saved.");
        await viewModel.SaveNotesCommand.ExecuteAsync(null);
        viewModel.Error!.Text.Should().Be("SaveFailed: The notes could not be saved.");
        viewModel.DraftNotes.Should().Be("Saved from editor");
        viewModel.DismissError();
        viewModel.Error.Should().BeNull();

        service.ManagementResult = Model_WorkflowScreenshotManagementResult.Ok();
        await viewModel.SaveNotesCommand.ExecuteAsync(null);
        viewModel.Error.Should().BeNull();

        var posted = new List<Action>();
        var dispatcherService = RecordingService.Create().WithWorkflow("Receive material");
        var dispatcherViewModel = new ViewModel_WorkflowScreenshots_Manage(
            new Service_WorkflowScreenshotManagementCommands(dispatcherService),
            dispatcherService);
        await dispatcherViewModel.ReloadAsync();
        dispatcherViewModel.SelectedWorkflow = dispatcherViewModel.Rows.Single();
        dispatcherViewModel.AttachDispatcher(action => posted.Add(action));
        dispatcherService.IsCapturing = true;
        dispatcherService.RaiseStateChanged();
        posted.Should().HaveCount(1);
        dispatcherViewModel.IsPaused.Should().BeFalse();

        dispatcherViewModel.Dispose();
        posted[0]();
        dispatcherViewModel.IsPaused.Should().BeFalse();
        dispatcherService.IsCapturing = false;
        dispatcherService.RaiseStateChanged();
        posted.Should().HaveCount(1);
    }

    private static ViewModel_WorkflowScreenshots_Manage CreateViewModel(RecordingService service) =>
        new(new Service_WorkflowScreenshotManagementCommands(service), service);

    private sealed class RecordingService : IService_WorkflowScreenshotService
    {
        private readonly List<Model_WorkflowScreenshotWorkflowSummary> _workflows = [];
        private readonly List<Model_WorkflowScreenshotStepListRow> _steps = [];

        public bool IsCapturing { get; set; }

        public bool ApplyMutations { get; set; } = true;

        public Model_WorkflowScreenshotManagementResult ManagementResult { get; set; } =
            Model_WorkflowScreenshotManagementResult.Ok();

        public Model_WorkflowScreenshotStepListResult? StepListFailure { get; set; }

        public List<string> Calls { get; } = [];

        public int ListWorkflowsCalls { get; private set; }

        public Model_WorkflowScreenshotStepEditRequest? LastStepEditRequest { get; private set; }

        public Model_WorkflowScreenshotDestructiveRequest? LastConfirmation { get; private set; }

        public string? ActiveWorkflowName => null;

        public int ActiveStepCount => 0;

        public string? LastError => null;

        public Enum_WorkflowScreenshotCaptureOutcome? LastStepOutcome => null;

        public bool HasPendingWorkflowCompletion => false;

        public string? PendingWorkflowCompletionStepName => null;

        public Model_WorkflowScreenshotCaptureResult? LastSavedCapture => null;

        public string HotkeyStatus => string.Empty;

        public Model_WorkflowScreenshotSettings CurrentSettings => new();

        public event EventHandler? StateChanged;

        public static RecordingService Create() => new();

        public RecordingService WithWorkflow(
            string name,
            Enum_WorkflowScreenshotCaptureMode mode = Enum_WorkflowScreenshotCaptureMode.Screenshots,
            string? notes = null,
            bool hasManifest = true,
            IReadOnlyList<string>? diagnostics = null,
            int stepCount = 0,
            int videoCount = 0,
            Enum_WorkflowScreenshotWorkflowCompletion completion = Enum_WorkflowScreenshotWorkflowCompletion.InProgress)
        {
            _workflows.Add(new Model_WorkflowScreenshotWorkflowSummary
            {
                Name = name,
                DirectoryPath = Path.Combine("captures", name),
                CaptureMode = mode,
                Completion = completion,
                StepCount = stepCount,
                VideoCount = videoCount,
                LastActivityUtc = new DateTimeOffset(2026, 1, 2, 15, 30, 0, TimeSpan.Zero),
                Notes = notes,
                ManifestFileName = $"{name}.json",
                ActivityFileName = $"{name}.activity.json",
                ControlsFileName = $"{name}.controls.json",
                ReviewFileName = $"{name}.review.json",
                AnnotationFileName = $"{name}.annotations.json",
                VideoFileName = mode == Enum_WorkflowScreenshotCaptureMode.Video ? $"{name}.mp4" : string.Empty,
                HasManifest = hasManifest,
                Diagnostics = diagnostics ?? [],
            });
            return this;
        }

        public RecordingService WithStep(string stepName)
        {
            var number = _steps.Count + 1;
            _steps.Add(new Model_WorkflowScreenshotStepListRow
            {
                StepNumber = number,
                FileName = $"Workflow-{number:000}.png",
                StepName = stepName,
                Trigger = number == 1
                    ? Enum_WorkflowScreenshotCaptureTrigger.SessionStart
                    : Enum_WorkflowScreenshotCaptureTrigger.WorkflowStep,
                CapturedAtUtc = new DateTimeOffset(2026, 1, 2, 14, 10, 0, TimeSpan.Zero).AddMinutes(number),
            });
            return this;
        }

        public void RaiseStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);

        public void RemoveWorkflowQuietly(string name) =>
            _workflows.RemoveAll(workflow => string.Equals(workflow.Name, name, StringComparison.Ordinal));

        public void Attach(Microsoft.UI.Xaml.Window hostWindow)
        {
        }

        public void OpenInitializeWindow()
        {
        }

        public void ApplySettings()
        {
        }

        public Task<Model_WorkflowScreenshotSessionStartResult> StartSessionAsync(
            string workflowName,
            bool startOver = false,
            Model_WorkflowScreenshotDestructiveRequest? confirmation = null) =>
            Task.FromResult(new Model_WorkflowScreenshotSessionStartResult(false, "not used", null, null));

        public Task StopSessionAsync() => Task.CompletedTask;

        public Task<bool> CaptureNowAsync(string? stepName = null) => Task.FromResult(false);

        public Task NotifyWorkflowStepAsync(string stepName, bool isWorkflowComplete = false) => Task.CompletedTask;

        public Task<Model_WorkflowScreenshotStepOutcome> RetryFinalStepAsync() =>
            Task.FromResult(new Model_WorkflowScreenshotStepOutcome(
                Enum_WorkflowScreenshotCaptureOutcome.Inactive,
                null,
                null));

        public Task FinishWorkflowIncompleteAsync() => Task.CompletedTask;

        public void RecordAppLogEvent(
            string severity,
            string message,
            string? context = null,
            IReadOnlyDictionary<string, object?>? properties = null,
            Exception? exception = null)
        {
        }

        public Model_WorkflowScreenshotWorkspaceState GetWorkspaceState(string? workflowName) =>
            new(false, null, string.Empty, string.Empty, workflowName ?? string.Empty, true, string.Empty, null, false);

        public Model_WorkflowScreenshotRepoRootResolution ResolveRepoRoot() =>
            new(null, "Test", string.Empty);

        public Model_WorkflowScreenshotWorkflowListResult ListWorkflows()
        {
            ListWorkflowsCalls++;
            return new Model_WorkflowScreenshotWorkflowListResult { Workflows = _workflows.ToList() };
        }

        public Task<Model_WorkflowScreenshotManagementResult> ResumeWorkflowAsync(string workflowName)
        {
            Calls.Add($"ResumeWorkflowAsync:{workflowName}");
            return Task.FromResult(ManagementResult);
        }

        public Task<Model_WorkflowScreenshotManagementResult> RenameWorkflowAsync(string workflowName, string newName)
        {
            Calls.Add($"RenameWorkflowAsync:{workflowName}:{newName}");
            if (ManagementResult.Success && ApplyMutations)
            {
                var index = IndexOf(workflowName);
                if (index >= 0)
                {
                    var source = _workflows[index];
                    _workflows[index] = Copy(
                        source,
                        name: newName,
                        directoryPath: Path.Combine(Path.GetDirectoryName(source.DirectoryPath) ?? string.Empty, newName));
                }
            }

            return Task.FromResult(ManagementResult);
        }

        public Task<Model_WorkflowScreenshotManagementResult> DeleteWorkflowAsync(string workflowName) =>
            DeleteWorkflowAsync(workflowName, confirmation: null);

        public Task<Model_WorkflowScreenshotManagementResult> DeleteWorkflowAsync(
            string workflowName,
            Model_WorkflowScreenshotDestructiveRequest? confirmation)
        {
            LastConfirmation = confirmation;
            Calls.Add($"DeleteWorkflowAsync:{workflowName}");
            if (ManagementResult.Success && ApplyMutations)
            {
                RemoveWorkflowQuietly(workflowName);
            }

            return Task.FromResult(ManagementResult);
        }

        public Task<Model_WorkflowScreenshotManagementResult> EditWorkflowStepsAsync(
            string workflowName,
            Model_WorkflowScreenshotStepEditRequest request)
        {
            LastStepEditRequest = request;
            Calls.Add(
                $"EditWorkflowStepsAsync:{workflowName}:{request.StepIndex}:{request.Operation}:{request.NewStepName}:{request.Confirmed}");
            if (ManagementResult.Success && ApplyMutations)
            {
                ApplyStepOperation(request);
            }

            return Task.FromResult(ManagementResult);
        }

        public Task<Model_WorkflowScreenshotStepListResult> ListWorkflowStepsAsync(string workflowName)
        {
            Calls.Add($"ListWorkflowStepsAsync:{workflowName}");
            return Task.FromResult(
                StepListFailure ?? Model_WorkflowScreenshotStepListResult.Ok(workflowName, _steps.ToList()));
        }

        public Task<Model_WorkflowScreenshotManagementResult> EditWorkflowDetailsAsync(
            string workflowName,
            string? newName,
            string? notes,
            Enum_WorkflowScreenshotWorkflowCompletion? completion)
        {
            Calls.Add($"EditWorkflowDetailsAsync:{workflowName}:{newName}:{notes}:{completion}");
            if (ManagementResult.Success && ApplyMutations)
            {
                var index = IndexOf(workflowName);
                if (index >= 0)
                {
                    var source = _workflows[index];
                    var targetName = string.IsNullOrWhiteSpace(newName) ? source.Name : newName.Trim();
                    _workflows[index] = Copy(
                        source,
                        name: targetName,
                        directoryPath: string.Equals(targetName, source.Name, StringComparison.Ordinal)
                            ? source.DirectoryPath
                            : Path.Combine(Path.GetDirectoryName(source.DirectoryPath) ?? string.Empty, targetName),
                        notes: notes ?? source.Notes,
                        completion: completion ?? source.Completion);
                }
            }

            return Task.FromResult(ManagementResult);
        }

        public Task<Model_WorkflowScreenshotManagementResult> OpenReviewAsync(string workflowName)
        {
            Calls.Add($"OpenReviewAsync:{workflowName}");
            return Task.FromResult(ManagementResult);
        }

        public Task<Model_WorkflowScreenshotManagementResult> OpenWorkflowFolderAsync(string workflowName)
        {
            Calls.Add($"OpenWorkflowFolderAsync:{workflowName}");
            return Task.FromResult(ManagementResult);
        }

        public Model_WorkflowScreenshotManagementResult OpenManagementWindow()
        {
            Calls.Add("OpenManagementWindow");
            return ManagementResult;
        }

        private int IndexOf(string workflowName) =>
            _workflows.FindIndex(workflow => string.Equals(workflow.Name, workflowName, StringComparison.Ordinal));

        private void ApplyStepOperation(Model_WorkflowScreenshotStepEditRequest request)
        {
            if (request.StepIndex < 0 || request.StepIndex >= _steps.Count)
            {
                return;
            }

            var steps = _steps.ToList();
            if (string.Equals(request.Operation, Model_WorkflowScreenshotStepEditRequest.RenameOperation, StringComparison.Ordinal))
            {
                steps[request.StepIndex] = CopyStep(steps[request.StepIndex], request.NewStepName ?? string.Empty);
            }
            else if (string.Equals(request.Operation, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation, StringComparison.Ordinal)
                && request.StepIndex > 0)
            {
                (steps[request.StepIndex - 1], steps[request.StepIndex]) = (steps[request.StepIndex], steps[request.StepIndex - 1]);
            }
            else if (string.Equals(request.Operation, Model_WorkflowScreenshotStepEditRequest.MoveDownOperation, StringComparison.Ordinal)
                && request.StepIndex < steps.Count - 1)
            {
                (steps[request.StepIndex + 1], steps[request.StepIndex]) = (steps[request.StepIndex], steps[request.StepIndex + 1]);
            }
            else if (string.Equals(request.Operation, Model_WorkflowScreenshotStepEditRequest.DeleteOperation, StringComparison.Ordinal))
            {
                steps.RemoveAt(request.StepIndex);
            }

            _steps.Clear();
            for (var index = 0; index < steps.Count; index++)
            {
                _steps.Add(CopyStep(steps[index], steps[index].StepName ?? string.Empty, index + 1));
            }
        }

        private static Model_WorkflowScreenshotStepListRow CopyStep(
            Model_WorkflowScreenshotStepListRow source,
            string stepName,
            int? stepNumber = null) =>
            new()
            {
                StepNumber = stepNumber ?? source.StepNumber,
                FileName = source.FileName,
                StepName = stepName,
                Trigger = source.Trigger,
                CapturedAtUtc = source.CapturedAtUtc,
            };

        private static Model_WorkflowScreenshotWorkflowSummary Copy(
            Model_WorkflowScreenshotWorkflowSummary source,
            string? name = null,
            string? directoryPath = null,
            string? notes = null,
            Enum_WorkflowScreenshotWorkflowCompletion? completion = null) =>
            new()
            {
                Name = name ?? source.Name,
                DirectoryPath = directoryPath ?? source.DirectoryPath,
                CaptureMode = source.CaptureMode,
                Completion = completion ?? source.Completion,
                StepCount = source.StepCount,
                VideoCount = source.VideoCount,
                LastActivityUtc = source.LastActivityUtc,
                Notes = notes ?? source.Notes,
                IsLegacy = source.IsLegacy,
                ManifestFileName = source.ManifestFileName,
                ActivityFileName = source.ActivityFileName,
                ControlsFileName = source.ControlsFileName,
                ReviewFileName = source.ReviewFileName,
                AnnotationFileName = source.AnnotationFileName,
                VideoFileName = source.VideoFileName,
                HasManifest = source.HasManifest,
                Diagnostics = source.Diagnostics,
            };
    }
}

