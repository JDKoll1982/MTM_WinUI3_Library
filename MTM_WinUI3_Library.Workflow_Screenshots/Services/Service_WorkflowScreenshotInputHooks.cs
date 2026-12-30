using System.Runtime.InteropServices;
using System.Text;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using static MTM_WinUI3_Library.Workflow_Screenshots.Services.Helper_WorkflowScreenshotWin32;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// Records mouse and keyboard actions that occur in the host application while a capture session
/// is active. Uses low-level hooks so secondary windows and popup surfaces are included too.
/// </summary>
public sealed class Service_WorkflowScreenshotInputHooks : IDisposable
{
    private readonly LowLevelHookProc _mouseHookProc;
    private readonly LowLevelHookProc _keyboardHookProc;
    private readonly uint _currentProcessId = (uint)Environment.ProcessId;
    private IntPtr _mouseHook;
    private IntPtr _keyboardHook;

    public Service_WorkflowScreenshotInputHooks()
    {
        _mouseHookProc = OnMouseHook;
        _keyboardHookProc = OnKeyboardHook;
    }

    public event EventHandler<Model_WorkflowScreenshotMouseInputEventArgs>? MouseInput;

    public event EventHandler<Model_WorkflowScreenshotKeyboardInputEventArgs>? KeyboardInput;

    public bool IsRecording => _mouseHook != IntPtr.Zero || _keyboardHook != IntPtr.Zero;

    public void Start()
    {
        if (_mouseHook == IntPtr.Zero)
        {
            _mouseHook = SetWindowsHookExW(
                WH_MOUSE_LL,
                _mouseHookProc,
                GetModuleHandleW(null),
                0);
        }

        if (_keyboardHook == IntPtr.Zero)
        {
            _keyboardHook = SetWindowsHookExW(
                WH_KEYBOARD_LL,
                _keyboardHookProc,
                GetModuleHandleW(null),
                0);
        }
    }

    public void Stop()
    {
        if (_mouseHook != IntPtr.Zero)
        {
            _ = UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }

        if (_keyboardHook != IntPtr.Zero)
        {
            _ = UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = IntPtr.Zero;
        }
    }

    public void Dispose() => Stop();

