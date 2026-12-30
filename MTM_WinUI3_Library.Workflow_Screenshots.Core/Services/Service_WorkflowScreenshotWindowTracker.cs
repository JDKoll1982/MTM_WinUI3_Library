namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Tracks per-window capture snapshots so any app window (host, dialog, print preview, secondary
/// window) can trigger and satisfy auto-capture independently.
/// </summary>
public sealed class Service_WorkflowScreenshotWindowTracker
{
    private readonly IService_WorkflowScreenshotImageDiff _imageDiff;
    private readonly Dictionary<IntPtr, byte[]> _lastObservedPng = new();
    private readonly Dictionary<IntPtr, byte[]> _lastCapturedPng = new();
    private IntPtr _hostWindow;

    public Service_WorkflowScreenshotWindowTracker(IService_WorkflowScreenshotImageDiff imageDiff)
    {
        _imageDiff = imageDiff ?? throw new ArgumentNullException(nameof(imageDiff));
    }

    public void Reset(IntPtr hostWindow = default)
    {
        _hostWindow = hostWindow;
        _lastObservedPng.Clear();
        _lastCapturedPng.Clear();
    }

    /// <summary>
    /// Records a polled observation for a window and returns <c>true</c> when auto-capture should be
    /// triggered: either the window changed by at least <paramref name="triggerChangePercent"/>, or a
    /// secondary app window has been observed for the first time.
    /// </summary>
    public bool Observe(IntPtr window, byte[] png, double triggerChangePercent)
    {
        ArgumentNullException.ThrowIfNull(png);

        if (!_lastObservedPng.TryGetValue(window, out var previous))
        {
            _lastObservedPng[window] = png;
            return window != _hostWindow;
        }

        var changedPercent = _imageDiff.ComputeChangedPercent(previous, png);
        if (changedPercent < triggerChangePercent)
        {
            return false;
        }

        _lastObservedPng[window] = png;
        return true;
    }

    /// <summary>
    /// Returns <c>true</c> when the window has no saved capture yet or changed by at least
    /// <paramref name="minimumChangePercent"/> since its last saved capture.
    /// </summary>
    public bool RequiresSave(IntPtr window, byte[] png, double minimumChangePercent)
    {
        ArgumentNullException.ThrowIfNull(png);

        if (!_lastCapturedPng.TryGetValue(window, out var previous))
        {
            return true;
        }

        return _imageDiff.ComputeChangedPercent(previous, png) >= minimumChangePercent;
    }

    public void MarkCaptured(IntPtr window, byte[] png)
    {
        ArgumentNullException.ThrowIfNull(png);
        _lastObservedPng[window] = png;
        _lastCapturedPng[window] = png;
    }

    /// <summary>
    /// Drops snapshots for windows that are no longer open so a later window reusing a handle is
    /// treated as new.
    /// </summary>
    public void Prune(Func<IntPtr, bool> isWindowOpen)
    {
        ArgumentNullException.ThrowIfNull(isWindowOpen);
        foreach (var window in _lastObservedPng.Keys.Where(key => !isWindowOpen(key)).ToList())
        {
            _lastObservedPng.Remove(window);
        }

        foreach (var window in _lastCapturedPng.Keys.Where(key => !isWindowOpen(key)).ToList())
        {
            _lastCapturedPng.Remove(window);
        }
    }
}
