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
        settings.SetAutoDetectForRepo(@"C:\work\repo", true);
        settings.SetAutoDetectForRepo(@"C:\work\other-repo", false);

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
        loaded.IsAutoDetectEnabledForRepo(@"C:\work\repo").Should().BeTrue();
        loaded.IsAutoDetectEnabledForRepo(@"c:\WORK\REPO\").Should().BeTrue();
        loaded.IsAutoDetectEnabledForRepo(@"C:\work\other-repo").Should().BeFalse();
        loaded.IsAutoDetectEnabledForRepo(@"C:\work\unconfigured").Should().BeFalse();
    }

    [Fact]
    public void SetAutoDetectForRepo_ShouldKeepIndependentSettingsPerRepo()
    {
        var settings = new Model_WorkflowScreenshotSettings();
        settings.SetAutoDetectForRepo(@"C:\work\repo-a", true);
        settings.SetAutoDetectForRepo(@"C:\work\repo-b", false);
        settings.SetAutoDetectForRepo(@"C:\work\repo-a\", true);

        settings.IsAutoDetectEnabledForRepo(@"C:\work\repo-a").Should().BeTrue();
        settings.IsAutoDetectEnabledForRepo(@"C:\work\repo-b").Should().BeFalse();

        var clone = settings.Clone();
        clone.SetAutoDetectForRepo(@"C:\work\repo-c", true);
        settings.IsAutoDetectEnabledForRepo(@"C:\work\repo-c").Should().BeFalse();
        clone.IsAutoDetectEnabledForRepo(@"C:\work\repo-a").Should().BeTrue();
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
