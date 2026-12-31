namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

public sealed class Model_WorkflowScreenshotSettings
{
    public const string DefaultOutputFolderRelativePath = "docs/Tutorial Screenshots";
    public const int DefaultAutoCaptureSettleDelayMs = 700;
    public const double DefaultAutoCaptureMinimumChangePercent = 1.5;
    public const int DefaultStepNumberPadding = 3;

    public Model_HotkeyBinding CaptureNowHotkey { get; set; } = new()
    {
        Modifiers = Enum_WorkflowScreenshotHotkeyModifiers.Control | Enum_WorkflowScreenshotHotkeyModifiers.Shift,
        Key = Enum_WorkflowScreenshotHotkeyKey.F9,
    };

    public Model_HotkeyBinding ToggleSessionHotkey { get; set; } = new()
    {
        Modifiers = Enum_WorkflowScreenshotHotkeyModifiers.Control | Enum_WorkflowScreenshotHotkeyModifiers.Shift,
        Key = Enum_WorkflowScreenshotHotkeyKey.F10,
    };

    public bool AutoCaptureOnUiChange { get; set; } = true;

    public int AutoCaptureSettleDelayMs { get; set; } = DefaultAutoCaptureSettleDelayMs;

    public double AutoCaptureMinimumChangePercent { get; set; } = DefaultAutoCaptureMinimumChangePercent;

    public string? RepoRootOverride { get; set; }

    public string OutputFolderRelativePath { get; set; } = DefaultOutputFolderRelativePath;

    public int StepNumberPadding { get; set; } = DefaultStepNumberPadding;

    /// <summary>The last capture mode used by a successful session start. First run defaults to Screenshots.</summary>
    public Enum_WorkflowScreenshotCaptureMode LastCaptureMode { get; set; } =
        Enum_WorkflowScreenshotCaptureMode.Screenshots;

    public static Model_WorkflowScreenshotSettings CreateDefault() => new();

    public Model_WorkflowScreenshotSettings Clone() => new()
    {
        CaptureNowHotkey = (CaptureNowHotkey ?? new Model_HotkeyBinding()).Clone(),
        ToggleSessionHotkey = (ToggleSessionHotkey ?? new Model_HotkeyBinding()).Clone(),
        AutoCaptureOnUiChange = AutoCaptureOnUiChange,
        AutoCaptureSettleDelayMs = AutoCaptureSettleDelayMs,
        AutoCaptureMinimumChangePercent = AutoCaptureMinimumChangePercent,
        RepoRootOverride = RepoRootOverride,
        OutputFolderRelativePath = OutputFolderRelativePath,
        StepNumberPadding = StepNumberPadding,
        LastCaptureMode = LastCaptureMode,
    };

    public void Normalize()
    {
        CaptureNowHotkey ??= new Model_HotkeyBinding();
        ToggleSessionHotkey ??= new Model_HotkeyBinding();
        AutoCaptureSettleDelayMs = Math.Clamp(AutoCaptureSettleDelayMs, 100, 5000);
        AutoCaptureMinimumChangePercent = Math.Clamp(AutoCaptureMinimumChangePercent, 0, 100);
        StepNumberPadding = Math.Clamp(StepNumberPadding, 1, 6);
        if (!Enum.IsDefined(LastCaptureMode))
        {
            LastCaptureMode = Enum_WorkflowScreenshotCaptureMode.Screenshots;
        }

        var defaultOutputPath = DefaultOutputFolderRelativePath.Replace('/', Path.DirectorySeparatorChar);
        var outputPath = (OutputFolderRelativePath ?? string.Empty).Trim();
        outputPath = outputPath.Replace('/', Path.DirectorySeparatorChar).Trim(Path.DirectorySeparatorChar);
        if (string.IsNullOrWhiteSpace(outputPath) || Path.IsPathRooted(outputPath) || outputPath.Contains("..", StringComparison.Ordinal))
        {
            outputPath = defaultOutputPath;
        }

        OutputFolderRelativePath = outputPath;
        RepoRootOverride = string.IsNullOrWhiteSpace(RepoRootOverride) ? null : RepoRootOverride.Trim();
    }
}
