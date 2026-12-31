using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Controls;

public sealed partial class WorkflowScreenshotTitleBarButton : UserControl
{
    private static readonly string[] StepOperations =
    [
        Model_WorkflowScreenshotStepEditRequest.RenameOperation,
        Model_WorkflowScreenshotStepEditRequest.MoveUpOperation,
        Model_WorkflowScreenshotStepEditRequest.MoveDownOperation,
        Model_WorkflowScreenshotStepEditRequest.DeleteOperation,
    ];

    private static readonly string[] StepOperationLabels =
    [
        "Rename step",
        "Move up",
        "Move down",
        "Delete step",
    ];

    private static readonly string[] CompletionLabels =
    [
        "In progress",
        "Completed",
        "Incomplete",
    ];

    private static readonly Enum_WorkflowScreenshotWorkflowCompletion[] CompletionValues =
    [
        Enum_WorkflowScreenshotWorkflowCompletion.InProgress,
        Enum_WorkflowScreenshotWorkflowCompletion.Completed,
        Enum_WorkflowScreenshotWorkflowCompletion.Incomplete,
    ];

    private IService_WorkflowScreenshotService? _service;
    private Service_WorkflowScreenshotManagementCommands? _commands;
    private MenuFlyout? _contextFlyout;
    private bool _dialogOpen;

    public WorkflowScreenshotTitleBarButton()
    {
        InitializeComponent();
    }

    public event EventHandler? Clicked;

    /// <summary>
    /// Attach the workflow screenshot service; the button then opens the initialize window, shows
    /// a red dot while a capture session is active, and offers the workflow context menu while no
    /// session is active.
    /// </summary>
    public IService_WorkflowScreenshotService? Service
    {
        get => _service;
        set
        {
            if (ReferenceEquals(_service, value))
            {
                return;
            }

            if (_service is not null)
            {
                _service.StateChanged -= OnServiceStateChanged;
            }

            _service = value;
            _commands = value is null ? null : new Service_WorkflowScreenshotManagementCommands(value);

            if (_service is not null)
            {
                _service.StateChanged += OnServiceStateChanged;
            }

            UpdateState();
        }
    }

    private void OnClick(object sender, RoutedEventArgs e)
    {
        _service?.OpenInitializeWindow();
        Clicked?.Invoke(this, EventArgs.Empty);
    }

    private void OnServiceStateChanged(object? sender, EventArgs e)
    {
        if (DispatcherQueue is not null && !DispatcherQueue.HasThreadAccess)
        {
            DispatcherQueue.TryEnqueue(UpdateState);
        }
        else
        {
            UpdateState();
        }
    }

    private void UpdateState()
    {
        if (_service is null)
        {
            RecordingDot.Visibility = Visibility.Collapsed;
            ToolTipService.SetToolTip(CaptureButton, "Workflow screenshots");
            AutomationProperties.SetName(CaptureButton, "Workflow screenshots");
            UpdateContextMenu(available: false);
            return;
        }

        var capturing = _service.IsCapturing;
        RecordingDot.Visibility = capturing ? Visibility.Visible : Visibility.Collapsed;
        UpdateContextMenu(available: !capturing);

        string tooltip;
        string automationName;
        if (capturing)
        {
            tooltip =
                $"Workflow screenshots — capturing \"{_service.ActiveWorkflowName}\" ({_service.ActiveStepCount} step(s)). Click to manage.";
            automationName = $"Workflow screenshots, capturing {_service.ActiveWorkflowName}";
        }
        else
        {
            tooltip = "Workflow screenshots — click to start a capture session.";
            automationName = "Workflow screenshots";
        }

        ToolTipService.SetToolTip(CaptureButton, tooltip);
        AutomationProperties.SetName(CaptureButton, automationName);
    }

    private void UpdateContextMenu(bool available)
    {
        if (available)
        {
            _contextFlyout ??= CreateContextFlyout();
            if (!ReferenceEquals(CaptureButton.ContextFlyout, _contextFlyout))
            {
                CaptureButton.ContextFlyout = _contextFlyout;
            }

            return;
        }

        if (CaptureButton.ContextFlyout is not null)
        {
            CaptureButton.ContextFlyout = null;
        }
    }

    private MenuFlyout CreateContextFlyout()
    {
        var flyout = new MenuFlyout();
        flyout.Opening += OnMenuOpening;
        flyout.Closed += OnMenuClosed;
        return flyout;
    }

