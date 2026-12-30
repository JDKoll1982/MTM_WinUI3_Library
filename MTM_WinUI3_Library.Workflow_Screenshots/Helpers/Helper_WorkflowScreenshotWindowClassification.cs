using System.Text;
using static MTM_WinUI3_Library.Workflow_Screenshots.Services.Helper_WorkflowScreenshotWin32;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

internal static class Helper_WorkflowScreenshotWindowClassification
{
    private static readonly HashSet<string> IgnoredPopupClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "tooltips_class32",
        "SysShadow",
        "MSCTFIME UI",
        "IME",
        "GDI+ Hook Window Class",
    };

    public static IntPtr GetRootWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        var root = GetAncestor(hwnd, GA_ROOT);
        return root != IntPtr.Zero ? root : hwnd;
    }

    public static bool IsPopupWindow(IntPtr hwnd, bool requireVisible = true)
    {
        if (hwnd == IntPtr.Zero
            || !IsWindow(hwnd)
            || Helper_WorkflowScreenshotInternalWindows.Contains(hwnd))
        {
            return false;
        }

        if (requireVisible
            && (!IsWindowVisible(hwnd) || IsIconic(hwnd) || IsCloaked(hwnd)))
        {
            return false;
        }

        var className = GetWindowClassName(hwnd);
        if (className is not null && IgnoredPopupClasses.Contains(className))
        {
            return false;
        }

        var style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
        var exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        var hasCaption = (style & WS_CAPTION) == WS_CAPTION;
        var borderlessPopup = (style & WS_POPUP) != 0 && !hasCaption;
        var noActivate = (exStyle & WS_EX_NOACTIVATE) != 0;
        var toolWindowWithoutCaption = (exStyle & WS_EX_TOOLWINDOW) != 0 && !hasCaption;
        return borderlessPopup || noActivate || toolWindowWithoutCaption;
    }

    public static bool IsCloaked(IntPtr hwnd) =>
        DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out var cloaked, sizeof(int)) == 0
        && cloaked != 0;

    public static IntPtr FindOwningAppWindow(IntPtr window, IReadOnlyList<IntPtr> candidates)
    {
        if (window == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        var owner = GetWindow(window, GW_OWNER);
        for (var depth = 0; depth < 32 && owner != IntPtr.Zero; depth++)
        {
            if (candidates.Contains(owner))
            {
                return owner;
            }

            if (IsIndependentWindow(owner))
            {
                return IntPtr.Zero;
            }

            owner = GetWindow(owner, GW_OWNER);
        }

        return IntPtr.Zero;
    }

    public static bool BelongsToWindow(IntPtr popupWindow, IntPtr targetWindow)
    {
        if (popupWindow == IntPtr.Zero || targetWindow == IntPtr.Zero)
        {
            return false;
        }

        if (FindOwningAppWindow(popupWindow, (IntPtr[])[targetWindow]) == targetWindow)
        {
            return true;
        }

        // Some XAML popups are unowned top-level windows; attribute them to the window they overlap.
        return GetWindow(popupWindow, GW_OWNER) == IntPtr.Zero
            && GetWindowRect(popupWindow, out var popupRect)
            && GetWindowRect(targetWindow, out var targetRect)
            && popupRect.Left < targetRect.Right
            && popupRect.Right > targetRect.Left
            && popupRect.Top < targetRect.Bottom
            && popupRect.Bottom > targetRect.Top;
    }

    private static bool IsIndependentWindow(IntPtr hwnd) =>
        IsWindowVisible(hwnd)
        && !IsIconic(hwnd)
        && !IsCloaked(hwnd)
        && !IsPopupWindow(hwnd, requireVisible: false);

    private static string? GetWindowClassName(IntPtr hwnd)
    {
        var builder = new StringBuilder(256);
        var length = GetClassNameW(hwnd, builder, builder.Capacity);
        return length > 0 ? builder.ToString(0, length) : null;
    }
}
