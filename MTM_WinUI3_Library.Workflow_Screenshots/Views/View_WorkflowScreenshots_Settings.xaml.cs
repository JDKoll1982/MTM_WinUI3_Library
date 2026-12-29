using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Views;

public sealed partial class View_WorkflowScreenshots_Settings : Page
{
    public View_WorkflowScreenshots_Settings(ViewModel_WorkflowScreenshots_Settings viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public ViewModel_WorkflowScreenshots_Settings ViewModel { get; }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.Load();
    }
}
