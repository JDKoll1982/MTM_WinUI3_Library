using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Windows;

public sealed partial class Window_WorkflowScreenshots_Review : Window
{
    private const double NarrowBreakpoint = 900;

    public Window_WorkflowScreenshots_Review(ViewModel_WorkflowScreenshots_Review viewModel)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        Title = "Workflow Screenshots Review";
    }

    public ViewModel_WorkflowScreenshots_Review ViewModel { get; }

    private void OnRootLayoutSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var narrow = e.NewSize.Width < NarrowBreakpoint;
        if (narrow)
        {
            Grid.SetColumn(DetailCard, 0);
            Grid.SetRow(DetailCard, 1);
            PreviewColumn.Width = new GridLength(1, GridUnitType.Star);
            DetailColumn.Width = new GridLength(0);
            ContentRow0.Height = new GridLength(1, GridUnitType.Star);
            ContentRow1.Height = new GridLength(1, GridUnitType.Auto);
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

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
