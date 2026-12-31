using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.TestHost.Helpers;

namespace MTM_WinUI3_Library.Workflow_Screenshots.TestHost;

public sealed partial class MainPage : Page
{
    private readonly IService_WorkflowScreenshotService _service;
    private readonly TestHostFixture _fixture;
    private Window? _previewWindow;

    public MainPage(IService_WorkflowScreenshotService service, TestHostFixture fixture)
    {
        _service = service;
        _fixture = fixture;
        InitializeComponent();
        ScreenshotButton.Service = service;
        _service.StateChanged += OnServiceStateChanged;
        UpdateStatus();
    }

    private void OnServiceStateChanged(object? sender, EventArgs e)
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            DispatcherQueue.TryEnqueue(UpdateStatus);
            return;
        }

        UpdateStatus();
    }

    private void UpdateStatus()
    {
        if (_service.IsCapturing)
        {
            PrimaryStatusText.Text =
                $"Active · {_service.ActiveWorkflowName} · {_service.ActiveStepCount} step(s)";
        }
        else
        {
            PrimaryStatusText.Text = "Active";
        }

        PreviewStatusText.Text = _previewWindow is null ? "Closed" : "Open";
        DestinationStatusText.Text = _fixture.SimulateWriteFailure
            ? "Temporary test directory · simulated failure armed"
            : "Temporary test directory";
        SessionStatusText.Text = _service.LastError is { Length: > 0 } error
            ? $"Last error: {error}"
            : _service.IsCapturing
                ? "Session active."
                : "Idle - open the workflow screenshot button to start a session.";

        if (_service.LastError is { Length: > 0 } lastError)
        {
            StatusInfoBar.Severity = InfoBarSeverity.Error;
            StatusInfoBar.Title = "Simulated write failure";
            StatusInfoBar.Message = lastError;
            StatusInfoBar.IsOpen = true;
        }
    }

    private void OnOpenDropdownClick(object sender, RoutedEventArgs e)
    {
        ModeCombo.IsDropDownOpen = true;
    }

    private void OnShowFlyoutClick(object sender, RoutedEventArgs e)
    {
        FlyoutBase.ShowAttachedFlyout(FlyoutButton);
    }

    private void OnOpenPreviewClick(object sender, RoutedEventArgs e)
    {
        if (_previewWindow is not null)
        {
            _previewWindow.Activate();
            return;
        }

        var preview = new Window
        {
            Title = "Secondary preview",
            Content = new Grid
            {
                Padding = new Thickness(24),
                Children =
                {
                    new StackPanel
                    {
                        Spacing = 8,
                        Children =
                        {
                            new TextBlock { Text = "Secondary preview window" },
                            new TextBlock { Text = "Synthetic preview content for capture testing." },
                        },
                    },
                },
            },
        };
        _previewWindow = preview;
        preview.Closed += (_, _) =>
        {
            if (ReferenceEquals(_previewWindow, preview))
            {
                _previewWindow = null;
            }

            UpdateStatus();
        };
        preview.Activate();
        UpdateStatus();
    }

    private async void OnManualStepClick(object sender, RoutedEventArgs e)
    {
        await _service.NotifyWorkflowStepAsync("Manual step");
        UpdateStatus();
    }

    private async void OnFinalStepClick(object sender, RoutedEventArgs e)
    {
        await _service.NotifyWorkflowStepAsync("Final step", isWorkflowComplete: true);
        UpdateStatus();
    }

    private void OnSimulateFailureClick(object sender, RoutedEventArgs e)
    {
        var armed = !_fixture.SimulateWriteFailure;
        _fixture.SetSimulatedWriteFailure(armed);
        _service.ApplySettings();
        Helper_MarqueeTextButton.SetText(
            SimulateFailureButton,
            armed ? "Clear simulated write failure" : "Simulate a write failure");
        StatusInfoBar.Severity = InfoBarSeverity.Informational;
        StatusInfoBar.Title = armed ? "Simulated write failure armed" : "Simulated write failure cleared";
        StatusInfoBar.Message = armed
            ? "The next workflow write will fail against the private temporary root."
            : "Writes are routed to the private temporary root again.";
        StatusInfoBar.IsOpen = true;
        UpdateStatus();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        _service.StateChanged -= OnServiceStateChanged;
    }
}
