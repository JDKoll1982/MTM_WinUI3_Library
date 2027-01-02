using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using MTM_WinUI3_Library.Workflow_Screenshots.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;
using Microsoft.UI.Text;
using Windows.System;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Windows;

/// <summary>
/// The library-owned workflow management window. It registers itself as an internal window
/// before it is first shown, unattaches and disposes the view model when it closes, and owns the
/// Rename, Edit details, Delete and step delete confirmation dialogs and their focus plumbing.
/// </summary>
public sealed partial class Window_WorkflowScreenshots_Manage : Window
{
    private const int DefaultWidthDips = 1280;
    private const int DefaultHeightDips = 860;
    private const double NarrowBreakpointDips = 800;
    private ContentDialog? _renameDialog;
    private ContentDialog? _detailsDialog;
    private ContentDialog? _deleteDialog;
    private ContentDialog? _deleteStepDialog;
    private bool? _isNarrowLayout;

    public Window_WorkflowScreenshots_Manage(ViewModel_WorkflowScreenshots_Manage viewModel)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        Title = "Workflow Screenshots Management";
        ApplyDefaultWindowSize();
        RootLayout.SizeChanged += OnRootLayoutSizeChanged;
        Helper_WorkflowScreenshotInternalWindows.Register(this);
        ViewModel.AttachDispatcher(action =>
        {
            if (DispatcherQueue.HasThreadAccess)
            {
                action();
            }
            else
            {
                DispatcherQueue.TryEnqueue(() => action());
            }
        });
        Closed += OnClosed;
        Activated += OnActivated;
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    public ViewModel_WorkflowScreenshots_Manage ViewModel { get; }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    /// <summary>
    /// Applies the approved default management window size in device-independent pixels so it
    /// stays a readable two-pane window at 100% and 150% display scaling.
    /// </summary>
    private void ApplyDefaultWindowSize()
    {
        try
        {
            var hwnd = Microsoft.UI.Win32Interop.GetWindowFromWindowId(AppWindow.Id);
            var scale = GetDpiForWindow(hwnd) / 96.0;
            if (scale <= 0)
            {
                scale = 1.0;
            }

            AppWindow.Resize(new global::Windows.Graphics.SizeInt32(
                (int)Math.Round(DefaultWidthDips * scale),
                (int)Math.Round(DefaultHeightDips * scale)));
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException)
        {
            // The host can still size the window when the platform refuses the default.
        }
    }

    private void OnRootLayoutSizeChanged(object sender, SizeChangedEventArgs e) =>
        ApplyResponsiveLayout(e.NewSize.Width < NarrowBreakpointDips);

    /// <summary>
    /// Switches the management window between the two-pane wide layout and the stacked narrow
    /// layout at 800 effective pixels. AdaptiveTrigger does not evaluate against a Window content
    /// root in this host, so the same geometry is applied here from the root size; the step editor
    /// swaps its row template and hides the table header when narrow.
    /// </summary>
    private void ApplyResponsiveLayout(bool isNarrow)
    {
        if (_isNarrowLayout == isNarrow)
        {
            return;
        }

        _isNarrowLayout = isNarrow;
        ContentRow0.Height = isNarrow ? new GridLength(2, GridUnitType.Star) : new GridLength(1, GridUnitType.Star);
        ContentRow1.Height = isNarrow ? new GridLength(3, GridUnitType.Star) : new GridLength(0);
        Grid.SetColumnSpan(ListCard, isNarrow ? 2 : 1);
        Grid.SetRow(WorkflowDetailCard, isNarrow ? 1 : 0);
        Grid.SetColumn(WorkflowDetailCard, isNarrow ? 0 : 1);
        Grid.SetColumnSpan(WorkflowDetailCard, isNarrow ? 2 : 1);
        Grid.SetRow(FooterActionsPanel, isNarrow ? 1 : 0);
        Grid.SetColumn(FooterActionsPanel, isNarrow ? 0 : 1);
        Grid.SetColumnSpan(FooterActionsPanel, isNarrow ? 2 : 1);
        StepHeaderStrip.Visibility = isNarrow ? Visibility.Collapsed : Visibility.Visible;
        var templateKey = isNarrow ? "StepRowNarrowTemplate" : "StepRowWideTemplate";
        if (RootLayout.Resources.TryGetValue(templateKey, out var template) && template is DataTemplate dataTemplate)
        {
            StepsList.ItemTemplate = dataTemplate;
        }
    }