    private void OnMenuOpening(object? sender, object e)
    {
        if (sender is not MenuFlyout flyout || _service is null)
        {
            return;
        }

        flyout.Items.Clear();
        var menu = Helper_WorkflowScreenshotToolbarMenu.Build(_service.ListWorkflows());
        flyout.Items.Add(BuildMenuItem(menu.ExistingWorkflowsHeader));
        flyout.Items.Add(BuildMenuItem(menu.ManageWorkflows));
    }

    private void OnMenuClosed(object? sender, object e)
    {
        CaptureButton.Focus(FocusState.Programmatic);
        if (DispatcherQueue is not null)
        {
            // The popup host tears down after Closed; focus the button again once that has finished.
            DispatcherQueue.TryEnqueue(() => CaptureButton.Focus(FocusState.Programmatic));
        }
    }

    private MenuFlyoutItemBase BuildMenuItem(Model_WorkflowScreenshotToolbarMenuItem item)
    {
        if (item.IsSubmenu)
        {
            var submenu = new MenuFlyoutSubItem
            {
                Text = item.Label,
                IsEnabled = item.IsEnabled,
            };
            AutomationProperties.SetName(submenu, item.AutomationName);
            foreach (var child in item.Children)
            {
                submenu.Items.Add(BuildMenuItem(child));
            }

            return submenu;
        }

        var menuItem = new MenuFlyoutItem
        {
            Text = item.Label,
            IsEnabled = item.IsEnabled,
            Tag = item,
        };
        AutomationProperties.SetName(menuItem, item.AutomationName);
        menuItem.Click += OnMenuItemClick;
        return menuItem;
    }

