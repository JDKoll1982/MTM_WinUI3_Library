using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Models;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit;

public sealed class Helper_WorkflowScreenshotToolbarMenuTests
{
    private static readonly string[] ExpectedLabels =
    [
        "Resume capture",
        "Open review",
        "Rename…",
        "Edit steps…",
        "Edit details…",
        "Delete…",
        "Open folder",
    ];

    [Fact]
    public void Build_ShouldProjectTheHeaderAndSevenCommandsInOrder_ForWorkflowsReturnedByTheService()
    {
        var list = new Model_WorkflowScreenshotWorkflowListResult
        {
            Workflows = new[]
            {
                Summary("Receive material"),
                Summary("Add container"),
                Summary("Print Single Rack Label"),
                Summary("Record rack", Enum_WorkflowScreenshotCaptureMode.Video),
            },
        };

        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(list);

        menu.ExistingWorkflowsHeader.Label.Should().Be("Existing workflows");
        menu.ExistingWorkflowsHeader.AutomationName.Should().Be("Existing workflows");
        menu.ExistingWorkflowsHeader.IsSubmenu.Should().BeTrue();
        menu.Workflows.Select(workflow => workflow.Label).Should().Equal(
            "Receive material",
            "Add container",
            "Print Single Rack Label",
            "Record rack");
        foreach (var workflow in menu.Workflows)
        {
            workflow.Children.Select(child => child.Label).Should().Equal(ExpectedLabels);
        }

        var video = menu.Workflows.Single(workflow => workflow.WorkflowName == "Record rack");
        video.Children.Where(child => !child.IsEnabled).Select(child => child.Label).Should().Equal(
            "Resume capture",
            "Open review",
            "Edit steps…");
        menu.ManageWorkflows.Label.Should().Be("Manage workflows…");
    }

    [Fact]
    public void Build_ShouldKeepWorkflowsWhoseNamesDifferOnlyByCase_InTheOrderTheServiceReturnedThem()
    {
        var list = new Model_WorkflowScreenshotWorkflowListResult
        {
            Workflows = new[] { Summary("Alpha"), Summary("alpha") },
        };

        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(list);

        menu.Workflows.Select(workflow => workflow.WorkflowName).Should().Equal("Alpha", "alpha");
        menu.Workflows.Select(workflow => workflow.AutomationName).Should().Equal(
            "Actions for Alpha",
            "Actions for alpha");
        menu.HasWorkflows.Should().BeTrue();
    }

    [Fact]
    public void Build_ShouldUseExactLabelsWithEllipses_AndExactAutomationNames_ForTheSevenCommands()
    {
        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(ListOf(Summary("Print Single Rack Label")));
        var workflow = menu.Workflows.Single();

        workflow.Children.Select(child => child.Label).Should().Equal(ExpectedLabels);
        workflow.Children.Select(child => child.AutomationName).Should().Equal(
            "Resume capture, Print Single Rack Label",
            "Open review, Print Single Rack Label",
            "Rename, Print Single Rack Label",
            "Edit steps, Print Single Rack Label",
            "Edit details, Print Single Rack Label",
            "Delete, Print Single Rack Label",
            "Open folder, Print Single Rack Label");
        workflow.Children.Select(child => child.Command).Should().Equal(
            Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture,
            Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview,
            Enum_WorkflowScreenshotToolbarMenuCommand.Rename,
            Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps,
            Enum_WorkflowScreenshotToolbarMenuCommand.EditDetails,
            Enum_WorkflowScreenshotToolbarMenuCommand.Delete,
            Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder);
    }

    [Fact]
    public void Build_ShouldEnableAllSevenCommands_ForAScreenshotWorkflowWithAReadableManifest()
    {
        var list = ListOf(Summary("Print Single Rack Label"));

        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(list);

        menu.Workflows.Single().Children.Should().OnlyContain(child => child.IsEnabled);
    }

    [Fact]
    public void Build_ShouldDisableExactlyResumeOpenReviewAndEditSteps_ForAVideoWorkflow()
    {
        var list = ListOf(Summary("Record rack", Enum_WorkflowScreenshotCaptureMode.Video));

        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(list);
        var children = menu.Workflows.Single().Children;

        children.Where(child => !child.IsEnabled).Select(child => child.Label).Should().Equal(
            "Resume capture",
            "Open review",
            "Edit steps…");
        children.Where(child => child.IsEnabled).Select(child => child.Label).Should().Equal(
            "Rename…",
            "Edit details…",
            "Delete…",
            "Open folder");
    }

    [Fact]
    public void Build_ShouldAlwaysExposeEnabledManageWorkflows_WithItsAutomationName()
    {
        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(ListOf(Summary("Print Single Rack Label")));

        menu.ManageWorkflows.Command.Should().Be(Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows);
        menu.ManageWorkflows.Label.Should().Be("Manage workflows…");
        menu.ManageWorkflows.AutomationName.Should().Be("Manage workflows");
        menu.ManageWorkflows.IsEnabled.Should().BeTrue();
        menu.ManageWorkflows.IsSubmenu.Should().BeFalse();
        menu.ExistingWorkflowsHeader.Label.Should().Be("Existing workflows");
        menu.ExistingWorkflowsHeader.AutomationName.Should().Be("Existing workflows");
        menu.ExistingWorkflowsHeader.IsSubmenu.Should().BeTrue();
    }

