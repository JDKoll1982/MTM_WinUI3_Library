using System.Text.Json;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotSettingsStoreTests
{
    [Fact]
    public void Load_ShouldReturnDefaults_WhenFileDoesNotExist()
    {
        using var temp = new TempDirectory();
        var store = new Service_WorkflowScreenshotSettingsStore(temp.Combine("settings.json"));

        var settings = store.Load();

        settings.CaptureNowHotkey.Key.Should().Be(Enum_WorkflowScreenshotHotkeyKey.F9);
        settings.ToggleSessionHotkey.Key.Should().Be(Enum_WorkflowScreenshotHotkeyKey.F10);
        settings.AutoCaptureOnUiChange.Should().BeTrue();
        settings.AutoCaptureSettleDelayMs.Should().Be(Model_WorkflowScreenshotSettings.DefaultAutoCaptureSettleDelayMs);
        settings.OutputFolderRelativePath.Should().Be(Path.Combine("docs", "Tutorial Screenshots"));
    }

    [Fact]
    public void SaveAndLoad_ShouldRoundTripCustomSettings()
    {
        using var temp = new TempDirectory();
        var store = new Service_WorkflowScreenshotSettingsStore(temp.Combine("nested", "settings.json"));
        var settings = new Model_WorkflowScreenshotSettings
        {
            CaptureNowHotkey = new Model_HotkeyBinding
            {
                Modifiers = Enum_WorkflowScreenshotHotkeyModifiers.Control | Enum_WorkflowScreenshotHotkeyModifiers.Alt,
                Key = Enum_WorkflowScreenshotHotkeyKey.S,
            },
            ToggleSessionHotkey = new Model_HotkeyBinding
            {
                Modifiers = Enum_WorkflowScreenshotHotkeyModifiers.Control | Enum_WorkflowScreenshotHotkeyModifiers.Alt,
                Key = Enum_WorkflowScreenshotHotkeyKey.W,
            },
            AutoCaptureOnUiChange = false,
            AutoCaptureSettleDelayMs = 1200,
            AutoCaptureMinimumChangePercent = 3.25,
            RepoRootOverride = @"C:\work\repo",
            OutputFolderRelativePath = "docs/captures",
            StepNumberPadding = 2,
        };

        store.Save(settings);
        var loaded = store.Load();

        loaded.CaptureNowHotkey.Modifiers.Should().Be(settings.CaptureNowHotkey.Modifiers);
        loaded.CaptureNowHotkey.Key.Should().Be(Enum_WorkflowScreenshotHotkeyKey.S);
        loaded.ToggleSessionHotkey.Modifiers.Should().Be(settings.ToggleSessionHotkey.Modifiers);
        loaded.ToggleSessionHotkey.Key.Should().Be(Enum_WorkflowScreenshotHotkeyKey.W);
        loaded.AutoCaptureOnUiChange.Should().BeFalse();
        loaded.AutoCaptureSettleDelayMs.Should().Be(1200);
        loaded.AutoCaptureMinimumChangePercent.Should().Be(3.25);
        loaded.RepoRootOverride.Should().Be(@"C:\work\repo");
        loaded.OutputFolderRelativePath.Should().Be(Path.Combine("docs", "captures"));
        loaded.StepNumberPadding.Should().Be(2);
    }

    [Fact]
    public void Load_ShouldIgnoreLegacyRepoAutoDetectKey_AndSaveShouldDropIt()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("settings.json");
        File.WriteAllText(path, """
            {
              "captureNowHotkey": { "modifiers": "Control, Shift", "key": "F8" },
              "toggleSessionHotkey": { "modifiers": "Control, Shift", "key": "F11" },
              "autoCaptureOnUiChange": true,
              "autoCaptureSettleDelayMs": 900,
              "autoCaptureMinimumChangePercent": 2.5,
              "repoRootOverride": "C:\\SyntheticRepo",
              "outputFolderRelativePath": "docs/Synthetic Captures",
              "stepNumberPadding": 4,
              "autoDetectWorkflowsByRepo": { "C:\\SyntheticRepo": true }
            }
            """);
        var store = new Service_WorkflowScreenshotSettingsStore(path);

        var loaded = store.Load();

        loaded.CaptureNowHotkey.Key.Should().Be(Enum_WorkflowScreenshotHotkeyKey.F8);
        loaded.ToggleSessionHotkey.Key.Should().Be(Enum_WorkflowScreenshotHotkeyKey.F11);
        loaded.AutoCaptureSettleDelayMs.Should().Be(900);
        loaded.AutoCaptureMinimumChangePercent.Should().Be(2.5);
        loaded.RepoRootOverride.Should().Be(@"C:\SyntheticRepo");
        loaded.StepNumberPadding.Should().Be(4);

        store.Save(loaded);

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        document.RootElement.TryGetProperty("autoDetectWorkflowsByRepo", out _).Should().BeFalse();
        var reloaded = store.Load();
        reloaded.CaptureNowHotkey.Key.Should().Be(Enum_WorkflowScreenshotHotkeyKey.F8);
        reloaded.ToggleSessionHotkey.Key.Should().Be(Enum_WorkflowScreenshotHotkeyKey.F11);
        reloaded.AutoCaptureSettleDelayMs.Should().Be(900);
        reloaded.AutoCaptureMinimumChangePercent.Should().Be(2.5);
    }

    [Fact]
    public void Load_ShouldDefaultLastCaptureModeToScreenshots_OnFirstRun()
    {
        using var temp = new TempDirectory();
        var store = new Service_WorkflowScreenshotSettingsStore(temp.Combine("settings.json"));

        store.Load().LastCaptureMode.Should().Be(Enum_WorkflowScreenshotCaptureMode.Screenshots);
    }

    [Fact]
    public void SaveAndLoad_ShouldPersistLastCaptureModeAcrossRestart()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("settings.json");
        var store = new Service_WorkflowScreenshotSettingsStore(path);
        var settings = store.Load();
        settings.LastCaptureMode = Enum_WorkflowScreenshotCaptureMode.Video;

        store.Save(settings);
        var restartedStore = new Service_WorkflowScreenshotSettingsStore(path);

        restartedStore.Load().LastCaptureMode.Should().Be(Enum_WorkflowScreenshotCaptureMode.Video);
    }

    [Theory]
    [InlineData("\"hologram\"")]
    [InlineData("7")]
    [InlineData("null")]
    public void Load_ShouldFallbackToScreenshots_WhenStoredModeIsInvalid_AndPreserveOtherSettings(string storedModeJson)
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("settings.json");
        File.WriteAllText(path, $$"""
            {
              "captureNowHotkey": { "modifiers": "Control, Alt", "key": "F8" },
              "autoCaptureSettleDelayMs": 1500,
              "autoCaptureMinimumChangePercent": 4.5,
              "lastCaptureMode": {{storedModeJson}}
            }
            """);
        var store = new Service_WorkflowScreenshotSettingsStore(path);

        var loaded = store.Load();

        loaded.LastCaptureMode.Should().Be(Enum_WorkflowScreenshotCaptureMode.Screenshots);
        loaded.CaptureNowHotkey.Key.Should().Be(Enum_WorkflowScreenshotHotkeyKey.F8);
        loaded.AutoCaptureSettleDelayMs.Should().Be(1500);
        loaded.AutoCaptureMinimumChangePercent.Should().Be(4.5);
    }

    [Fact]
    public void Normalize_ShouldClampSettleDelayAtBothBounds_AndKeepSeventyHundredMillisecondDefault()
    {
        Model_WorkflowScreenshotSettings.CreateDefault().AutoCaptureSettleDelayMs.Should().Be(700);
        var low = new Model_WorkflowScreenshotSettings { AutoCaptureSettleDelayMs = 5 };
        var high = new Model_WorkflowScreenshotSettings { AutoCaptureSettleDelayMs = 99999 };
        low.Normalize();
        high.Normalize();
        low.AutoCaptureSettleDelayMs.Should().Be(100);
        high.AutoCaptureSettleDelayMs.Should().Be(5000);
    }

    [Fact]
    public void Load_ShouldReturnDefaults_WhenFileIsCorrupt()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("settings.json");
        File.WriteAllText(path, "{ not valid json");
        var store = new Service_WorkflowScreenshotSettingsStore(path);

        var settings = store.Load();

        settings.CaptureNowHotkey.Key.Should().Be(Enum_WorkflowScreenshotHotkeyKey.F9);
        settings.AutoCaptureSettleDelayMs.Should().Be(Model_WorkflowScreenshotSettings.DefaultAutoCaptureSettleDelayMs);
    }

    [Fact]
    public void Normalize_ShouldClampValuesAndFallbackOutputPath_WhenValuesAreInvalid()
    {
        var settings = new Model_WorkflowScreenshotSettings
        {
            AutoCaptureSettleDelayMs = 5,
            AutoCaptureMinimumChangePercent = -4,
            StepNumberPadding = 99,
            OutputFolderRelativePath = "../outside",
            RepoRootOverride = "   ",
        };

        settings.Normalize();

        settings.AutoCaptureSettleDelayMs.Should().Be(100);
        settings.AutoCaptureMinimumChangePercent.Should().Be(0);
        settings.StepNumberPadding.Should().Be(6);
        settings.OutputFolderRelativePath.Should().Be(Path.Combine("docs", "Tutorial Screenshots"));
        settings.RepoRootOverride.Should().BeNull();
    }
}
