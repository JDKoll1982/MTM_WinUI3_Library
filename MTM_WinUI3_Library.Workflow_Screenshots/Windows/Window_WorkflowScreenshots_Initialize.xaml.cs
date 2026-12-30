using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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

    private void OnUseBroaderMatchClick(object sender, RoutedEventArgs e)
    {
        ViewModel.UseBroaderMatch();
    }

    private async void OnStartOverClick(object sender, RoutedEventArgs e)
    {
        var name = ViewModel.GetStartOverTargetName();
        if (Content?.XamlRoot is null)
        {
            return;
        }

        var confirm = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = "Start over?",
            Content = $"This permanently deletes the existing \"{name}\" workflow folder (raw and annotated screenshots) and starts again at step 1.",
            PrimaryButtonText = "Delete and start over",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };

        if (await confirm.ShowAsync() == ContentDialogResult.Primary)
        {
            await ViewModel.StartOverAsync();
        }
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
