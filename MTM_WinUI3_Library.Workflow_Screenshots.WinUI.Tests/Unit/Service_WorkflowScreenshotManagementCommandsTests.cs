using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit;

public sealed class Service_WorkflowScreenshotManagementCommandsTests
{
    [Fact]
    public async Task ResumeCaptureAsync_ShouldRefuseWithSessionActive_AndCallNothing_WhileACaptureSessionIsActive()
    {
        var service = SyntheticService.Create()
            .WithWorkflow("Print Single Rack Label")
            .WithCapturing(true);
        var commands = new Service_WorkflowScreenshotManagementCommands(service);

        var result = await commands.ResumeCaptureAsync("Print Single Rack Label");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("SessionActive");
        result.ErrorMessage.Should().Be(
            "A capture or recording session is active. Stop it before managing workflows.");
        service.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task ResumeCaptureAsync_ShouldCallResumeWorkflowAsyncOnce_WithTheExactName_AndReturnItsResultUnchanged()
    {
        var expected = Model_WorkflowScreenshotManagementResult.Ok("Print Single Rack Label");
        var service = SyntheticService.Create()
            .WithWorkflow("Print Single Rack Label")
            .WithManagementResult(expected);
        var commands = new Service_WorkflowScreenshotManagementCommands(service);

        var result = await commands.ResumeCaptureAsync("Print Single Rack Label");

        service.Calls.Should().Equal("ResumeWorkflowAsync:Print Single Rack Label");
        result.Should().BeSameAs(expected);
    }

    [Fact]
    public async Task OpenReviewAsync_ShouldCallOpenReviewWorkflowAsyncOnce_WithTheExactName()
    {
        var service = SyntheticService.Create().WithWorkflow("Print Single Rack Label");
        var commands = new Service_WorkflowScreenshotManagementCommands(service);

        var result = await commands.OpenReviewAsync("Print Single Rack Label");

        result.Should().BeSameAs(service.ManagementResult);
        service.Calls.Should().Equal("OpenReviewAsync:Print Single Rack Label");
    }

    [Fact]
    public async Task RenameAsync_ShouldCallRenameWorkflowAsyncOnce_WithTheExactNameAndNewName()
    {
        var service = SyntheticService.Create().WithWorkflow("Print Single Rack Label");
        var commands = new Service_WorkflowScreenshotManagementCommands(service);

        var result = await commands.RenameAsync("Print Single Rack Label", "Print Rack Label");

        result.Should().BeSameAs(service.ManagementResult);
        service.Calls.Should().Equal("RenameWorkflowAsync:Print Single Rack Label:Print Rack Label");
    }

    [Fact]
    public async Task ListStepsThenEditSteps_ShouldCallListWorkflowStepsThenEditWorkflowSteps_OnceEachWithTheExactRequest()
    {
        var service = SyntheticService.Create().WithWorkflow("Print Single Rack Label");
        var commands = new Service_WorkflowScreenshotManagementCommands(service);
        var request = new Model_WorkflowScreenshotStepEditRequest(0, Model_WorkflowScreenshotStepEditRequest.RenameOperation, "Scan label", Confirmed: false);

        var listed = await commands.ListStepsAsync("Print Single Rack Label");
        var edited = await commands.EditStepsAsync("Print Single Rack Label", request);

        listed.Should().BeSameAs(service.StepListResult);
        edited.Should().BeSameAs(service.ManagementResult);
        service.Calls.Should().Equal(
            "ListWorkflowStepsAsync:Print Single Rack Label",
            "EditWorkflowStepsAsync:Print Single Rack Label:0:Rename:Scan label:False");
        service.LastStepEditRequest.Should().Be(request);
    }

    [Fact]
    public async Task EditDetailsAsync_ShouldCallEditWorkflowDetailsAsyncOnce_WithTheSuppliedValues()
    {
        var service = SyntheticService.Create().WithWorkflow("Print Single Rack Label");
        var commands = new Service_WorkflowScreenshotManagementCommands(service);

        var result = await commands.EditDetailsAsync(
            "Print Single Rack Label",
            "Print Rack Label",
            "Synthetic notes",
            Enum_WorkflowScreenshotWorkflowCompletion.Completed);

        result.Should().BeSameAs(service.ManagementResult);
        service.Calls.Should().Equal(
            "EditWorkflowDetailsAsync:Print Single Rack Label:Print Rack Label:Synthetic notes:Completed");
    }

    [Fact]
    public async Task DeleteAsync_ShouldCallDeleteWorkflowAsyncOnce_WithTheConfirmedRequestNamingWorkflowAndFolder()
    {
        var service = SyntheticService.Create().WithWorkflow("Print Single Rack Label");
        var commands = new Service_WorkflowScreenshotManagementCommands(service);
        var confirmation = new Model_WorkflowScreenshotDestructiveRequest(
            Model_WorkflowScreenshotDestructiveRequest.DeleteAction,
            "Print Single Rack Label",
            Path.Combine("captures", "Print Single Rack Label"),
            Confirmed: true);

        var result = await commands.DeleteAsync("Print Single Rack Label", confirmation);

        result.Should().BeSameAs(service.ManagementResult);
        service.Calls.Should().Equal("DeleteWorkflowAsync:Print Single Rack Label");
        service.LastConfirmation.Should().BeSameAs(confirmation);
        service.LastConfirmation!.WorkflowName.Should().Be("Print Single Rack Label");
        service.LastConfirmation.ExpectedFolderPath.Should().Be(Path.Combine("captures", "Print Single Rack Label"));
        service.LastConfirmation.Confirmed.Should().BeTrue();
    }

    [Fact]
    public async Task OpenFolderAsync_ShouldCallOpenWorkflowFolderAsyncOnce_WithTheExactName()
    {
        var service = SyntheticService.Create().WithWorkflow("Print Single Rack Label");
        var commands = new Service_WorkflowScreenshotManagementCommands(service);

        var result = await commands.OpenFolderAsync("Print Single Rack Label");

        result.Should().BeSameAs(service.ManagementResult);
        service.Calls.Should().Equal("OpenWorkflowFolderAsync:Print Single Rack Label");
    }

    [Fact]
    public async Task ManageWorkflowsAsync_ShouldCallTheManagementEntryPointOnce()
    {
        var service = SyntheticService.Create();
        var commands = new Service_WorkflowScreenshotManagementCommands(service);

        var result = await commands.ManageWorkflowsAsync();

        result.Should().BeSameAs(service.ManagementResult);
        service.Calls.Should().Equal("OpenManagementWindow");
    }

    [Fact]
    public async Task ScreenshotOnlyCommands_ShouldRefuseAVideoWorkflow_WithoutCallingTheService()
    {
        var service = SyntheticService.Create()
            .WithWorkflow("Record rack", Enum_WorkflowScreenshotCaptureMode.Video);
        var commands = new Service_WorkflowScreenshotManagementCommands(service);
        var request = new Model_WorkflowScreenshotStepEditRequest(0, Model_WorkflowScreenshotStepEditRequest.RenameOperation, "Scan label");

        var resume = await commands.ResumeCaptureAsync("Record rack");
        var review = await commands.OpenReviewAsync("Record rack");
        var list = await commands.ListStepsAsync("Record rack");
        var edit = await commands.EditStepsAsync("Record rack", request);

        resume.ErrorCode.Should().Be("VideoResumeUnsupported");
        review.ErrorCode.Should().Be("VideoReviewUnsupported");
        list.ErrorCode.Should().Be("VideoStepsUnsupported");
        edit.ErrorCode.Should().Be("VideoStepsUnsupported");
        service.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Commands_ShouldRefuseAWorkflowMissingFromTheFreshList_AsTargetMissing_WithoutCallingTheService()
    {
        var service = SyntheticService.Create().WithWorkflow("Print Single Rack Label");
        var commands = new Service_WorkflowScreenshotManagementCommands(service);

        var missing = await commands.ResumeCaptureAsync("Removed Flow");
        var wrongCase = await commands.OpenReviewAsync("print single rack label");

        missing.Success.Should().BeFalse();
        missing.ErrorCode.Should().Be("TargetMissing");
        missing.ErrorMessage.Should().Be("The workflow \"Removed Flow\" was not found.");
        wrongCase.Success.Should().BeFalse();
        wrongCase.ErrorCode.Should().Be("TargetMissing");
        wrongCase.ErrorMessage.Should().Be("The workflow \"print single rack label\" was not found.");
        service.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Commands_ShouldReturnAServiceRefusal_WithItsErrorCodeAndMessageUnchanged()
    {
        var refusal = Model_WorkflowScreenshotManagementResult.Fail(
            "ResumeDamaged",
            "The workflow has a gap in its saved steps. Edit steps is the repair.");
        var service = SyntheticService.Create()
            .WithWorkflow("Print Single Rack Label")
            .WithManagementResult(refusal);
        var commands = new Service_WorkflowScreenshotManagementCommands(service);

        var resume = await commands.ResumeCaptureAsync("Print Single Rack Label");
        var rename = await commands.RenameAsync("Print Single Rack Label", "Other");
        var delete = await commands.DeleteAsync(
            "Print Single Rack Label",
            new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.DeleteAction,
                "Print Single Rack Label",
                "captures\\Print Single Rack Label",
                Confirmed: true));
        var folder = await commands.OpenFolderAsync("Print Single Rack Label");
        var manage = await commands.ManageWorkflowsAsync();

        foreach (var result in new[] { resume, rename, delete, folder, manage })
        {
            result.Should().BeSameAs(refusal);
            result.ErrorCode.Should().Be("ResumeDamaged");
            result.ErrorMessage.Should().Be("The workflow has a gap in its saved steps. Edit steps is the repair.");
        }
    }

    [Fact]
    public async Task ListStepsAsync_ShouldReturnAServiceStepListRefusal_WithItsErrorCodeAndMessageUnchanged()
    {
        var refusal = Model_WorkflowScreenshotStepListResult.Fail(
            "ManifestMissing",
            "This legacy workflow has no manifest, so its steps cannot be listed.");
        var service = SyntheticService.Create()
            .WithWorkflow("Print Single Rack Label")
            .WithStepListResult(refusal);
        var commands = new Service_WorkflowScreenshotManagementCommands(service);

        var result = await commands.ListStepsAsync("Print Single Rack Label");

        result.Should().BeSameAs(refusal);
        result.ErrorCode.Should().Be("ManifestMissing");
        result.ErrorMessage.Should().Be(
            "This legacy workflow has no manifest, so its steps cannot be listed.");
    }

    [Fact]
    public async Task EveryCommand_ShouldReturnSessionActiveWithNoServiceCall_WhenASessionStartsAfterTheMenuWasBuilt()
    {
        var service = SyntheticService.Create().WithWorkflow("Print Single Rack Label");
        var commands = new Service_WorkflowScreenshotManagementCommands(service);
        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(service.ListWorkflows());
        menu.HasWorkflows.Should().BeTrue();
        service.WithCapturing(true);
        var request = new Model_WorkflowScreenshotStepEditRequest(
            0,
            Model_WorkflowScreenshotStepEditRequest.RenameOperation,
            "Scan label");
        var confirmation = new Model_WorkflowScreenshotDestructiveRequest(
            Model_WorkflowScreenshotDestructiveRequest.DeleteAction,
            "Print Single Rack Label",
            menu.Workflows[0].FolderPath!,
            Confirmed: true);

        var results = new List<Model_WorkflowScreenshotManagementResult>
        {
            await commands.ResumeCaptureAsync("Print Single Rack Label"),
            await commands.OpenReviewAsync("Print Single Rack Label"),
            await commands.RenameAsync("Print Single Rack Label", "Other"),
            await commands.EditStepsAsync("Print Single Rack Label", request),
            await commands.EditDetailsAsync("Print Single Rack Label", "Other", null, null),
            await commands.DeleteAsync("Print Single Rack Label", confirmation),
            await commands.OpenFolderAsync("Print Single Rack Label"),
            await commands.ManageWorkflowsAsync(),
        };
        var list = await commands.ListStepsAsync("Print Single Rack Label");

        foreach (var result in results)
        {
            result.Success.Should().BeFalse();
            result.ErrorCode.Should().Be("SessionActive");
            result.ErrorMessage.Should().Be(
                "A capture or recording session is active. Stop it before managing workflows.");
        }

        list.Success.Should().BeFalse();
        list.ErrorCode.Should().Be("SessionActive");
        list.ErrorMessage.Should().Be(
            "A capture or recording session is active. Stop it before managing workflows.");
        service.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task EveryCommand_ShouldReachItsServiceOperationOnce_WhenTheSessionHasStoppedAgain()
    {
        var service = SyntheticService.Create().WithWorkflow("Print Single Rack Label");
        var commands = new Service_WorkflowScreenshotManagementCommands(service);
        var request = new Model_WorkflowScreenshotStepEditRequest(
            0,
            Model_WorkflowScreenshotStepEditRequest.RenameOperation,
            "Renamed step");
        var confirmation = new Model_WorkflowScreenshotDestructiveRequest(
            Model_WorkflowScreenshotDestructiveRequest.DeleteAction,
            "Print Single Rack Label",
            Path.Combine("captures", "Print Single Rack Label"),
            Confirmed: true);
        service.WithCapturing(true);
        (await commands.ResumeCaptureAsync("Print Single Rack Label")).ErrorCode.Should().Be("SessionActive");
        service.WithCapturing(false);

        await commands.ResumeCaptureAsync("Print Single Rack Label");
        await commands.OpenReviewAsync("Print Single Rack Label");
        await commands.RenameAsync("Print Single Rack Label", "Other");
        await commands.ListStepsAsync("Print Single Rack Label");
        await commands.EditStepsAsync("Print Single Rack Label", request);
        await commands.EditDetailsAsync(
            "Print Single Rack Label",
            "Other",
            "Synthetic notes",
            Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        await commands.DeleteAsync("Print Single Rack Label", confirmation);
        await commands.OpenFolderAsync("Print Single Rack Label");
        await commands.ManageWorkflowsAsync();

        service.Calls.Should().Equal(
            "ResumeWorkflowAsync:Print Single Rack Label",
            "OpenReviewAsync:Print Single Rack Label",
            "RenameWorkflowAsync:Print Single Rack Label:Other",
            "ListWorkflowStepsAsync:Print Single Rack Label",
            "EditWorkflowStepsAsync:Print Single Rack Label:0:Rename:Renamed step:False",
            "EditWorkflowDetailsAsync:Print Single Rack Label:Other:Synthetic notes:Completed",
            "DeleteWorkflowAsync:Print Single Rack Label",
            "OpenWorkflowFolderAsync:Print Single Rack Label",
            "OpenManagementWindow");
    }

    [Fact]
    public void MenuItems_ShouldCarryAutomationNames_ThatStateTheCommandAndTheExactWorkflow()
    {
        var service = SyntheticService.Create()
            .WithWorkflow("Print Single Rack Label")
            .WithWorkflow("Record rack", Enum_WorkflowScreenshotCaptureMode.Video);

        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(service.ListWorkflows());

        menu.ExistingWorkflowsHeader.AutomationName.Should().Be("Existing workflows");
        menu.ManageWorkflows.AutomationName.Should().Be("Manage workflows");
        menu.Workflows.Should().HaveCount(2);
        foreach (var workflow in menu.Workflows)
        {
            workflow.AutomationName.Should().Be($"Actions for {workflow.WorkflowName}");
            var commands = workflow.Children.ToDictionary(child => child.Command!.Value);
            commands[Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture].AutomationName
                .Should().Be($"Resume capture, {workflow.WorkflowName}");
            commands[Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview].AutomationName
                .Should().Be($"Open review, {workflow.WorkflowName}");
            commands[Enum_WorkflowScreenshotToolbarMenuCommand.Rename].AutomationName
                .Should().Be($"Rename, {workflow.WorkflowName}");
            commands[Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps].AutomationName
                .Should().Be($"Edit steps, {workflow.WorkflowName}");
            commands[Enum_WorkflowScreenshotToolbarMenuCommand.EditDetails].AutomationName
                .Should().Be($"Edit details, {workflow.WorkflowName}");
            commands[Enum_WorkflowScreenshotToolbarMenuCommand.Delete].AutomationName
                .Should().Be($"Delete, {workflow.WorkflowName}");
            commands[Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder].AutomationName
                .Should().Be($"Open folder, {workflow.WorkflowName}");
        }
    }

    private sealed class SyntheticService : IService_WorkflowScreenshotService
    {
        public bool IsCapturing { get; private set; }

        public Model_WorkflowScreenshotWorkflowListResult ListResult { get; private set; } = new();

        public Model_WorkflowScreenshotManagementResult ManagementResult { get; private set; } =
            Model_WorkflowScreenshotManagementResult.Ok();

        public Model_WorkflowScreenshotStepListResult StepListResult { get; private set; } =
            Model_WorkflowScreenshotStepListResult.Ok(null, []);

        public Model_WorkflowScreenshotStepEditRequest? LastStepEditRequest { get; private set; }

        public Model_WorkflowScreenshotDestructiveRequest? LastConfirmation { get; private set; }

        public List<string> Calls { get; } = [];

        public string? ActiveWorkflowName => null;

        public int ActiveStepCount => 0;

        public string? LastError => null;

        public Enum_WorkflowScreenshotCaptureOutcome? LastStepOutcome => null;

        public bool HasPendingWorkflowCompletion => false;

        public string? PendingWorkflowCompletionStepName => null;

        public Model_WorkflowScreenshotCaptureResult? LastSavedCapture => null;

        public string HotkeyStatus => string.Empty;

        public Model_WorkflowScreenshotSettings CurrentSettings => new();

        public event EventHandler? StateChanged
        {
            add { }
            remove { }
        }

        public static SyntheticService Create() => new();

        public SyntheticService WithWorkflow(
            string name,
            Enum_WorkflowScreenshotCaptureMode mode = Enum_WorkflowScreenshotCaptureMode.Screenshots,
            bool hasManifest = true,
            IReadOnlyList<string>? diagnostics = null)
        {
            var workflows = ListResult.Workflows
                .Append(new Model_WorkflowScreenshotWorkflowSummary
                {
                    Name = name,
                    DirectoryPath = Path.Combine("captures", name),
                    CaptureMode = mode,
                    HasManifest = hasManifest,
                    Diagnostics = diagnostics ?? [],
                })
                .ToList();
            ListResult = new Model_WorkflowScreenshotWorkflowListResult { Workflows = workflows };
            return this;
        }

        public SyntheticService WithCapturing(bool capturing)
        {
            IsCapturing = capturing;
            return this;
        }

        public SyntheticService WithManagementResult(Model_WorkflowScreenshotManagementResult result)
        {
            ManagementResult = result;
            return this;
        }

        public SyntheticService WithStepListResult(Model_WorkflowScreenshotStepListResult result)
        {
            StepListResult = result;
            return this;
        }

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

        public Model_WorkflowScreenshotWorkflowListResult ListWorkflows() => ListResult;

        public Task<Model_WorkflowScreenshotManagementResult> ResumeWorkflowAsync(string workflowName)
        {
            Calls.Add($"ResumeWorkflowAsync:{workflowName}");
            return Task.FromResult(ManagementResult);
        }

        public Task<Model_WorkflowScreenshotManagementResult> RenameWorkflowAsync(string workflowName, string newName)
        {
            Calls.Add($"RenameWorkflowAsync:{workflowName}:{newName}");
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
            return Task.FromResult(ManagementResult);
        }

        public Task<Model_WorkflowScreenshotManagementResult> EditWorkflowStepsAsync(
            string workflowName,
            Model_WorkflowScreenshotStepEditRequest request)
        {
            LastStepEditRequest = request;
            Calls.Add(
                $"EditWorkflowStepsAsync:{workflowName}:{request.StepIndex}:{request.Operation}:{request.NewStepName}:{request.Confirmed}");
            return Task.FromResult(ManagementResult);
        }

        public Task<Model_WorkflowScreenshotStepListResult> ListWorkflowStepsAsync(string workflowName)
        {
            Calls.Add($"ListWorkflowStepsAsync:{workflowName}");
            return Task.FromResult(StepListResult);
        }

        public Task<Model_WorkflowScreenshotManagementResult> EditWorkflowDetailsAsync(
            string workflowName,
            string? newName,
            string? notes,
            Enum_WorkflowScreenshotWorkflowCompletion? completion)
        {
            Calls.Add($"EditWorkflowDetailsAsync:{workflowName}:{newName}:{notes}:{completion}");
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
    }
}
