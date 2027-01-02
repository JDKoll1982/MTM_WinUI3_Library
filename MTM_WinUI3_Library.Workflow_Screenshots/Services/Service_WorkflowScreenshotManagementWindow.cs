using System.Runtime.InteropServices;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Windows;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// Single-instance host for the library-owned workflow management window. It activates the open
/// window, otherwise resolves one through the transient window factory, hooks its closed event,
/// activates it and returns success, or returns a refusal unchanged when the window cannot be
/// shown.
/// </summary>
public sealed class Service_WorkflowScreenshotManagementWindow : IService_WorkflowScreenshotManagementWindow
{
    private readonly Func<Window_WorkflowScreenshots_Manage> _windowFactory;
    private Window_WorkflowScreenshots_Manage? _window;

    public Service_WorkflowScreenshotManagementWindow(Func<Window_WorkflowScreenshots_Manage> windowFactory)
    {
        _windowFactory = windowFactory ?? throw new ArgumentNullException(nameof(windowFactory));
    }

    /// <inheritdoc />
    public Model_WorkflowScreenshotManagementResult OpenOrActivate()
    {
        if (_window is not null)
        {
            _window.Activate();
            _window.ReloadList();
            return Model_WorkflowScreenshotManagementResult.Ok();
        }

        Window_WorkflowScreenshots_Manage? window = null;
        try
        {
            window = _windowFactory();
            window.Closed += OnWindowClosed;
            _window = window;
            window.Activate();
            return Model_WorkflowScreenshotManagementResult.Ok();
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException or NotSupportedException or ArgumentException)
        {
            if (window is not null && ReferenceEquals(_window, window))
            {
                window.Closed -= OnWindowClosed;
                _window = null;
            }

            return Model_WorkflowScreenshotManagementResult.Fail(
                "NotAvailable",
                $"The workflow management window could not be shown: {ex.Message}");
        }
    }

    private void OnWindowClosed(object sender, Microsoft.UI.Xaml.WindowEventArgs args)
    {
        if (!ReferenceEquals(_window, sender))
        {
            return;
        }

        if (_window is not null)
        {
            _window.Closed -= OnWindowClosed;
        }

        _window = null;
    }
}
