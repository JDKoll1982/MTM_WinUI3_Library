using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;

public static class Helper_WorkflowScreenshotHotkey
{
    public static IReadOnlyList<Enum_WorkflowScreenshotHotkeyModifiers> SelectableModifiers { get; } =
    [
        Enum_WorkflowScreenshotHotkeyModifiers.Control | Enum_WorkflowScreenshotHotkeyModifiers.Shift,
        Enum_WorkflowScreenshotHotkeyModifiers.Control | Enum_WorkflowScreenshotHotkeyModifiers.Alt,
        Enum_WorkflowScreenshotHotkeyModifiers.Control | Enum_WorkflowScreenshotHotkeyModifiers.Shift | Enum_WorkflowScreenshotHotkeyModifiers.Alt,
        Enum_WorkflowScreenshotHotkeyModifiers.Alt | Enum_WorkflowScreenshotHotkeyModifiers.Shift,
        Enum_WorkflowScreenshotHotkeyModifiers.Control | Enum_WorkflowScreenshotHotkeyModifiers.Windows,
        Enum_WorkflowScreenshotHotkeyModifiers.Control | Enum_WorkflowScreenshotHotkeyModifiers.Shift | Enum_WorkflowScreenshotHotkeyModifiers.Windows,
        Enum_WorkflowScreenshotHotkeyModifiers.Control | Enum_WorkflowScreenshotHotkeyModifiers.Alt | Enum_WorkflowScreenshotHotkeyModifiers.Shift,
    ];

    public static IReadOnlyList<Enum_WorkflowScreenshotHotkeyKey> SelectableKeys { get; } =
    [
        Enum_WorkflowScreenshotHotkeyKey.F1,
        Enum_WorkflowScreenshotHotkeyKey.F2,
        Enum_WorkflowScreenshotHotkeyKey.F3,
        Enum_WorkflowScreenshotHotkeyKey.F4,
        Enum_WorkflowScreenshotHotkeyKey.F5,
        Enum_WorkflowScreenshotHotkeyKey.F6,
        Enum_WorkflowScreenshotHotkeyKey.F7,
        Enum_WorkflowScreenshotHotkeyKey.F8,
        Enum_WorkflowScreenshotHotkeyKey.F9,
        Enum_WorkflowScreenshotHotkeyKey.F10,
        Enum_WorkflowScreenshotHotkeyKey.F11,
        Enum_WorkflowScreenshotHotkeyKey.F12,
        Enum_WorkflowScreenshotHotkeyKey.PrintScreen,
        Enum_WorkflowScreenshotHotkeyKey.Insert,
        Enum_WorkflowScreenshotHotkeyKey.Delete,
        Enum_WorkflowScreenshotHotkeyKey.Home,
        Enum_WorkflowScreenshotHotkeyKey.End,
        Enum_WorkflowScreenshotHotkeyKey.PageUp,
        Enum_WorkflowScreenshotHotkeyKey.PageDown,
        Enum_WorkflowScreenshotHotkeyKey.Pause,
        Enum_WorkflowScreenshotHotkeyKey.A,
        Enum_WorkflowScreenshotHotkeyKey.B,
        Enum_WorkflowScreenshotHotkeyKey.C,
        Enum_WorkflowScreenshotHotkeyKey.D,
        Enum_WorkflowScreenshotHotkeyKey.E,
        Enum_WorkflowScreenshotHotkeyKey.F,
        Enum_WorkflowScreenshotHotkeyKey.G,
        Enum_WorkflowScreenshotHotkeyKey.H,
        Enum_WorkflowScreenshotHotkeyKey.I,
        Enum_WorkflowScreenshotHotkeyKey.J,
        Enum_WorkflowScreenshotHotkeyKey.K,
        Enum_WorkflowScreenshotHotkeyKey.L,
        Enum_WorkflowScreenshotHotkeyKey.M,
        Enum_WorkflowScreenshotHotkeyKey.N,
        Enum_WorkflowScreenshotHotkeyKey.O,
        Enum_WorkflowScreenshotHotkeyKey.P,
        Enum_WorkflowScreenshotHotkeyKey.Q,
        Enum_WorkflowScreenshotHotkeyKey.R,
        Enum_WorkflowScreenshotHotkeyKey.S,
        Enum_WorkflowScreenshotHotkeyKey.T,
        Enum_WorkflowScreenshotHotkeyKey.U,
        Enum_WorkflowScreenshotHotkeyKey.V,
        Enum_WorkflowScreenshotHotkeyKey.W,
        Enum_WorkflowScreenshotHotkeyKey.X,
        Enum_WorkflowScreenshotHotkeyKey.Y,
        Enum_WorkflowScreenshotHotkeyKey.Z,
    ];

    public static bool TryValidate(
        Model_WorkflowScreenshotSettings settings,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(settings);
        error = string.Empty;

        if (settings.CaptureNowHotkey is null || !settings.CaptureNowHotkey.IsComplete)
        {
            error = "Choose a complete Capture Now hotkey (modifier + key).";
            return false;
        }

        if (settings.ToggleSessionHotkey is null || !settings.ToggleSessionHotkey.IsComplete)
        {
            error = "Choose a complete Start/Stop hotkey (modifier + key).";
            return false;
        }

        if (settings.CaptureNowHotkey.Matches(settings.ToggleSessionHotkey))
        {
            error = "Capture Now and Start/Stop must use different hotkeys.";
            return false;
        }

        return true;
    }
}
