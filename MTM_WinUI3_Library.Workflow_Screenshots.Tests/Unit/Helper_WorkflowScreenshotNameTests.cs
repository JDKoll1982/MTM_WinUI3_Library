using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Helper_WorkflowScreenshotNameTests
{
    [Fact]
    public void TryNormalize_ShouldReturnTrimmedName_WhenValidWorkflowNameProvided()
    {
        var valid = Helper_WorkflowScreenshotName.TryNormalize("  Receiving Guided - Day 1  ", out var normalized, out var error);

        valid.Should().BeTrue();
        normalized.Should().Be("Receiving Guided - Day 1");
        error.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad/name")]
    [InlineData("bad\\name")]
    [InlineData("bad:name")]
    [InlineData("bad*name")]
    [InlineData("bad?name")]
    [InlineData("bad\"name")]
    [InlineData("bad<name")]
    [InlineData("bad>name")]
    [InlineData("bad|name")]
    [InlineData("CON")]
    [InlineData("con.txt")]
    [InlineData("NUL")]
    [InlineData("COM1")]
    [InlineData("LPT9.log")]
    [InlineData("trailing.")]
    [InlineData(".")]
    [InlineData("..")]
    public void TryNormalize_ShouldRejectInvalidName_WhenNameIsNotFileNameSafe(string candidate)
    {
        var valid = Helper_WorkflowScreenshotName.TryNormalize(candidate, out _, out var error);

        valid.Should().BeFalse();
        error.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void TryNormalize_ShouldRejectName_WhenLongerThanMaximum()
    {
        var tooLong = new string('a', Helper_WorkflowScreenshotName.MaxWorkflowNameLength + 1);

        var valid = Helper_WorkflowScreenshotName.TryNormalize(tooLong, out _, out var error);

        valid.Should().BeFalse();
        error.Should().Contain(Helper_WorkflowScreenshotName.MaxWorkflowNameLength.ToString());
    }

    [Theory]
    [InlineData("Receiving Guided", 1, 3, "Receiving Guided-001.png")]
    [InlineData("Receiving Guided", 12, 3, "Receiving Guided-012.png")]
    [InlineData("Flow", 7, 2, "Flow-07.png")]
    [InlineData("Flow", 7, 1, "Flow-7.png")]
    public void GetStepFileName_ShouldZeroPadStepNumber_WhenWorkflowNameProvided(
        string workflowName,
        int stepNumber,
        int padding,
        string expected)
    {
        Helper_WorkflowScreenshotName.GetStepFileName(workflowName, stepNumber, padding).Should().Be(expected);
    }

    [Fact]
    public void GetStepFileName_ShouldThrow_WhenStepNumberIsNotPositive()
    {
        var act = () => Helper_WorkflowScreenshotName.GetStepFileName("Flow", 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ToDisplayString_ShouldCombineModifiersAndKey_WhenBindingIsComplete()
    {
        var binding = new Model_HotkeyBinding
        {
            Modifiers = Enum_WorkflowScreenshotHotkeyModifiers.Control | Enum_WorkflowScreenshotHotkeyModifiers.Shift,
            Key = Enum_WorkflowScreenshotHotkeyKey.F9,
        };

        binding.IsComplete.Should().BeTrue();
        binding.ToDisplayString().Should().Be("Ctrl+Shift+F9");
    }

    [Fact]
    public void ToDisplayString_ShouldFormatDigitKeysWithoutDPrefix()
    {
        var binding = new Model_HotkeyBinding
        {
            Modifiers = Enum_WorkflowScreenshotHotkeyModifiers.Control | Enum_WorkflowScreenshotHotkeyModifiers.Alt,
            Key = Enum_WorkflowScreenshotHotkeyKey.D0,
        };

        binding.ToDisplayString().Should().Be("Ctrl+Alt+0");
    }

    [Fact]
    public void TryValidate_ShouldRejectDuplicateHotkeys_WhenBindingsMatch()
    {
        var settings = Model_WorkflowScreenshotSettings.CreateDefault();
        settings.ToggleSessionHotkey = settings.CaptureNowHotkey.Clone();

        var valid = Helper_WorkflowScreenshotHotkey.TryValidate(settings, out var error);

        valid.Should().BeFalse();
        error.Should().Contain("different hotkeys");
    }

    [Fact]
    public void TryValidate_ShouldAcceptDefaults_WhenCreatedFromDefaults()
    {
        var valid = Helper_WorkflowScreenshotHotkey.TryValidate(
            Model_WorkflowScreenshotSettings.CreateDefault(),
            out var error);

        valid.Should().BeTrue();
        error.Should().BeEmpty();
    }
}
