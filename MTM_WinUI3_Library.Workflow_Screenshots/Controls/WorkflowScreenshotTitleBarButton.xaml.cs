using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Controls;

public sealed partial class WorkflowScreenshotTitleBarButton : UserControl
{
    private IService_WorkflowScreenshotService? _service;

    public WorkflowScreenshotTitleBarButton()
    {
        InitializeComponent();
    }

    public event EventHandler? Clicked;

    /// <summary>
    /// Attach the workflow screenshot service; the button then opens the initialize window and shows
    /// a red recording dot while a session is active.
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
            return;
        }

        var capturing = _service.IsCapturing;
        RecordingDot.Visibility = capturing ? Visibility.Visible : Visibility.Collapsed;
        var tooltip = capturing
            ? $"Workflow screenshots — capturing \"{_service.ActiveWorkflowName}\" ({_service.ActiveStepCount} step(s)). Click to manage."
            : "Workflow screenshots — click to start a capture session.";
        ToolTipService.SetToolTip(CaptureButton, tooltip);
        AutomationProperties.SetName(
            CaptureButton,
            capturing ? $"Workflow screenshots, capturing {_service.ActiveWorkflowName}" : "Workflow screenshots");
    }
}