    [Fact]
    public void Build_ShouldSetTheWorkflowIdentityAndFolder_OnTheWorkflowItemAndItsCommands()
    {
        var summary = Summary("Print Single Rack Label");

        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(ListOf(summary));
        var workflow = menu.Workflows.Single();

        workflow.WorkflowName.Should().Be("Print Single Rack Label");
        workflow.FolderPath.Should().Be(summary.DirectoryPath);
        workflow.CaptureMode.Should().Be(Enum_WorkflowScreenshotCaptureMode.Screenshots);
        workflow.Children.Should().OnlyContain(child =>
            child.WorkflowName == "Print Single Rack Label"
            && child.FolderPath == summary.DirectoryPath
            && child.CaptureMode == Enum_WorkflowScreenshotCaptureMode.Screenshots);
    }

    [Fact]
    public void Build_ShouldExplainAnEmptyOutputFolder_WithADisabledMessageAndNoWorkflowEntries()
    {
        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(new Model_WorkflowScreenshotWorkflowListResult());

        menu.HasWorkflows.Should().BeFalse();
        menu.Workflows.Should().BeEmpty();
        menu.Messages.Should().ContainSingle();
        var message = menu.Messages.Single();
        message.Label.Should().Be("No workflows found in the output folder.");
        message.AutomationName.Should().Be("No workflows found in the output folder.");
        message.IsEnabled.Should().BeFalse();
        message.Command.Should().BeNull();
        menu.ExistingWorkflowsHeader.Children.Should().Equal(menu.Messages);
    }

    [Fact]
    public void Build_ShouldShowListDiagnosticsAsDisabledMessages_WithNoWorkflowEntries_WhenTheRootCannotBeResolved()
    {
        var list = new Model_WorkflowScreenshotWorkflowListResult
        {
            Diagnostics = new[]
            {
                "The repository root could not be resolved, so workflows cannot be listed.",
            },
        };

        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(list);

        menu.HasWorkflows.Should().BeFalse();
        menu.Workflows.Should().BeEmpty();
        menu.Messages.Should().ContainSingle();
        menu.Messages.Single().Label.Should().Be(
            "The repository root could not be resolved, so workflows cannot be listed.");
        menu.Messages.Single().AutomationName.Should().Be(
            "The repository root could not be resolved, so workflows cannot be listed.");
        menu.Messages.Single().IsEnabled.Should().BeFalse();
        menu.ExistingWorkflowsHeader.Children.Should().Equal(menu.Messages);
    }

    [Fact]
    public void Build_ShouldShowWorkflowDiagnosticsAtTheTopOfThatSubmenu_AndDisableTheSixManifestDependentCommands()
    {
        var diagnostics = new[] { "The manifest could not be read: synthetic failure." };
        var summary = Summary("Damaged Flow", diagnostics: diagnostics);

        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(ListOf(summary));
        var workflow = menu.Workflows.Single();

        workflow.Messages.Should().Equal(diagnostics);
        workflow.Children[0].Label.Should().Be(diagnostics[0]);
        workflow.Children[0].AutomationName.Should().Be(diagnostics[0]);
        workflow.Children[0].IsEnabled.Should().BeFalse();
        workflow.Children[0].Command.Should().BeNull();
        workflow.Children.Skip(1).Where(child => child.IsEnabled).Select(child => child.Label).Should().Equal(
            "Open folder");
        workflow.Children.Skip(1).Where(child => !child.IsEnabled).Select(child => child.Label).Should().Equal(
            "Resume capture",
            "Open review",
            "Rename…",
            "Edit steps…",
            "Edit details…",
            "Delete…");
    }

    [Fact]
    public void Build_ShouldDisableTheSixManifestDependentCommands_AndKeepOpenFolderEnabled_WhenThereIsNoManifest()
    {
        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(
            ListOf(Summary("Legacy Flow", hasManifest: false)));
        var children = menu.Workflows.Single().Children;

        children.Where(child => child.IsEnabled).Select(child => child.Label).Should().Equal("Open folder");
        children.Where(child => !child.IsEnabled).Should().HaveCount(6);
    }

    [Fact]
    public void CreateDeleteConfirmation_ShouldCarryTheExactWorkflowNameAndFolderFromTheMenuItem()
    {
        var summary = Summary("Print Single Rack Label");
        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(ListOf(summary));
        var delete = menu.Workflows.Single().Children
            .Single(child => child.Command == Enum_WorkflowScreenshotToolbarMenuCommand.Delete);

        var unconfirmed = Helper_WorkflowScreenshotToolbarMenu.CreateDeleteConfirmation(delete, confirmed: false);
        var confirmed = Helper_WorkflowScreenshotToolbarMenu.CreateDeleteConfirmation(delete, confirmed: true);

        unconfirmed.Action.Should().Be(Model_WorkflowScreenshotDestructiveRequest.DeleteAction);
        unconfirmed.WorkflowName.Should().Be("Print Single Rack Label");
        unconfirmed.ExpectedFolderPath.Should().Be(summary.DirectoryPath);
        unconfirmed.Confirmed.Should().BeFalse();
        confirmed.Action.Should().Be(Model_WorkflowScreenshotDestructiveRequest.DeleteAction);
        confirmed.WorkflowName.Should().Be("Print Single Rack Label");
        confirmed.ExpectedFolderPath.Should().Be(summary.DirectoryPath);
        confirmed.Confirmed.Should().BeTrue();
    }

    private static Model_WorkflowScreenshotWorkflowListResult ListOf(
        params Model_WorkflowScreenshotWorkflowSummary[] workflows) =>
        new() { Workflows = workflows };

    private static Model_WorkflowScreenshotWorkflowSummary Summary(
        string name,
        Enum_WorkflowScreenshotCaptureMode mode = Enum_WorkflowScreenshotCaptureMode.Screenshots,
        bool hasManifest = true,
        IReadOnlyList<string>? diagnostics = null) =>
        new()
        {
            Name = name,
            DirectoryPath = Path.Combine("captures", name),
            CaptureMode = mode,
            HasManifest = hasManifest,
            Diagnostics = diagnostics ?? [],
        };
}
