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
    /// Attach the workflow screenshot service; the button then opens the initialize window, shows a
    /// green dot while auto-detect is on and a workflow is triggered or capturing, and a red dot
    /// while a manual capture session is active.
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
            AutoActiveDot.Visibility = Visibility.Collapsed;
            ToolTipService.SetToolTip(CaptureButton, "Workflow screenshots");
            AutomationProperties.SetName(CaptureButton, "Workflow screenshots");
            return;
        }

        var capturing = _service.IsCapturing;
        var autoWorkflowActive = _service.IsAutoWorkflowActive;
        RecordingDot.Visibility = capturing && !autoWorkflowActive ? Visibility.Visible : Visibility.Collapsed;
        AutoActiveDot.Visibility = autoWorkflowActive ? Visibility.Visible : Visibility.Collapsed;

        string tooltip;
        string automationName;
        if (autoWorkflowActive)
        {
            var workflowName = capturing
                ? _service.ActiveWorkflowName
                : _service.AutoDetectedWorkflowName;
            if (capturing)
            {
                tooltip =
                    $"Workflow screenshots — auto mode active, capturing \"{workflowName}\" ({_service.ActiveStepCount} step(s)). Click to manage.";
                automationName = $"Workflow screenshots, auto mode active, capturing {workflowName}";
            }
            else
            {
                tooltip =
                    $"Workflow screenshots — auto mode active, workflow \"{workflowName}\" triggered. Click to start a capture session.";
                automationName = $"Workflow screenshots, auto mode active, workflow {workflowName} triggered";
            }
        }
        else if (capturing)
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
}
