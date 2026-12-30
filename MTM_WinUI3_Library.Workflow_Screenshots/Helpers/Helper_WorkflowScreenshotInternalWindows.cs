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
        var hwnd = WindowNative.GetWindowHandle(window);
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        lock (Sync)
        {
            Handles.Add(hwnd);
        }
    }

    public static void Unregister(Microsoft.UI.Xaml.Window window)
    {
        if (window is null)
        {
            return;
        }

        var hwnd = WindowNative.GetWindowHandle(window);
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
