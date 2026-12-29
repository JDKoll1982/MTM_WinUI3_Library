using static MTM_WinUI3_Library.Workflow_Screenshots.Services.Helper_WorkflowScreenshotWin32;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// Watches UI Automation structure events for the current process so the library can auto-capture
/// when new UI surfaces (dialogs, pages, renamed controls) appear.
/// </summary>
public sealed class Service_WorkflowScreenshotUiObserver : IDisposable
{
    private readonly WinEventDelegate _callback;
    private IntPtr _showHook;
    private IntPtr _nameChangeHook;

    public Service_WorkflowScreenshotUiObserver()
    {
        _callback = OnWinEvent;
    }

    public event EventHandler? UiActivityDetected;

    public bool IsAttached => _showHook != IntPtr.Zero || _nameChangeHook != IntPtr.Zero;

    public void Attach()
    {
        if (IsAttached)
        {
            return;
        }

        var processId = (uint)Environment.ProcessId;
        _showHook = SetWinEventHook(
            EVENT_OBJECT_SHOW,
            EVENT_OBJECT_SHOW,
            IntPtr.Zero,
            _callback,
            processId,
            0,
            WINEVENT_OUTOFCONTEXT);
        _nameChangeHook = SetWinEventHook(
            EVENT_OBJECT_NAMECHANGE,
            EVENT_OBJECT_NAMECHANGE,
            IntPtr.Zero,
            _callback,
            processId,
            0,
            WINEVENT_OUTOFCONTEXT);
    }

    public void Detach()
    {
        if (_showHook != IntPtr.Zero)
        {
            _ = UnhookWinEvent(_showHook);
            _showHook = IntPtr.Zero;
        }

        if (_nameChangeHook != IntPtr.Zero)
        {
            _ = UnhookWinEvent(_nameChangeHook);
            _nameChangeHook = IntPtr.Zero;
        }
    }

    public void Dispose() => Detach();

    private void OnWinEvent(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (eventType is EVENT_OBJECT_SHOW or EVENT_OBJECT_NAMECHANGE)
        {
            UiActivityDetected?.Invoke(this, EventArgs.Empty);
        }
    }
}
