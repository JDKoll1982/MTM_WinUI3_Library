using System.Text.Json.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

[Flags]
[JsonConverter(typeof(JsonStringEnumConverter<Enum_WorkflowScreenshotHotkeyModifiers>))]
public enum Enum_WorkflowScreenshotHotkeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Windows = 8,
}

[JsonConverter(typeof(JsonStringEnumConverter<Enum_WorkflowScreenshotHotkeyKey>))]
public enum Enum_WorkflowScreenshotHotkeyKey
{
    None = 0,
    Backspace = 0x08,
    Tab = 0x09,
    Enter = 0x0D,
    Pause = 0x13,
    Escape = 0x1B,
    Space = 0x20,
    PageUp = 0x21,
    PageDown = 0x22,
    End = 0x23,
    Home = 0x24,
    Left = 0x25,
    Up = 0x26,
    Right = 0x27,
    Down = 0x28,
    PrintScreen = 0x2C,
    Insert = 0x2D,
    Delete = 0x2E,
    D0 = 0x30,
    D1 = 0x31,
    D2 = 0x32,
    D3 = 0x33,
    D4 = 0x34,
    D5 = 0x35,
    D6 = 0x36,
    D7 = 0x37,
    D8 = 0x38,
    D9 = 0x39,
    A = 0x41,
    B = 0x42,
    C = 0x43,
    D = 0x44,
    E = 0x45,
    F = 0x46,
    G = 0x47,
    H = 0x48,
    I = 0x49,
    J = 0x4A,
    K = 0x4B,
    L = 0x4C,
    M = 0x4D,
    N = 0x4E,
    O = 0x4F,
    P = 0x50,
    Q = 0x51,
    R = 0x52,
    S = 0x53,
    T = 0x54,
    U = 0x55,
    V = 0x56,
    W = 0x57,
    X = 0x58,
    Y = 0x59,
    Z = 0x5A,
    F1 = 0x70,
    F2 = 0x71,
    F3 = 0x72,
    F4 = 0x73,
    F5 = 0x74,
    F6 = 0x75,
    F7 = 0x76,
    F8 = 0x77,
    F9 = 0x78,
    F10 = 0x79,
    F11 = 0x7A,
    F12 = 0x7B,
    F13 = 0x7C,
    F14 = 0x7D,
    F15 = 0x7E,
    F16 = 0x7F,
    F17 = 0x80,
    F18 = 0x81,
    F19 = 0x82,
    F20 = 0x83,
    F21 = 0x84,
    F22 = 0x85,
    F23 = 0x86,
    F24 = 0x87,
}

public sealed class Model_HotkeyBinding
{
    public Enum_WorkflowScreenshotHotkeyModifiers Modifiers { get; set; } =
        Enum_WorkflowScreenshotHotkeyModifiers.Control | Enum_WorkflowScreenshotHotkeyModifiers.Shift;

    public Enum_WorkflowScreenshotHotkeyKey Key { get; set; } = Enum_WorkflowScreenshotHotkeyKey.F9;

    [JsonIgnore]
    public bool IsComplete =>
        Key != Enum_WorkflowScreenshotHotkeyKey.None
        && Modifiers != Enum_WorkflowScreenshotHotkeyModifiers.None;

    public string ToDisplayString()
    {
        var parts = new List<string>(5);
        if (Modifiers.HasFlag(Enum_WorkflowScreenshotHotkeyModifiers.Control))
        {
            parts.Add("Ctrl");
        }

        if (Modifiers.HasFlag(Enum_WorkflowScreenshotHotkeyModifiers.Alt))
        {
            parts.Add("Alt");
        }

        if (Modifiers.HasFlag(Enum_WorkflowScreenshotHotkeyModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (Modifiers.HasFlag(Enum_WorkflowScreenshotHotkeyModifiers.Windows))
        {
            parts.Add("Win");
        }

        parts.Add(Key switch
        {
            Enum_WorkflowScreenshotHotkeyKey.D0 => "0",
            Enum_WorkflowScreenshotHotkeyKey.D1 => "1",
            Enum_WorkflowScreenshotHotkeyKey.D2 => "2",
            Enum_WorkflowScreenshotHotkeyKey.D3 => "3",
            Enum_WorkflowScreenshotHotkeyKey.D4 => "4",
            Enum_WorkflowScreenshotHotkeyKey.D5 => "5",
            Enum_WorkflowScreenshotHotkeyKey.D6 => "6",
            Enum_WorkflowScreenshotHotkeyKey.D7 => "7",
            Enum_WorkflowScreenshotHotkeyKey.D8 => "8",
            Enum_WorkflowScreenshotHotkeyKey.D9 => "9",
            Enum_WorkflowScreenshotHotkeyKey.None => string.Empty,
            _ => Key.ToString(),
        });

        return string.Join('+', parts.Where(p => p.Length > 0));
    }

    public bool Matches(Model_HotkeyBinding other) =>
        other is not null && Modifiers == other.Modifiers && Key == other.Key;

    public Model_HotkeyBinding Clone() =>
        new() { Modifiers = Modifiers, Key = Key };
}
