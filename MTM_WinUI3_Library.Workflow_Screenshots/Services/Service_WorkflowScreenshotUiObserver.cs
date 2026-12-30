using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using static MTM_WinUI3_Library.Workflow_Screenshots.Services.Helper_WorkflowScreenshotWin32;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// Watches UI Automation structure and state events for the current process so the library can
/// auto-capture popup surfaces (ComboBox dropdowns, flyouts, menus), dialogs, pages and interactive
/// state changes (checkboxes, toggle buttons, switches, selections).
/// </summary>
public sealed class Service_WorkflowScreenshotUiObserver : IDisposable
{
    private static readonly uint[] WatchedEvents =
    [
        EVENT_OBJECT_SHOW,
        EVENT_OBJECT_NAMECHANGE,
        EVENT_OBJECT_STATECHANGE,
        EVENT_OBJECT_VALUECHANGE,
        EVENT_OBJECT_SELECTION,
        EVENT_OBJECT_SELECTIONADD,
        EVENT_OBJECT_SELECTIONREMOVE,
        EVENT_OBJECT_INVOKED,
    ];

    private readonly WinEventDelegate _callback;
    private readonly Dictionary<uint, IntPtr> _hooks = new();

    public Service_WorkflowScreenshotUiObserver()
    {
        _callback = OnWinEvent;
    }

    public event EventHandler? UiActivityDetected;

    public event EventHandler? InteractiveActivityDetected;

    public event EventHandler<Model_WorkflowScreenshotPopupActivityEventArgs>? PopupActivityDetected;

    public bool IsAttached => _hooks.Values.Any(handle => handle != IntPtr.Zero);

    public void Attach()
    {
        if (IsAttached)
        {
            return;
        }

        var processId = (uint)Environment.ProcessId;
        foreach (var eventType in WatchedEvents)
        {
            var hook = SetWinEventHook(
                eventType,
                eventType,
                IntPtr.Zero,
                _callback,
                processId,
                0,
                WINEVENT_OUTOFCONTEXT);
            if (hook != IntPtr.Zero)
            {
                _hooks[eventType] = hook;
            }
        }
    }

    public void Detach()
    {
        foreach (var hook in _hooks.Values)
        {
            if (hook != IntPtr.Zero)
            {
                _ = UnhookWinEvent(hook);
            }
        }

        _hooks.Clear();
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
        if (!WatchedEvents.Contains(eventType))
        {
            return;
        }

        if (eventType == EVENT_OBJECT_SHOW)
        {
            var root = Helper_WorkflowScreenshotWindowClassification.GetRootWindow(hwnd);
            if (Helper_WorkflowScreenshotWindowClassification.IsPopupWindow(root, requireVisible: false))
            {
                PopupActivityDetected?.Invoke(
                    this,
                    new Model_WorkflowScreenshotPopupActivityEventArgs(root));
                return;
            }

            UiActivityDetected?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (eventType is EVENT_OBJECT_STATECHANGE
            or EVENT_OBJECT_VALUECHANGE
            or EVENT_OBJECT_SELECTION
            or EVENT_OBJECT_SELECTIONADD
            or EVENT_OBJECT_SELECTIONREMOVE
            or EVENT_OBJECT_INVOKED)
        {
            InteractiveActivityDetected?.Invoke(this, EventArgs.Empty);
            return;
        }

        UiActivityDetected?.Invoke(this, EventArgs.Empty);
    }
}