    private async void OnMenuItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuFlyoutItem { Tag: Model_WorkflowScreenshotToolbarMenuItem item }
            || _commands is null)
        {
            return;
        }

        try
        {
            switch (item.Command)
            {
                case Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture:
                    await ShowResultAsync(_commands.ResumeCaptureAsync(item.WorkflowName!));
                    break;
                case Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview:
                    await ShowResultAsync(_commands.OpenReviewAsync(item.WorkflowName!));
                    break;
                case Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder:
                    await ShowResultAsync(_commands.OpenFolderAsync(item.WorkflowName!));
                    break;
                case Enum_WorkflowScreenshotToolbarMenuCommand.Rename:
                    await RenameWorkflowAsync(item);
                    break;
                case Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps:
                    await EditStepsAsync(item);
                    break;
                case Enum_WorkflowScreenshotToolbarMenuCommand.EditDetails:
                    await EditDetailsAsync(item);
                    break;
                case Enum_WorkflowScreenshotToolbarMenuCommand.Delete:
                    await DeleteWorkflowAsync(item);
                    break;
                case Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows:
                    await ShowResultAsync(_commands.ManageWorkflowsAsync());
                    break;
                default:
                    break;
            }
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("Workflow management", ex.Message);
        }
        finally
        {
            CaptureButton.Focus(FocusState.Programmatic);
        }
    }

    private async Task RenameWorkflowAsync(Model_WorkflowScreenshotToolbarMenuItem item)
    {
        if (_commands is null || XamlRoot is null)
        {
            return;
        }

        var nameBox = new TextBox
        {
            Header = "New workflow name",
            Text = item.WorkflowName ?? string.Empty,
        };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Rename \"{item.WorkflowName}\"",
            Content = nameBox,
            PrimaryButtonText = "Rename",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        await ShowResultAsync(_commands.RenameAsync(item.WorkflowName!, nameBox.Text));
    }

    private async Task EditStepsAsync(Model_WorkflowScreenshotToolbarMenuItem item)
    {
        if (_commands is null || XamlRoot is null)
        {
            return;
        }

        var listed = await _commands.ListStepsAsync(item.WorkflowName!);
        if (!listed.Success)
        {
            await ShowMessageAsync("Edit steps", $"{listed.ErrorCode}: {listed.ErrorMessage}");
            return;
        }

        if (listed.Steps.Count == 0)
        {
            await ShowMessageAsync("Edit steps", "This workflow has no screenshot steps to edit.");
            return;
        }

        var stepBox = new ComboBox
        {
            Header = "Step",
            ItemsSource = listed.Steps.Select(DescribeStep).ToList(),
            SelectedIndex = 0,
        };
        var operationBox = new ComboBox
        {
            Header = "Operation",
            ItemsSource = StepOperationLabels.ToList(),
            SelectedIndex = 0,
        };
        var nameBox = new TextBox
        {
            Header = "New step name",
            PlaceholderText = "Only needed when renaming",
        };
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(stepBox);
        panel.Children.Add(operationBox);
        panel.Children.Add(nameBox);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Edit steps for \"{item.WorkflowName}\"",
            Content = panel,
            PrimaryButtonText = "Apply",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        var stepIndex = Math.Max(stepBox.SelectedIndex, 0);
        var operationIndex = Math.Clamp(operationBox.SelectedIndex, 0, StepOperations.Length - 1);
        var operation = StepOperations[operationIndex];
        if (string.Equals(operation, Model_WorkflowScreenshotStepEditRequest.DeleteOperation, StringComparison.Ordinal))
        {
            var stepName = DescribeStep(listed.Steps[stepIndex]);
            var confirmation = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Delete step",
                Content = $"Delete {stepName} from \"{item.WorkflowName}\"?",
                PrimaryButtonText = "Delete step",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close,
            };
            if (await ShowDialogAsync(confirmation) != ContentDialogResult.Primary)
            {
                return;
            }
        }

        var request = new Model_WorkflowScreenshotStepEditRequest(
            stepIndex,
            operation,
            string.Equals(operation, Model_WorkflowScreenshotStepEditRequest.RenameOperation, StringComparison.Ordinal)
                ? nameBox.Text
                : null,
            Confirmed: string.Equals(
                operation,
                Model_WorkflowScreenshotStepEditRequest.DeleteOperation,
                StringComparison.Ordinal));
        await ShowResultAsync(_commands.EditStepsAsync(item.WorkflowName!, request));
    }

    private async Task EditDetailsAsync(Model_WorkflowScreenshotToolbarMenuItem item)
    {
        if (_commands is null || XamlRoot is null)
        {
            return;
        }

        var current = _service?.ListWorkflows().Workflows
            .FirstOrDefault(workflow => string.Equals(workflow.Name, item.WorkflowName, StringComparison.Ordinal));
        var nameBox = new TextBox
        {
            Header = "Display name",
            Text = current?.Name ?? item.WorkflowName ?? string.Empty,
        };
        var notesBox = new TextBox
        {
            Header = "Notes",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Text = current?.Notes ?? string.Empty,
        };
        var completionBox = new ComboBox
        {
            Header = "Completion",
            ItemsSource = CompletionLabels.ToList(),
            SelectedIndex = IndexOfCompletion(current?.Completion),
        };
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(nameBox);
        panel.Children.Add(notesBox);
        panel.Children.Add(completionBox);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Edit details for \"{item.WorkflowName}\"",
            Content = panel,
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        var completionIndex = Math.Clamp(completionBox.SelectedIndex, 0, CompletionValues.Length - 1);
        await ShowResultAsync(_commands.EditDetailsAsync(
            item.WorkflowName!,
            nameBox.Text,
            notesBox.Text,
            CompletionValues[completionIndex]));
    }

    private async Task DeleteWorkflowAsync(Model_WorkflowScreenshotToolbarMenuItem item)
    {
        if (_commands is null || XamlRoot is null)
        {
            return;
        }

        var folderPath = item.FolderPath ?? string.Empty;
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = $"Workflow: {item.WorkflowName}" });
        panel.Children.Add(new TextBlock
        {
            Text = $"Folder: {folderPath}",
            TextWrapping = TextWrapping.Wrap,
        });
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Delete workflow",
            Content = panel,
            PrimaryButtonText = "Delete",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        var request = Helper_WorkflowScreenshotToolbarMenu.CreateDeleteConfirmation(item, confirmed: true);
        await ShowResultAsync(_commands.DeleteAsync(item.WorkflowName!, request));
    }

    private static string DescribeStep(Model_WorkflowScreenshotStepListRow row) =>
        $"{row.StepNumber}. {row.StepName ?? row.FileName}";

    private static int IndexOfCompletion(Enum_WorkflowScreenshotWorkflowCompletion? completion)
    {
        for (var index = 0; index < CompletionValues.Length; index++)
        {
            if (CompletionValues[index] == completion)
            {
                return index;
            }
        }

        return 0;
    }

    private async Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog)
    {
        if (_dialogOpen || XamlRoot is null)
        {
            return ContentDialogResult.None;
        }

        _dialogOpen = true;
        try
        {
            return await dialog.ShowAsync();
        }
        finally
        {
            _dialogOpen = false;
        }
    }

    private async Task ShowResultAsync(Task<Model_WorkflowScreenshotManagementResult> pending)
    {
        var result = await pending;
        if (result.Success)
        {
            return;
        }

        await ShowMessageAsync(
            "Workflow management",
            $"{result.ErrorCode}: {result.ErrorMessage}");
    }

    private async Task ShowMessageAsync(string title, string message)
    {
        if (XamlRoot is null)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = message,
            CloseButtonText = "OK",
        };
        await ShowDialogAsync(dialog);
    }
}
