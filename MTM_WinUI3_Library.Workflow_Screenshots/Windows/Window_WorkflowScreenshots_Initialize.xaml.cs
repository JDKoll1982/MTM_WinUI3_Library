using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Windows;

public sealed partial class Window_WorkflowScreenshots_Initialize : Window
{
    public Window_WorkflowScreenshots_Initialize(ViewModel_WorkflowScreenshots_Initialize viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Title = "Workflow Screenshots";
        ViewModel.SessionStarted += OnSessionStarted;
        Closed += OnClosed;
    }

    public ViewModel_WorkflowScreenshots_Initialize ViewModel { get; }

    private void OnSessionStarted(object? sender, EventArgs e)
    {
        Close();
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
        ViewModel.SessionStarted -= OnSessionStarted;
        Closed -= OnClosed;
        ViewModel.Dispose();
    }
}