    /// <summary>Reloads the workflow list from the shared service; used when the window is activated again.</summary>
    public void ReloadList() => _ = ViewModel.ReloadAsync();

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        // Activated also fires when the window loses focus; losing or regaining activation while an
        // edit is in progress must not reload the list and discard the open editor or draft.
        if (!ViewModel.ShouldReloadOnActivation(args.WindowActivationState != WindowActivationState.Deactivated))
        {
            return;
        }

        _ = ViewModel.ReloadAsync();
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        RootLayout.SizeChanged -= OnRootLayoutSizeChanged;
        Helper_WorkflowScreenshotInternalWindows.Unregister(this);
        _renameDialog?.Hide();
        _detailsDialog?.Hide();
        _deleteDialog?.Hide();
        _deleteStepDialog?.Hide();
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        Closed -= OnClosed;
        Activated -= OnActivated;
        ViewModel.Dispose();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ViewModel_WorkflowScreenshots_Manage.SelectedWorkflow):
                if (ViewModel.SelectedWorkflow is not null)
                {
                    WorkflowList.ScrollIntoView(ViewModel.SelectedWorkflow);
                }

                break;
            case nameof(ViewModel_WorkflowScreenshots_Manage.SelectedStep):
                if (ViewModel.SelectedStep is not null)
                {
                    StepsList.ScrollIntoView(ViewModel.SelectedStep);
                }

                break;
            case nameof(ViewModel_WorkflowScreenshots_Manage.IsBusy):
            case nameof(ViewModel_WorkflowScreenshots_Manage.IsPaused):
                UpdateDialogButtonStates();
                break;
        }
    }

    private void UpdateDialogButtonStates()
    {
        var enabled = !ViewModel.IsBusy && !ViewModel.IsSessionLocked;
        SetDialogActionEnabled(_renameDialog, enabled);
        SetDialogActionEnabled(_detailsDialog, enabled);
        SetDialogActionEnabled(_deleteDialog, enabled);
        SetDialogActionEnabled(_deleteStepDialog, enabled);
    }

    private async void OnRenameClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedWorkflow is null || RootLayout.XamlRoot is null || AnyDialogOpen())
        {
            return;
        }

        var opener = sender as Control;
        ViewModel.PrepareRename();
        var nameBox = CreateTextBox(
            "Workflow name",
            "Workflow.Manager.RenameName",
            "New workflow name",
            ViewModel.RenameDraft);
        nameBox.TextChanged += (_, _) => ViewModel.RenameDraft = nameBox.Text;
        var errorBar = CreateDialogInfoBar("Workflow.Manager.RenameError", "Rename error");
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(CreateDialogIntro("Give this workflow a new name."));
        panel.Children.Add(nameBox);
        panel.Children.Add(CreateDialogHelper(
            "The folder, its screenshots and its manifest are renamed together. Names must be unique."));
        panel.Children.Add(errorBar);

        var dialog = new ContentDialog
        {
            XamlRoot = RootLayout.XamlRoot,
            RequestedTheme = RootLayout.ActualTheme,
            Title = "Rename workflow",
            Content = panel,
            PrimaryButtonText = "Cancel",
            CloseButtonText = "Rename",
            DefaultButton = ContentDialogButton.Close,
        };
        AutomationProperties.SetAutomationId(dialog, "Workflow.Manager.RenameDialog");
        AutomationProperties.SetName(dialog, "Rename workflow");
        ApplyDialogButtonAutomation(
            dialog,
            "Workflow.Manager.RenameConfirm",
            "Rename",
            "Workflow.Manager.RenameCancel",
            "Cancel",
            accentAction: true,
            neutralCancel: true);

        var submitting = false;
        async Task SubmitAsync()
        {
            if (submitting)
            {
                return;
            }

            var validation = ViewModel.RenameValidation;
            if (!validation.CanSubmit)
            {
                ShowMessage(errorBar, validation.Message);
                return;
            }

            submitting = true;
            try
            {
                SetDialogActionEnabled(dialog, false);
                var succeeded = await ViewModel.CommitRenameAsync(nameBox.Text);
                if (succeeded)
                {
                    _renameDialog?.Hide();
                    return;
                }

                ShowRefusal(errorBar, ViewModel.RenameError);
            }
            finally
            {
                submitting = false;
                UpdateDialogButtonStates();
            }
        }

        dialog.Opened += (_, _) =>
        {
            nameBox.Focus(FocusState.Programmatic);
            nameBox.SelectAll();
        };
        nameBox.KeyDown += async (_, args) =>
        {
            if (args.Key == VirtualKey.Enter)
            {
                args.Handled = true;
                await SubmitAsync();
            }
        };
        dialog.CloseButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            await SubmitAsync();
        };
        dialog.Closed += (_, _) =>
        {
            _renameDialog = null;
            ViewModel.CancelRename();
            RestoreFocus(opener);
        };
        _renameDialog = dialog;
        UpdateDialogButtonStates();
        await dialog.ShowAsync();
    }

    private async void OnEditDetailsClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedWorkflow is null || RootLayout.XamlRoot is null || AnyDialogOpen())
        {
            return;
        }

        var opener = sender as Control;
        ViewModel.PrepareDetails();
        var nameBox = CreateTextBox(
            "Display name",
            "Workflow.Manager.DetailsName",
            "Display name",
            ViewModel.DetailsDisplayName);
        nameBox.TextChanged += (_, _) => ViewModel.DetailsDisplayName = nameBox.Text;
        var nameError = CreateInlineError("Display name error");
        var notesBox = CreateTextBox(
            "Notes",
            "Workflow.Manager.DetailsNotes",
            "Notes",
            ViewModel.DetailsNotes,
            multiline: true);
        notesBox.TextChanged += (_, _) => ViewModel.DetailsNotes = notesBox.Text;
        var notesError = CreateInlineError("Notes error");
        var completionBox = new ComboBox
        {
            Header = "Status",
            ItemsSource = ViewModel.DetailsCompletionOptions,
            SelectedIndex = ViewModel.DetailsCompletionIndex,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetAutomationId(completionBox, "Workflow.Manager.DetailsCompletion");
        AutomationProperties.SetName(completionBox, "Completion");
        completionBox.SelectionChanged += (_, _) => ViewModel.DetailsCompletionIndex = completionBox.SelectedIndex;
        var modeText = CreateReadOnlyInfoLine(
            $"Mode: {ViewModel.DetailsCaptureModeText} (read-only)",
            "Workflow.Manager.DetailsMode",
            "Capture mode, read-only");
        var generalError = CreateInlineError("Edit details error");

        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(CreateDialogIntro("Update the name, notes and status for this workflow."));
        panel.Children.Add(nameBox);
        panel.Children.Add(nameError);
        panel.Children.Add(notesBox);
        panel.Children.Add(notesError);
        panel.Children.Add(completionBox);
        panel.Children.Add(modeText);
        panel.Children.Add(generalError);
        var scroller = new ScrollViewer
        {
            Content = panel,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = 420,
        };

        var dialog = new ContentDialog
        {
            XamlRoot = RootLayout.XamlRoot,
            RequestedTheme = RootLayout.ActualTheme,
            Title = "Edit details",
            Content = scroller,
            PrimaryButtonText = "Cancel",
            CloseButtonText = "Save changes",
            DefaultButton = ContentDialogButton.Close,
        };
        AutomationProperties.SetAutomationId(dialog, "Workflow.Manager.DetailsDialog");
        AutomationProperties.SetName(dialog, "Edit workflow details");
        ApplyDialogButtonAutomation(
            dialog,
            "Workflow.Manager.DetailsSave",
            "Save",
            "Workflow.Manager.DetailsCancel",
            "Cancel",
            accentAction: true,
            neutralCancel: true);

        var submitting = false;
        dialog.Opened += (_, _) => nameBox.Focus(FocusState.Programmatic);
        dialog.CloseButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            if (submitting)
            {
                return;
            }

            submitting = true;
            try
            {
                SetDialogActionEnabled(dialog, false);
                var succeeded = await ViewModel.CommitDetailsAsync();
                if (succeeded)
                {
                    _detailsDialog?.Hide();
                    return;
                }

                var nameMessage = ViewModel.DetailsNameError;
                var notesMessage = ViewModel.DetailsNotesError;
                var generalMessage = nameMessage.Length == 0 && notesMessage.Length == 0
                    ? ViewModel.DetailsError?.Text ?? string.Empty
                    : string.Empty;
                ShowInlineMessage(nameError, nameMessage);
                ShowInlineMessage(notesError, notesMessage);
                ShowInlineMessage(generalError, generalMessage);
            }
            finally
            {
                submitting = false;
                UpdateDialogButtonStates();
            }
        };
        dialog.Closed += (_, _) =>
        {
            _detailsDialog = null;
            ViewModel.CancelDetails();
            RestoreFocus(opener);
        };
        _detailsDialog = dialog;
        UpdateDialogButtonStates();
        await dialog.ShowAsync();
    }

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedWorkflow is null || RootLayout.XamlRoot is null || AnyDialogOpen())
        {
            return;
        }

        var opener = sender as Control;
        ViewModel.PrepareDelete();
        var nameText = new TextBlock
        {
            Text = ViewModel.DeleteWorkflowName,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
        };
        var folderText = new TextBlock
        {
            Text = ViewModel.DeleteFolderPath,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var folderCardGrid = new Grid { ColumnSpacing = 8 };
        folderCardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        folderCardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        folderCardGrid.Children.Add(new FontIcon
        {
            Glyph = "\uE8B7",
            FontSize = 16,
            VerticalAlignment = VerticalAlignment.Top,
        });
        Grid.SetColumn(folderText, 1);
        folderCardGrid.Children.Add(folderText);
        var folderCard = new Border
        {
            Background = ThemeBrush("SubtleFillColorSecondaryBrush"),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(12, 10, 12, 10),
            Child = folderCardGrid,
        };
        var warningIcon = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(18),
            Background = ThemeBrush("SystemFillColorCriticalBackgroundBrush"),
            Child = new FontIcon
            {
                Glyph = "\uE7BA",
                FontSize = 18,
                Foreground = ThemeBrush("SystemFillColorCriticalBrush"),
            },
        };
        var consequenceText = new TextBlock
        {
            Text = "This permanently deletes the workflow folder, its screenshots, video and manifest files. This cannot be undone.",
            TextWrapping = TextWrapping.Wrap,
        };
        var errorBar = CreateDialogInfoBar("Workflow.Manager.DeleteError", "Delete error");
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(CreateWarningHeader(warningIcon, "Delete workflow?"));
        panel.Children.Add(nameText);
        panel.Children.Add(folderCard);
        panel.Children.Add(consequenceText);
        panel.Children.Add(errorBar);

        var dialog = new ContentDialog
        {
            XamlRoot = RootLayout.XamlRoot,
            RequestedTheme = RootLayout.ActualTheme,
            Content = panel,
            PrimaryButtonText = "Cancel",
            CloseButtonText = "Delete workflow",
            DefaultButton = ContentDialogButton.None,
            CloseButtonStyle = (Style)RootLayout.Resources["DestructiveButtonStyle"],
        };
        AutomationProperties.SetAutomationId(dialog, "Workflow.Manager.DeleteDialog");
        AutomationProperties.SetName(dialog, "Delete workflow");
        ApplyDialogButtonAutomation(
            dialog,
            "Workflow.Manager.DeleteConfirm",
            "Delete workflow",
            "Workflow.Manager.DeleteCancel",
            "Cancel",
            destructiveAction: true,
            neutralCancel: true);

        var submitting = false;
        dialog.Opened += (_, _) => FocusDialogButton(dialog, dialog.PrimaryButtonText);
        dialog.CloseButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            if (submitting)
            {
                return;
            }

            submitting = true;
            try
            {
                SetDialogActionEnabled(dialog, false);
                var succeeded = await ViewModel.ConfirmDeleteAsync();
                if (succeeded)
                {
                    _deleteDialog?.Hide();
                    return;
                }

                ShowRefusal(errorBar, ViewModel.DeleteError);
            }
            finally
            {
                submitting = false;
                UpdateDialogButtonStates();
            }
        };
        dialog.Closed += (_, _) =>
        {
            _deleteDialog = null;
            ViewModel.CancelDelete();
            RestoreFocus(opener);
        };
        _deleteDialog = dialog;
        UpdateDialogButtonStates();
        await dialog.ShowAsync();
    }

    private async void OnDeleteStepClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedWorkflow is null
            || ViewModel.SelectedStep is null
            || RootLayout.XamlRoot is null
            || AnyDialogOpen())
        {
            return;
        }

        var opener = sender as Control;
        ViewModel.PrepareDeleteStep();
        var step = ViewModel.SelectedStep;
        var stepText = new TextBlock
        {
            Text = $"Step {step.ShortNumberText} · {step.StepName}",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
        };
        var warningIcon = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(18),
            Background = ThemeBrush("SystemFillColorCriticalBackgroundBrush"),
            Child = new FontIcon
            {
                Glyph = "\uE7BA",
                FontSize = 18,
                Foreground = ThemeBrush("SystemFillColorCriticalBrush"),
            },
        };
        var consequenceText = new TextBlock
        {
            Text = "The step is removed and the remaining steps are renumbered. Image pixels stay unchanged.",
            TextWrapping = TextWrapping.Wrap,
        };
        var errorBar = CreateDialogInfoBar("Workflow.Steps.DeleteError", "Delete step error");
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(CreateWarningHeader(warningIcon, "Remove this step?"));
        panel.Children.Add(stepText);
        panel.Children.Add(consequenceText);
        panel.Children.Add(errorBar);

        var dialog = new ContentDialog
        {
            XamlRoot = RootLayout.XamlRoot,
            RequestedTheme = RootLayout.ActualTheme,
            Content = panel,
            PrimaryButtonText = "Cancel",
            CloseButtonText = "Remove step",
            DefaultButton = ContentDialogButton.None,
            CloseButtonStyle = (Style)RootLayout.Resources["DestructiveButtonStyle"],
        };
        AutomationProperties.SetAutomationId(dialog, "Workflow.Steps.DeleteDialog");
        AutomationProperties.SetName(dialog, "Delete step");
        ApplyDialogButtonAutomation(
            dialog,
            "Workflow.Steps.DeleteConfirm",
            "Remove step",
            "Workflow.Steps.DeleteCancel",
            "Cancel",
            destructiveAction: true,
            neutralCancel: true);

        var submitting = false;
        dialog.Opened += (_, _) => FocusDialogButton(dialog, dialog.PrimaryButtonText);
        dialog.CloseButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            if (submitting)
            {
                return;
            }

            submitting = true;
            try
            {
                SetDialogActionEnabled(dialog, false);
                var succeeded = await ViewModel.ConfirmDeleteStepAsync();
                if (succeeded)
                {
                    _deleteStepDialog?.Hide();
                    return;
                }

                ShowRefusal(errorBar, ViewModel.StepDeleteError);
            }
            finally
            {
                submitting = false;
                UpdateDialogButtonStates();
            }
        };
        dialog.Closed += (_, _) =>
        {
            _deleteStepDialog = null;
            ViewModel.CancelDeleteStep();
            RestoreFocus(opener);
        };
        _deleteStepDialog = dialog;
        UpdateDialogButtonStates();
        await dialog.ShowAsync();
    }

    private bool AnyDialogOpen() =>
        _renameDialog is not null
        || _detailsDialog is not null
        || _deleteDialog is not null
        || _deleteStepDialog is not null;

    private static Brush ThemeBrush(string key)
    {
        if (Application.Current?.Resources is { } resources
            && resources.TryGetValue(key, out var value)
            && value is Brush brush)
        {
            return brush;
        }

        return new SolidColorBrush(Microsoft.UI.Colors.Transparent);
    }

    private static TextBlock CreateDialogIntro(string text) => new()
    {
        Text = text,
        FontSize = 14,
        TextWrapping = TextWrapping.Wrap,
        Foreground = ThemeBrush("TextFillColorSecondaryBrush"),
    };

    private static TextBlock CreateDialogHelper(string text) => new()
    {
        Text = text,
        FontSize = 12,
        TextWrapping = TextWrapping.Wrap,
        Foreground = ThemeBrush("TextFillColorSecondaryBrush"),
    };

    private static Border CreateReadOnlyInfoLine(string text, string automationId, string automationName)
    {
        var infoText = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAutomationId(infoText, automationId);
        AutomationProperties.SetName(infoText, automationName);
        var grid = new Grid { ColumnSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(new FontIcon
        {
            Glyph = "\uE946",
            FontSize = 14,
            Foreground = ThemeBrush("AccentTextFillColorPrimaryBrush"),
            VerticalAlignment = VerticalAlignment.Top,
        });
        Grid.SetColumn(infoText, 1);
        grid.Children.Add(infoText);
        return new Border
        {
            Background = ThemeBrush("LayerFillColorDefaultBrush"),
            BorderBrush = ThemeBrush("CardStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 10, 12, 10),
            Child = grid,
        };
    }

    private static Grid CreateWarningHeader(Border icon, string title)
    {
        var titleText = new TextBlock
        {
            Text = title,
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(icon);
        Grid.SetColumn(titleText, 1);
        grid.Children.Add(titleText);
        return grid;
    }

    private static TextBox CreateTextBox(
        string header,
        string automationId,
        string automationName,
        string text,
        bool multiline = false)
    {
        var box = new TextBox
        {
            Header = header,
            Text = text,
            TextWrapping = TextWrapping.Wrap,
        };
        if (multiline)
        {
            box.AcceptsReturn = true;
            box.MinHeight = 96;
        }

        AutomationProperties.SetAutomationId(box, automationId);
        AutomationProperties.SetName(box, automationName);
        return box;
    }

    private TextBlock CreateInlineError(string automationName)
    {
        var text = new TextBlock
        {
            Visibility = Visibility.Collapsed,
            Style = (Style)RootLayout.Resources["InlineErrorText"],
        };
        AutomationProperties.SetName(text, automationName);
        AutomationProperties.SetLiveSetting(text, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        return text;
    }

    private static InfoBar CreateDialogInfoBar(string automationId, string automationName)
    {
        var bar = new InfoBar
        {
            IsClosable = false,
            IsOpen = false,
            Severity = InfoBarSeverity.Error,
            Title = Helper_WorkflowScreenshotManagementView.ErrorTitle,
        };
        AutomationProperties.SetAutomationId(bar, automationId);
        AutomationProperties.SetName(bar, automationName);
        return bar;
    }

    private static void ShowMessage(InfoBar bar, string message)
    {
        bar.Title = Helper_WorkflowScreenshotManagementView.ErrorTitle;
        bar.Message = message;
        bar.IsOpen = message.Length > 0;
    }

    private static void ShowRefusal(InfoBar bar, Model_WorkflowScreenshotManagementRefusal? refusal)
    {
        if (refusal is null || !refusal.IsOpen)
        {
            bar.IsOpen = false;
            return;
        }

        var text = refusal.Text;
        if (!string.IsNullOrWhiteSpace(refusal.CleanupNotice))
        {
            text = $"{text} {refusal.CleanupNotice}";
        }

        if (!string.IsNullOrWhiteSpace(refusal.LeftoverPath))
        {
            text = $"{text} Leftover data: {refusal.LeftoverPath}";
        }

        bar.Title = refusal.Title;
        bar.Message = text;
        bar.IsOpen = true;
    }

    private static void ShowInlineMessage(TextBlock block, string message)
    {
        block.Text = message;
        block.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
    }

    private static Style? ThemeStyle(string key) =>
        Application.Current?.Resources.TryGetValue(key, out var value) == true
            ? value as Style
            : null;

    private void ApplyDialogButtonAutomation(
        ContentDialog dialog,
        string actionId,
        string actionName,
        string cancelId,
        string cancelName,
        bool accentAction = false,
        bool destructiveAction = false,
        bool neutralCancel = false)
    {
        dialog.PreviewKeyDown += OnDialogPreviewKeyDown;
        dialog.Opened += (_, _) =>
        {
            // The buttons are not in the visual tree yet when Opened fires, so finish styling
            // them once the template has loaded.
            var queue = dialog.DispatcherQueue;
            if (queue is not null)
            {
                queue.TryEnqueue(
                    Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
                    () => StyleDialogButtons(dialog, actionId, actionName, cancelId, cancelName, accentAction, destructiveAction, neutralCancel));
            }
        };
        dialog.Loaded += (_, _) =>
            StyleDialogButtons(dialog, actionId, actionName, cancelId, cancelName, accentAction, destructiveAction, neutralCancel);
    }

    /// <summary>
    /// Escape always closes the dialog without acting. ContentDialog routes Escape through its
    /// closing button, which in these dialogs is the action, so it is handled here first.
    /// </summary>
    private static void OnDialogPreviewKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key != VirtualKey.Escape || sender is not ContentDialog dialog)
        {
            return;
        }

        if (FocusManager.GetFocusedElement(dialog.XamlRoot) is ComboBox { IsDropDownOpen: true })
        {
            return;
        }

        args.Handled = true;
        dialog.Hide();
    }

    /// <summary>
    /// The dialogs put Cancel on the left and their single action right-most, so the role texts
    /// are reversed from WinUI's defaults: Cancel fills the template's primary button slot and
    /// the action fills the closing button slot. The accent or critical styling, focus and
    /// automation identifiers follow the action, never the Cancel button.
    /// </summary>
    private void StyleDialogButtons(
        ContentDialog dialog,
        string actionId,
        string actionName,
        string cancelId,
        string cancelName,
        bool accentAction,
        bool destructiveAction,
        bool neutralCancel)
    {
        var action = FindDialogButton(dialog, dialog.CloseButtonText);
        var cancel = FindDialogButton(dialog, dialog.PrimaryButtonText);
        if (action is null || cancel is null)
        {
            return;
        }

        AutomationProperties.SetAutomationId(action, actionId);
        AutomationProperties.SetName(action, actionName);
        AutomationProperties.SetAutomationId(cancel, cancelId);
        AutomationProperties.SetName(cancel, cancelName);
        if (destructiveAction)
        {
            action.Style = (Style)RootLayout.Resources["DestructiveButtonStyle"];
        }
        else if (accentAction && ThemeStyle("AccentButtonStyle") is { } accent)
        {
            action.Style = accent;
        }

        if (neutralCancel && ThemeStyle("DefaultButtonStyle") is { } defaultStyle)
        {
            cancel.Style = defaultStyle;
        }
    }

    private static void SetDialogActionEnabled(ContentDialog? dialog, bool enabled)
    {
        if (dialog is not null && FindDialogButton(dialog, dialog.CloseButtonText) is { } action)
        {
            action.IsEnabled = enabled;
        }
    }

    private static void FocusDialogButton(ContentDialog dialog, string buttonText) =>
        FindDialogButton(dialog, buttonText)?.Focus(FocusState.Programmatic);

    /// <summary>
    /// Finds the dialog's own command button by its caption. The dialog subtree also reaches the
    /// management window's title-bar Close button, which shares the template part name
    /// CloseButton, so matching the template part name alone would style and disable the window
    /// chrome instead of the dialog action.
    /// </summary>
    private static Button? FindDialogButton(DependencyObject root, string? buttonText)
    {
        if (string.IsNullOrEmpty(buttonText))
        {
            return null;
        }

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is Button button
                && button.Content is string caption
                && string.Equals(caption, buttonText, StringComparison.Ordinal))
            {
                return button;
            }

            var nested = FindDialogButton(child, buttonText);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private static void RestoreFocus(Control? opener)
    {
        if (opener is not null)
        {
            opener.Focus(FocusState.Programmatic);
        }
    }
}
