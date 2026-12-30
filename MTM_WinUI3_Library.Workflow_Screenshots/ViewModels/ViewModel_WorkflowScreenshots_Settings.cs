using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;

namespace MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;

public partial class ViewModel_WorkflowScreenshots_Settings : ObservableObject
{
    private readonly IService_WorkflowScreenshotSettingsStore _settingsStore;
    private readonly IService_WorkflowScreenshotService _service;
    private List<Enum_WorkflowScreenshotHotkeyModifiers> _modifierValues = [];
    private List<Enum_WorkflowScreenshotHotkeyKey> _keyValues = [];
    private bool _isLoading;

    public ViewModel_WorkflowScreenshots_Settings(
        IService_WorkflowScreenshotSettingsStore settingsStore,
        IService_WorkflowScreenshotService service)
    {
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _service = service ?? throw new ArgumentNullException(nameof(service));
    }

    [ObservableProperty]
    public partial IReadOnlyList<string> ModifierOptions { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<string> KeyOptions { get; set; } = [];

    [ObservableProperty]
    public partial int CaptureModifierIndex { get; set; }

    [ObservableProperty]
    public partial int CaptureKeyIndex { get; set; }

    [ObservableProperty]
    public partial int ToggleModifierIndex { get; set; }

    [ObservableProperty]
    public partial int ToggleKeyIndex { get; set; }

    [ObservableProperty]
    public partial bool AutoCaptureOnUiChange { get; set; }

    [ObservableProperty]
    public partial double AutoCaptureSettleDelayMs { get; set; }

    [ObservableProperty]
    public partial double AutoCaptureMinimumChangePercent { get; set; }

    [ObservableProperty]
    public partial string RepoRootOverride { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string OutputFolderRelativePath { get; set; } =
        Model_WorkflowScreenshotSettings.DefaultOutputFolderRelativePath;

    [ObservableProperty]
    public partial string ResolvedRepoRootText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string OutputPreviewText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string HotkeySummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string HotkeyStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial InfoBarSeverity StatusSeverity { get; set; } = InfoBarSeverity.Informational;

    [ObservableProperty]
    public partial bool IsStatusOpen { get; set; }

    public void Load()
    {
        _isLoading = true;
        try
        {
            var settings = _settingsStore.Load();
            BuildOptionLists(settings);
            CaptureModifierIndex = _modifierValues.IndexOf(settings.CaptureNowHotkey.Modifiers);
            CaptureKeyIndex = _keyValues.IndexOf(settings.CaptureNowHotkey.Key);
            ToggleModifierIndex = _modifierValues.IndexOf(settings.ToggleSessionHotkey.Modifiers);
            ToggleKeyIndex = _keyValues.IndexOf(settings.ToggleSessionHotkey.Key);
            AutoCaptureOnUiChange = settings.AutoCaptureOnUiChange;
            AutoCaptureSettleDelayMs = settings.AutoCaptureSettleDelayMs;
            AutoCaptureMinimumChangePercent = settings.AutoCaptureMinimumChangePercent;
            RepoRootOverride = settings.RepoRootOverride ?? string.Empty;
            OutputFolderRelativePath = settings.OutputFolderRelativePath;
            UpdateDerived();
            StatusMessage = "Changes apply when you select Save.";
            StatusSeverity = InfoBarSeverity.Informational;
            IsStatusOpen = true;
        }
        finally
        {
            _isLoading = false;
        }
    }

    [RelayCommand]
    private void Save()
    {
        var candidate = BuildSettingsFromUi();
        if (!Helper_WorkflowScreenshotHotkey.TryValidate(candidate, out var error))
        {
            StatusMessage = error;
            StatusSeverity = InfoBarSeverity.Error;
            IsStatusOpen = true;
            return;
        }

        try
        {
            candidate.Normalize();
            _settingsStore.Save(candidate);
            _service.ApplySettings();
            UpdateDerived();

            var hotkeyStatus = _service.HotkeyStatus;
            var hotkeysHealthy = !hotkeyStatus.Contains("Could not register", StringComparison.OrdinalIgnoreCase)
                && !hotkeyStatus.Contains("incomplete", StringComparison.OrdinalIgnoreCase);
            if (hotkeysHealthy)
            {
                StatusMessage = "Settings saved. Hotkeys are active.";
                StatusSeverity = InfoBarSeverity.Success;
            }
            else
            {
                StatusMessage = $"Settings saved, but a hotkey could not be registered: {hotkeyStatus}";
                StatusSeverity = InfoBarSeverity.Warning;
            }

            IsStatusOpen = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusMessage = $"Could not save settings: {ex.Message}";
            StatusSeverity = InfoBarSeverity.Error;
            IsStatusOpen = true;
        }
    }

    [RelayCommand]
    private void ResetToDefaults()
    {
        var defaults = Model_WorkflowScreenshotSettings.CreateDefault();
        defaults.Normalize();

        _isLoading = true;
        try
        {
            BuildOptionLists(defaults);
            CaptureModifierIndex = _modifierValues.IndexOf(defaults.CaptureNowHotkey.Modifiers);
            CaptureKeyIndex = _keyValues.IndexOf(defaults.CaptureNowHotkey.Key);
            ToggleModifierIndex = _modifierValues.IndexOf(defaults.ToggleSessionHotkey.Modifiers);
            ToggleKeyIndex = _keyValues.IndexOf(defaults.ToggleSessionHotkey.Key);
            AutoCaptureOnUiChange = defaults.AutoCaptureOnUiChange;
            AutoCaptureSettleDelayMs = defaults.AutoCaptureSettleDelayMs;
            AutoCaptureMinimumChangePercent = defaults.AutoCaptureMinimumChangePercent;
            RepoRootOverride = string.Empty;
            OutputFolderRelativePath = defaults.OutputFolderRelativePath;
            UpdateDerived();
        }
        finally
        {
            _isLoading = false;
        }

        StatusMessage = "Defaults restored. Select Save to apply them.";
        StatusSeverity = InfoBarSeverity.Informational;
        IsStatusOpen = true;
    }

    partial void OnCaptureModifierIndexChanged(int value) => OnHotkeySelectionChanged();

    partial void OnCaptureKeyIndexChanged(int value) => OnHotkeySelectionChanged();

    partial void OnToggleModifierIndexChanged(int value) => OnHotkeySelectionChanged();

    partial void OnToggleKeyIndexChanged(int value) => OnHotkeySelectionChanged();

    partial void OnRepoRootOverrideChanged(string value) => OnPathSettingChanged();

    partial void OnOutputFolderRelativePathChanged(string value) => OnPathSettingChanged();

    private void OnHotkeySelectionChanged()
    {
        if (!_isLoading)
        {
            UpdateDerived();
        }
    }

    private void OnPathSettingChanged()
    {
        if (!_isLoading)
        {
            UpdateDerived();
        }
    }

    private void BuildOptionLists(Model_WorkflowScreenshotSettings settings)
    {
        var modifiers = new List<Enum_WorkflowScreenshotHotkeyModifiers>(Helper_WorkflowScreenshotHotkey.SelectableModifiers);
        if (!modifiers.Contains(settings.CaptureNowHotkey.Modifiers))
        {
            modifiers.Insert(0, settings.CaptureNowHotkey.Modifiers);
        }

        if (!modifiers.Contains(settings.ToggleSessionHotkey.Modifiers))
        {
            modifiers.Insert(0, settings.ToggleSessionHotkey.Modifiers);
        }

        _modifierValues = modifiers;
        ModifierOptions = modifiers.Select(FormatModifiers).ToList();

        var keys = new List<Enum_WorkflowScreenshotHotkeyKey>(Helper_WorkflowScreenshotHotkey.SelectableKeys);
        if (!keys.Contains(settings.CaptureNowHotkey.Key))
        {
            keys.Insert(0, settings.CaptureNowHotkey.Key);
        }

        if (!keys.Contains(settings.ToggleSessionHotkey.Key))
        {
            keys.Insert(0, settings.ToggleSessionHotkey.Key);
        }

        _keyValues = keys;
        KeyOptions = keys.Select(FormatKey).ToList();
    }

    private Model_WorkflowScreenshotSettings BuildSettingsFromUi()
    {
        var defaults = Model_WorkflowScreenshotSettings.CreateDefault();
        var fallbackModifiers = Enum_WorkflowScreenshotHotkeyModifiers.Control | Enum_WorkflowScreenshotHotkeyModifiers.Shift;
        var captureModifiers = CaptureModifierIndex >= 0 && CaptureModifierIndex < _modifierValues.Count
            ? _modifierValues[CaptureModifierIndex]
            : fallbackModifiers;
        var toggleModifiers = ToggleModifierIndex >= 0 && ToggleModifierIndex < _modifierValues.Count
            ? _modifierValues[ToggleModifierIndex]
            : fallbackModifiers;
        var captureKey = CaptureKeyIndex >= 0 && CaptureKeyIndex < _keyValues.Count
            ? _keyValues[CaptureKeyIndex]
            : Enum_WorkflowScreenshotHotkeyKey.F9;
        var toggleKey = ToggleKeyIndex >= 0 && ToggleKeyIndex < _keyValues.Count
            ? _keyValues[ToggleKeyIndex]
            : Enum_WorkflowScreenshotHotkeyKey.F10;

        var settings = new Model_WorkflowScreenshotSettings
        {
            CaptureNowHotkey = new Model_HotkeyBinding { Modifiers = captureModifiers, Key = captureKey },
            ToggleSessionHotkey = new Model_HotkeyBinding { Modifiers = toggleModifiers, Key = toggleKey },
            AutoCaptureOnUiChange = AutoCaptureOnUiChange,
            AutoCaptureSettleDelayMs = double.IsFinite(AutoCaptureSettleDelayMs)
                ? (int)Math.Round(AutoCaptureSettleDelayMs)
                : defaults.AutoCaptureSettleDelayMs,
            AutoCaptureMinimumChangePercent = double.IsFinite(AutoCaptureMinimumChangePercent)
                ? AutoCaptureMinimumChangePercent
                : defaults.AutoCaptureMinimumChangePercent,
            RepoRootOverride = string.IsNullOrWhiteSpace(RepoRootOverride) ? null : RepoRootOverride,
            OutputFolderRelativePath = string.IsNullOrWhiteSpace(OutputFolderRelativePath)
                ? Model_WorkflowScreenshotSettings.DefaultOutputFolderRelativePath
                : OutputFolderRelativePath,
            StepNumberPadding = _service.CurrentSettings.StepNumberPadding,
            AutoDetectWorkflowsByRepo = new Dictionary<string, bool>(
                _service.CurrentSettings.AutoDetectWorkflowsByRepo,
                StringComparer.OrdinalIgnoreCase),
        };
        settings.Normalize();
        return settings;
    }

    private void UpdateDerived()
    {
        var candidate = BuildSettingsFromUi();
        HotkeySummary =
            $"Capture Now: {candidate.CaptureNowHotkey.ToDisplayString()}    |    Start/Stop: {candidate.ToggleSessionHotkey.ToDisplayString()}";
        HotkeyStatus = _service.HotkeyStatus;

        var resolution = Helper_WorkflowScreenshotRepoRoot.Resolve(
            candidate.RepoRootOverride,
            AppContext.BaseDirectory,
            Environment.CurrentDirectory);
        ResolvedRepoRootText = resolution.IsResolved
            ? $"Resolved repo root: {resolution.RepoRoot} ({resolution.Source})"
            : $"Repo root not found: {resolution.Detail}";

        var outputRelative = Service_WorkflowScreenshotWorkspace.NormalizeRelativeOutputPath(candidate.OutputFolderRelativePath);
        OutputPreviewText = resolution.IsResolved && resolution.RepoRoot is not null
            ? $"Screenshots will be saved under: {Path.Combine(resolution.RepoRoot, outputRelative)}"
            : string.Empty;
    }

    private static string FormatModifiers(Enum_WorkflowScreenshotHotkeyModifiers modifiers)
    {
        var parts = new List<string>(4);
        if (modifiers.HasFlag(Enum_WorkflowScreenshotHotkeyModifiers.Control))
        {
            parts.Add("Ctrl");
        }

        if (modifiers.HasFlag(Enum_WorkflowScreenshotHotkeyModifiers.Alt))
        {
            parts.Add("Alt");
        }

        if (modifiers.HasFlag(Enum_WorkflowScreenshotHotkeyModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (modifiers.HasFlag(Enum_WorkflowScreenshotHotkeyModifiers.Windows))
        {
            parts.Add("Win");
        }

        return parts.Count == 0 ? "(none)" : string.Join('+', parts);
    }

    private static string FormatKey(Enum_WorkflowScreenshotHotkeyKey key) =>
        new Model_HotkeyBinding
        {
            Modifiers = Enum_WorkflowScreenshotHotkeyModifiers.None,
            Key = key,
        }.ToDisplayString();
}
