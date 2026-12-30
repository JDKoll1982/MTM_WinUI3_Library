using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Windows;

public sealed partial class Window_WorkflowScreenshots_Review : Window
{
    private const double NarrowBreakpoint = 900;
    private bool _confirming;
    private bool _allowClose;

    public Window_WorkflowScreenshots_Review(ViewModel_WorkflowScreenshots_Review viewModel)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        Title = "Workflow Screenshots Review";
        Helper_WorkflowScreenshotInternalWindows.Register(this);
        AppWindow.Closing += OnClosing;
        var appWindow = AppWindow;
        Closed += (_, _) =>
        {
            Helper_WorkflowScreenshotInternalWindows.Unregister(this);
            appWindow.Closing -= OnClosing;
        };
    }

    public ViewModel_WorkflowScreenshots_Review ViewModel { get; }

    private void OnRootLayoutSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var narrow = e.NewSize.Width < NarrowBreakpoint;
        ContentGrid.ColumnSpacing = narrow ? 0 : 16;
        ContentGrid.RowSpacing = narrow ? 10 : 0;
        FooterActions.Orientation = e.NewSize.Width < 510 ? Orientation.Vertical : Orientation.Horizontal;
        if (narrow)
        {
            Grid.SetColumn(DetailCard, 0);
            Grid.SetRow(DetailCard, 1);
            PreviewColumn.Width = new GridLength(1, GridUnitType.Star);
            DetailColumn.Width = new GridLength(0);
            ContentRow0.Height = new GridLength(1, GridUnitType.Star);
            ContentRow1.Height = new GridLength(1, GridUnitType.Star);
        }
        else
        {
            Grid.SetColumn(DetailCard, 1);
            Grid.SetRow(DetailCard, 0);
            PreviewColumn.Width = new GridLength(3, GridUnitType.Star);
            DetailColumn.Width = new GridLength(2, GridUnitType.Star);
            ContentRow0.Height = new GridLength(1, GridUnitType.Star);
            ContentRow1.Height = new GridLength(0);
        }

        if (ViewModel.SelectedFrame is not null)
        {
            FrameList.ScrollIntoView(ViewModel.SelectedFrame);
        }
    }

    private void OnPreviousFrameClick(object sender, RoutedEventArgs e)
    {
        ViewModel.SelectPrevious();
        if (ViewModel.SelectedFrame is not null)
        {
            FrameList.ScrollIntoView(ViewModel.SelectedFrame);
        }
    }

    private void OnNextFrameClick(object sender, RoutedEventArgs e)
    {
        ViewModel.SelectNext();
        if (ViewModel.SelectedFrame is not null)
        {
            FrameList.ScrollIntoView(ViewModel.SelectedFrame);
        }
    }

    private void OnOriginalViewClick(object sender, RoutedEventArgs e) => ViewModel.SetOriginalView();

    private void OnRenderedViewClick(object sender, RoutedEventArgs e) => ViewModel.SetRenderedView();

    private void OnFitModeClick(object sender, RoutedEventArgs e) => ViewModel.SetFitMode();

    private void OnActualSizeModeClick(object sender, RoutedEventArgs e) => ViewModel.SetActualSizeMode();

    private void OnSaveDraftClick(object sender, RoutedEventArgs e) => ViewModel.SaveDraft();

    private void OnCloseClick(object sender, RoutedEventArgs e) => RequestClose();

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_allowClose && ViewModel.HasUnsavedChanges)
        {
            args.Cancel = true;
            DispatcherQueue.TryEnqueue(RequestClose);
        }
    }

    private async void RequestClose()
    {
        if (_confirming || _allowClose)
        {
            return;
        }
        if (ViewModel.HasUnsavedChanges)
        {
            _confirming = true;
            try
            {
                var prompt = new ContentDialog
                {
                    XamlRoot = RootLayout.XamlRoot,
                    Title = "Save your review?",
                    Content = "Your latest frame choices and notes have not been saved.",
                    PrimaryButtonText = "Save draft",
                    SecondaryButtonText = "Discard changes",
                    CloseButtonText = "Keep editing",
                    DefaultButton = ContentDialogButton.Primary,
                };
                var result = await prompt.ShowAsync();
                if (result == ContentDialogResult.None ||
                    (result == ContentDialogResult.Primary && !ViewModel.SaveDraft()))
                {
                    return;
                }
            }
            finally
            {
                _confirming = false;
            }
        }

        _allowClose = true;
        Close();
    }
}