    private IntPtr OnMouseHook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                var message = wParam.ToInt32();
                var data = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                var root = GetAppRootWindowAtPoint(data.pt);
                if (root != IntPtr.Zero)
                {
                    var action = GetMouseAction(message, data.mouseData, out var button, out var delta);
                    if (action is not null)
                    {
                        var clientPoint = data.pt;
                        _ = ScreenToClient(root, ref clientPoint);
                        MouseInput?.Invoke(
                            this,
                            new Model_WorkflowScreenshotMouseInputEventArgs
                            {
                                TimestampUtc = DateTimeOffset.UtcNow,
                                Action = action,
                                WindowTitle = GetWindowTitleForActivity(root),
                                ScreenX = data.pt.X,
                                ScreenY = data.pt.Y,
                                ClientX = clientPoint.X,
                                ClientY = clientPoint.Y,
                                Button = button,
                                WheelDelta = delta,
                            });
                    }
                }
            }
            catch
            {
                // Input recording must never disrupt the host message loop.
            }
        }

        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private IntPtr OnKeyboardHook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                var message = wParam.ToInt32();
                var root = GetForegroundRootWindow();
                if (root != IntPtr.Zero)
                {
                    var data = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                    var action = message is WM_KEYDOWN or WM_SYSKEYDOWN
                        ? "keyDown"
                        : message is WM_KEYUP or WM_SYSKEYUP
                            ? "keyUp"
                            : null;
                    if (action is not null)
                    {
                        KeyboardInput?.Invoke(
                            this,
                            new Model_WorkflowScreenshotKeyboardInputEventArgs
                            {
                                TimestampUtc = DateTimeOffset.UtcNow,
                                Action = action,
                                WindowTitle = GetWindowTitleForActivity(root),
                                VirtualKey = (int)data.vkCode,
                                Key = GetKeyName(data.scanCode, data.flags, data.vkCode),
                                Modifiers = GetModifiers(),
                            });
                    }
                }
            }
            catch
            {
                // Input recording must never disrupt the host message loop.
            }
        }

        return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    private IntPtr GetAppRootWindowAtPoint(POINT point)
    {
        var hwnd = WindowFromPoint(point);
        if (hwnd == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        var root = GetAncestor(hwnd, GA_ROOT);
        if (root == IntPtr.Zero)
        {
            root = hwnd;
        }

        if (Helper_WorkflowScreenshotInternalWindows.Contains(root))
        {
            return IntPtr.Zero;
        }

        _ = GetWindowThreadProcessId(root, out var processId);
        return processId == _currentProcessId ? root : IntPtr.Zero;
    }

    private IntPtr GetForegroundRootWindow()
    {
        var foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        var root = GetAncestor(foreground, GA_ROOT);
        if (root == IntPtr.Zero)
        {
            root = foreground;
        }

        if (Helper_WorkflowScreenshotInternalWindows.Contains(root))
        {
            return IntPtr.Zero;
        }

        _ = GetWindowThreadProcessId(root, out var processId);
        return processId == _currentProcessId ? root : IntPtr.Zero;
    }

    private static string? GetMouseAction(
        int message,
        uint mouseData,
        out string? button,
        out int? delta)
    {
        button = null;
        delta = null;
        switch (message)
        {
            case WM_MOUSEMOVE:
                return "move";
            case WM_LBUTTONDOWN:
                button = "left";
                return "leftButtonDown";
            case WM_LBUTTONUP:
                button = "left";
                return "leftButtonUp";
            case WM_LBUTTONDBLCLK:
                button = "left";
                return "leftDoubleClick";
            case WM_RBUTTONDOWN:
                button = "right";
                return "rightButtonDown";
            case WM_RBUTTONUP:
                button = "right";
                return "rightButtonUp";
            case WM_RBUTTONDBLCLK:
                button = "right";
                return "rightDoubleClick";
            case WM_MBUTTONDOWN:
                button = "middle";
                return "middleButtonDown";
            case WM_MBUTTONUP:
                button = "middle";
                return "middleButtonUp";
            case WM_MBUTTONDBLCLK:
                button = "middle";
                return "middleDoubleClick";
            case WM_XBUTTONDOWN:
            case WM_XBUTTONUP:
            case WM_XBUTTONDBLCLK:
                button = ((mouseData >> 16) & 0xFFFF) == 1 ? "x1" : "x2";
                return (message, button) switch
                {
                    (WM_XBUTTONDOWN, "x1") => "xButton1Down",
                    (WM_XBUTTONUP, "x1") => "xButton1Up",
                    (WM_XBUTTONDBLCLK, "x1") => "xButton1DoubleClick",
                    (WM_XBUTTONDOWN, _) => "xButton2Down",
                    (WM_XBUTTONUP, _) => "xButton2Up",
                    _ => "xButton2DoubleClick",
                };
            case WM_MOUSEWHEEL:
                delta = (short)((mouseData >> 16) & 0xFFFF);
                return "wheel";
            case WM_MOUSEHWHEEL:
                delta = (short)((mouseData >> 16) & 0xFFFF);
                return "horizontalWheel";
            default:
                return null;
        }
    }

    private static string GetKeyName(uint scanCode, uint flags, uint virtualKey)
    {
        var lParam = ((int)(scanCode & 0xFF) << 16)
            | ((flags & LLKHF_EXTENDED) != 0 ? 1 << 24 : 0);
        var builder = new StringBuilder(64);
        var length = GetKeyNameTextW(lParam, builder, builder.Capacity);
        return length > 0 ? builder.ToString(0, length) : $"VK_{virtualKey:X2}";
    }

    private static string GetModifiers()
    {
        var modifiers = new List<string>(4);
        if (IsKeyDown(VK_CONTROL))
        {
            modifiers.Add("Ctrl");
        }

        if (IsKeyDown(VK_MENU))
        {
            modifiers.Add("Alt");
        }

        if (IsKeyDown(VK_SHIFT))
        {
            modifiers.Add("Shift");
        }

        if (IsKeyDown(VK_LWIN) || IsKeyDown(VK_RWIN))
        {
            modifiers.Add("Win");
        }

        return string.Join("+", modifiers);
    }

    private static bool IsKeyDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    private static string? GetWindowTitleForActivity(IntPtr hwnd)
    {
        var current = hwnd;
        for (var depth = 0; depth < 32 && current != IntPtr.Zero; depth++)
        {
            var length = GetWindowTextLengthW(current);
            if (length > 0)
            {
                var builder = new StringBuilder(length + 1);
                _ = GetWindowTextW(current, builder, builder.Capacity);
                return builder.ToString();
            }

            current = GetWindow(current, GW_OWNER);
        }

        return null;
    }
}
