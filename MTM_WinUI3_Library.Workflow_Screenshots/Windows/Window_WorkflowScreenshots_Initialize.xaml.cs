using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Windows;

public sealed partial class Window_WorkflowScreenshots_Initialize : Window
{
    private Window_WorkflowScreenshots_Review? _reviewWindow;

    public Window_WorkflowScreenshots_Initialize(ViewModel_WorkflowScreenshots_Initialize viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Title = "Workflow Screenshots";
        Helper_WorkflowScreenshotInternalWindows.Register(this);
        ViewModel.SessionStarted += OnSessionStarted;
        ViewModel.ReviewRequested += OnReviewRequested;
        Closed += OnClosed;
    }

    public ViewModel_WorkflowScreenshots_Initialize ViewModel { get; }

    private void OnSessionStarted(object? sender, EventArgs e)
    {
        // Close the confirmation dialog before the window it is rooted on goes away.
        _startOverDialog?.Hide();
        Close();
    }

    private void OnReviewRequested(object? sender, string workflowDirectory)
    {
        if (_reviewWindow is not null)
        {
            _reviewWindow.Activate();
            return;
        }

        var reviewViewModel = new ViewModel_WorkflowScreenshots_Review(
            new Service_WorkflowScreenshotReview(),
            workflowDirectory);
        var window = new Window_WorkflowScreenshots_Review(reviewViewModel);
        _reviewWindow = window;
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_reviewWindow, window))
            {
                _reviewWindow = null;
            }
        };
        window.Activate();
    }

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.StartAsync();
    }

    private async void OnCaptureNowClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.CaptureNowAsync();
    }

    private async void OnStopClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.StopAsync();
    }

    private async void OnRetryFinalStepClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.RetryFinalStepAsync();
    }

    private async void OnFinishIncompleteClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.FinishIncompleteAsync();
    }

    private async void OnStartNewTakeClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.StartNewTakeAsync();
    }

    private void OnOpenPreviousRunClick(object sender, RoutedEventArgs e)
    {
        ViewModel.OpenPreviousRun();
    }

    private ContentDialog? _startOverDialog;
    private bool _startOverInProgress;

    private async void OnStartOverClick(object sender, RoutedEventArgs e)
    {
        if (_startOverInProgress || Content?.XamlRoot is null)
        {
            return;
        }

        var request = ViewModel.CreateStartOverRequest();
        if (string.IsNullOrWhiteSpace(request.WorkflowName) || string.IsNullOrWhiteSpace(request.ExpectedFolderPath))
        {
            return;
        }

        var confirm = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = "Start over?",
            Content = BuildStartOverContent(request),
            PrimaryButtonText = "Delete and start over",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };
        var closed = false;
        confirm.Closed += (_, _) =>
        {
            closed = true;
            _startOverDialog = null;
        };
        confirm.PrimaryButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            if (_startOverInProgress)
            {
                return;
            }

            _startOverInProgress = true;
            confirm.IsPrimaryButtonEnabled = false;
            try
            {
                await ViewModel.StartOverAsync(request with { Confirmed = true });
            }
            finally
            {
                _startOverInProgress = false;
            }

            if (!closed)
            {
                confirm.Hide();
            }
        };
        _startOverDialog = confirm;
        await confirm.ShowAsync();
    }

    private static StackPanel BuildStartOverContent(Model_WorkflowScreenshotDestructiveRequest request)
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock
        {
            Text = $"Workflow: {request.WorkflowName}",
            TextWrapping = TextWrapping.Wrap,
        });
        panel.Children.Add(new TextBlock
        {
            Text = request.ExpectedFolderPath,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
        });
        panel.Children.Add(new TextBlock
        {
            Text = "The folder, its raw and annotated screenshots and its manifest are replaced, and the capture restarts at step 1.",
            TextWrapping = TextWrapping.Wrap,
        });
        return panel;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        Helper_WorkflowScreenshotInternalWindows.Unregister(this);
        ViewModel.SessionStarted -= OnSessionStarted;
        ViewModel.ReviewRequested -= OnReviewRequested;
        Closed -= OnClosed;
        ViewModel.Dispose();
    }
}
