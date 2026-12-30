namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

public sealed class Model_WorkflowScreenshotMouseInputEventArgs : EventArgs
{
    public DateTimeOffset TimestampUtc { get; init; }

    public string Action { get; init; } = string.Empty;

    public string? WindowTitle { get; init; }

    public int ScreenX { get; init; }

    public int ScreenY { get; init; }

    public int ClientX { get; init; }

    public int ClientY { get; init; }

    public string? Button { get; init; }

    public int? WheelDelta { get; init; }
}

public sealed class Model_WorkflowScreenshotKeyboardInputEventArgs : EventArgs
{
    public DateTimeOffset TimestampUtc { get; init; }

    public string Action { get; init; } = string.Empty;

    public string? WindowTitle { get; init; }

    public int VirtualKey { get; init; }

    public string Key { get; init; } = string.Empty;

    public string Modifiers { get; init; } = string.Empty;
}
