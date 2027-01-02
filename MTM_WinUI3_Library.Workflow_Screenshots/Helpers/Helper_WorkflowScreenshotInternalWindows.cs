using WinRT.Interop;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// Tracks the library's own top-level windows so they are never captured as host app evidence.
/// </summary>
internal static class Helper_WorkflowScreenshotInternalWindows
{
    private static readonly object Sync = new();
    private static readonly HashSet<IntPtr> Handles = [];

    public static void Register(Microsoft.UI.Xaml.Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        RegisterHandle(WindowNative.GetWindowHandle(window));
    }

    public static void Unregister(Microsoft.UI.Xaml.Window window)
    {
        if (window is null)
        {
            return;
        }

        UnregisterHandle(WindowNative.GetWindowHandle(window));
    }

    internal static void RegisterHandle(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        lock (Sync)
        {
            Handles.Add(hwnd);
        }
    }

    internal static void UnregisterHandle(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        lock (Sync)
        {
            Handles.Remove(hwnd);
        }
    }

    public static bool Contains(IntPtr hwnd)
    {
        lock (Sync)
        {
            return Handles.Contains(hwnd);
        }
    }
}
