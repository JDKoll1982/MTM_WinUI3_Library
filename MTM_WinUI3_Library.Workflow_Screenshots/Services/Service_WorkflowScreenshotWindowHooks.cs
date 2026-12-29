using System.Runtime.InteropServices;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using static MTM_WinUI3_Library.Workflow_Screenshots.Services.Helper_WorkflowScreenshotWin32;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// Subclasses the host window message loop to receive global hotkeys and user-input activity.
/// </summary>
public sealed class Service_WorkflowScreenshotWindowHooks : IDisposable
{
    private const uint SubclassId = 0x5753;
    private const int CaptureHotkeyId = 0x4D51;
    private const int ToggleHotkeyId = 0x4D52;

    private readonly SUBCLASSPROC _subclassProc;
    private IntPtr _hwnd;
    private bool _subclassed;
    private bool _captureRegistered;
    private bool _toggleRegistered;

    public Service_WorkflowScreenshotWindowHooks()
    {
        _subclassProc = SubclassProc;
    }

    public event EventHandler? CaptureNowPressed;

    public event EventHandler? ToggleSessionPressed;

    public event EventHandler? UserInputDetected;

    public bool IsAttached => _subclassed;

    public string? RegistrationError { get; private set; }

    public void Attach(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        if (_subclassed && _hwnd == hwnd)
        {
            return;
        }

        Detach();
        _hwnd = hwnd;
        _subclassed = SetWindowSubclass(hwnd, _subclassProc, (UIntPtr)SubclassId, IntPtr.Zero);
    }

    public void RegisterHotkeys(Model_HotkeyBinding captureNow, Model_HotkeyBinding toggle)
    {
        UnregisterHotkeys();
        RegistrationError = null;

        if (_hwnd == IntPtr.Zero)
        {
            RegistrationError = "The host window is not attached yet.";
            return;
        }

        var errors = new List<string>();
        if (captureNow is not null && captureNow.IsComplete)
        {
            if (RegisterHotKey(
                    _hwnd,
                    CaptureHotkeyId,
                    ToWin32Modifiers(captureNow.Modifiers) | MOD_NOREPEAT,
                    (uint)captureNow.Key))
            {
                _captureRegistered = true;
            }
            else
            {
                errors.Add(
                    $"Could not register {captureNow.ToDisplayString()} (Win32 error {Marshal.GetLastWin32Error()}). Another app may already own that hotkey.");
            }
        }
        else
        {
            errors.Add("The Capture Now hotkey is incomplete.");
        }

        if (toggle is not null && toggle.IsComplete)
        {
            if (RegisterHotKey(
                    _hwnd,
                    ToggleHotkeyId,
                    ToWin32Modifiers(toggle.Modifiers) | MOD_NOREPEAT,
                    (uint)toggle.Key))
            {
                _toggleRegistered = true;
            }
            else
            {
                errors.Add(
                    $"Could not register {toggle.ToDisplayString()} (Win32 error {Marshal.GetLastWin32Error()}). Another app may already own that hotkey.");
            }
        }
        else
        {
            errors.Add("The Start/Stop hotkey is incomplete.");
        }

        if (errors.Count > 0)
        {
            RegistrationError = string.Join(" ", errors);
        }
    }

    public void UnregisterHotkeys()
    {
        if (_hwnd != IntPtr.Zero)
        {
            if (_captureRegistered)
            {
                _ = UnregisterHotKey(_hwnd, CaptureHotkeyId);
                _captureRegistered = false;
            }

            if (_toggleRegistered)
            {
                _ = UnregisterHotKey(_hwnd, ToggleHotkeyId);
                _toggleRegistered = false;
            }
        }
    }

    public void Detach()
    {
        UnregisterHotkeys();
        if (_subclassed && _hwnd != IntPtr.Zero)
        {
            _ = RemoveWindowSubclass(_hwnd, _subclassProc, (UIntPtr)SubclassId);
        }

        _subclassed = false;
        _hwnd = IntPtr.Zero;
    }

    public void Dispose() => Detach();

    private IntPtr SubclassProc(
        IntPtr hWnd,
        uint uMsg,
        IntPtr wParam,
        IntPtr lParam,
        UIntPtr uIdSubclass,
        IntPtr dwRefData)
    {
        switch (uMsg)
        {
            case WM_HOTKEY:
                var hotkeyId = wParam.ToInt32();
                if (hotkeyId == CaptureHotkeyId)
                {
                    CaptureNowPressed?.Invoke(this, EventArgs.Empty);
                }
                else if (hotkeyId == ToggleHotkeyId)
                {
                    ToggleSessionPressed?.Invoke(this, EventArgs.Empty);
                }

                return IntPtr.Zero;

            case WM_LBUTTONUP:
            case WM_RBUTTONUP:
            case WM_KEYUP:
            case WM_POINTERUP:
                UserInputDetected?.Invoke(this, EventArgs.Empty);
                break;
        }

        return DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    private static uint ToWin32Modifiers(Enum_WorkflowScreenshotHotkeyModifiers modifiers)
    {
        uint result = 0;
        if (modifiers.HasFlag(Enum_WorkflowScreenshotHotkeyModifiers.Alt))
        {
            result |= MOD_ALT;
        }

        if (modifiers.HasFlag(Enum_WorkflowScreenshotHotkeyModifiers.Control))
        {
            result |= MOD_CONTROL;
        }

        if (modifiers.HasFlag(Enum_WorkflowScreenshotHotkeyModifiers.Shift))
        {
            result |= MOD_SHIFT;
        }

        if (modifiers.HasFlag(Enum_WorkflowScreenshotHotkeyModifiers.Windows))
        {
            result |= MOD_WIN;
        }

        return result;
    }
}
