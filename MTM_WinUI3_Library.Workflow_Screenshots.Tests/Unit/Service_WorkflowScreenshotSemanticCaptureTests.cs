using System.Text.Json;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotSemanticCaptureTests
{
    private const string PrivateMarker = "SYNTHETIC-PRIVATE-MARKER-7Q9Z";

    private static (Service_WorkflowScreenshotSession Session, Service_WorkflowScreenshotSemanticCapture Capture, Service_WorkflowScreenshotWorkspace Workspace, TempDirectory Temp)
        CreateCapture(string workflowName, Enum_WorkflowScreenshotCaptureMode mode = Enum_WorkflowScreenshotCaptureMode.Screenshots)
    {
        var temp = new TempDirectory();
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var session = new Service_WorkflowScreenshotSession(workspace, new Service_WorkflowScreenshotManifestStore());
        session.Start(temp.Path, "TestApp", workflowName);
        return (session, new Service_WorkflowScreenshotSemanticCapture(session, mode), workspace, temp);
    }

    private static Model_WorkflowScreenshotControlObservation Control(
        string type,
        string name,
        string? automationId,
        string? className,
        bool isTextInput = false,
        bool isSensitive = false,
        bool isDeclaredSynthetic = false,
        string window = "Training",
        int[]? bounds = null) => new()
        {
            Descriptor = new Model_WorkflowScreenshotControlDescriptor
            {
                Type = type,
                Name = name,
                AutomationId = automationId,
                ClassName = className,
                Bounds = bounds ?? [10, 20, 100, 30],
                WindowLabel = window,
            },
            IsTextInput = isTextInput,
            IsSensitive = isSensitive,
            IsDeclaredSyntheticData = isDeclaredSynthetic,
        };

    private static Model_WorkflowScreenshotActivityLog ReadActivity(Service_WorkflowScreenshotSession session)
    {
        var raw = JsonSerializer.Serialize(session.ActivityLog, WorkflowScreenshotJson.Options);
        return JsonSerializer.Deserialize<Model_WorkflowScreenshotActivityLog>(raw, WorkflowScreenshotJson.Options)!;
    }

    [Fact]
    public void MouseClicks_ShouldRecordButtonDoubleClickWheelAndPreferPointerTargetOverFocus()
    {
        var (session, capture, _, temp) = CreateCapture("Mouse Flow");
        using var cleanup = temp;
        var target = Control("Button", "Open dropdown", "Training.OpenDropdown", "Button", bounds: [40, 80, 120, 36]);
        var focused = Control("Button", "Workflow screenshots", "Training.ScreenshotButton", "Button", bounds: [1000, 10, 140, 30]);

        var click = capture.ObserveMouseClick("left", isDoubleClick: true, target, focused);
        var right = capture.ObserveMouseClick("right", isDoubleClick: false, target: null, focused);
        var middle = capture.ObserveMouseClick("middle", isDoubleClick: false, target, focused: null);
        var wheel = capture.ObserveMouseWheel(-120, target: null, focused);
        capture.ObserveMouseClick("x1", false, target, focused).Should().BeNull();

        click.Should().NotBeNull();
        click!.Category.Should().Be(Enum_WorkflowScreenshotActivityCategory.Interaction);
        click.Action.Should().Be("invoke");
        click.Button.Should().Be("left");
        click.DoubleClick.Should().BeTrue();
        click.WindowTitle.Should().Be("Training");
        click.ControlId.Should().NotBeNull();
        var targetControlId = click.ControlId!;
        right!.ControlId.Should().NotBeNull().And.NotBe(targetControlId);
        right.Button.Should().Be("right");
        middle!.Button.Should().Be("middle");
        middle.ControlId.Should().Be(targetControlId);
        wheel!.Action.Should().Be("wheel");
        wheel.WheelDelta.Should().Be(-120);
        wheel.ControlId.Should().Be(right.ControlId);
        ControlRegistryContains(session, targetControlId).Should().BeTrue();
        ControlRegistryContains(session, right.ControlId!).Should().BeTrue();
    }

    [Fact]
    public void NavigationKeys_ShouldBecomeSingleClickEquivalents_AndOtherKeysAreNotRecorded()
    {
        var (session, capture, _, temp) = CreateCapture("Navigation Flow");
        using var cleanup = temp;
        var focused = Control("Button", "Start Capture", "Initialize.Start", "Button");

        var cases = new (string Key, string? Modifiers, string Expected)[]
        {
            ("Tab", null, "Tab"),
            ("Enter", null, "Enter"),
            ("ArrowLeft", "Shift", "Left"),
            ("Right", null, "Right"),
            ("Up", "Ctrl+Shift", "Up"),
            ("Down", null, "Down"),
        };
        var events = new List<Model_WorkflowScreenshotActivityEvent>();
        foreach (var item in cases)
        {
            var recorded = capture.ObserveKeyPress(item.Key, item.Modifiers, focused);
            recorded.Should().NotBeNull();
            events.Add(recorded!);
        }

        capture.ObserveKeyPress("A", null, focused).Should().BeNull();
        capture.ObserveKeyPress("7", null, focused).Should().BeNull();
        capture.ObserveKeyPress("Space", null, focused).Should().BeNull();

        events.Should().OnlyContain(item => item.Category == Enum_WorkflowScreenshotActivityCategory.Interaction);
        events.Select(item => item.Action).Should().OnlyContain(action => action == "invoke");
        events.Select(item => item.Key).Should().Equal(cases.Select(item => item.Expected));
        events.Select(item => item.Modifiers).Should().Equal(cases.Select(item => item.Modifiers));
        events.Should().OnlyContain(item => item.ControlId != null);
        var activity = ReadActivity(session);
        activity.Events.Count(item => item.Category == Enum_WorkflowScreenshotActivityCategory.Interaction)
            .Should().Be(cases.Length);
        activity.Events.Should().NotContain(item => item.Key == "A" || item.Key == "7" || item.Key == "Space");
    }

    [Fact]
    public void TextEdits_ShouldNeverEmitWhileTyping_AndCommitOnlyAtFocusLossEnterTabOrUnrelatedUiChange()
    {
        var (session, capture, _, temp) = CreateCapture("Commit Flow");
        using var cleanup = temp;
        var rack = Control("Edit", "Fictional rack", "TestHost.FictionalRack", "TextBox", isTextInput: true, isDeclaredSynthetic: true);
        var other = Control("Button", "Open dropdown", "TestHost.OpenDropdown", "Button");

        capture.ObserveTextChanged(rack, "A");
        capture.ObserveTextChanged(rack, "A-12");
        ReadActivity(session).Events.Should().ContainSingle();

        var committed = capture.ObserveFocusChanged(other);

        committed.Should().NotBeNull();
        committed!.Action.Should().Be("commit");
        committed.Category.Should().Be(Enum_WorkflowScreenshotActivityCategory.Interaction);
        committed.Value.Should().Be("A-12");
        committed.Redacted.Should().BeNull();
        committed.ControlId.Should().NotBeNull();
        capture.ObserveFocusChanged(other).Should().BeNull();
        capture.ObserveUiChange(false).Should().BeNull();

        capture.ObserveFocusChanged(rack);
        capture.ObserveTextChanged(rack, "B-14");
        capture.ObserveUiChange(isInsideActiveTextBox: true).Should().BeNull();
        var unrelated = capture.ObserveUiChange(isInsideActiveTextBox: false);
        unrelated.Should().NotBeNull();
        unrelated!.Value.Should().Be("B-14");
        capture.ObserveUiChange(isInsideActiveTextBox: false).Should().BeNull();

        capture.ObserveTextChanged(rack, "C-03");
        var keyed = capture.ObserveKeyPress("Enter", null, rack);
        ReadActivity(session).Events.Count(item => item.Action == "commit").Should().Be(3);
        keyed.Should().NotBeNull();
        keyed!.Action.Should().Be("invoke");
        keyed.Key.Should().Be("Enter");
        var afterEnterNoEdit = capture.ObserveKeyPress("Tab", null, rack);
        afterEnterNoEdit!.Action.Should().Be("invoke");
        ReadActivity(session).Events.Count(item => item.Action == "commit").Should().Be(3);
        capture.ObserveTextChanged(rack, "D-04");
        capture.ObserveKeyPress("Tab", null, rack);
        ReadActivity(session).Events.Count(item => item.Action == "commit").Should().Be(4);
    }

    [Theory]
    [InlineData(Enum_WorkflowScreenshotCaptureMode.Screenshots)]
    [InlineData(Enum_WorkflowScreenshotCaptureMode.Video)]
    public void PrivateMarker_ShouldNeverAppearInActivityOrControls_InBothCaptureModes(Enum_WorkflowScreenshotCaptureMode mode)
    {
        var temp = new TempDirectory();
        try
        {
            var workspace = new Service_WorkflowScreenshotWorkspace();
            var session = new Service_WorkflowScreenshotSession(workspace, new Service_WorkflowScreenshotManifestStore());
            session.Start(temp.Path, "TestApp", "Privacy Flow");
            var capture = new Service_WorkflowScreenshotSemanticCapture(session, mode);
            capture.CaptureMode.Should().Be(mode);

            var password = Control("Edit", "Protected test field", "TestHost.ProtectedField", "PasswordBox", isTextInput: true, isSensitive: true, isDeclaredSynthetic: true);
            capture.ObserveTextChanged(password, PrivateMarker);
            var secretCommit = capture.ObserveFocusChanged(Control("Button", "Open preview", "TestHost.OpenPreview", "Button"));
            secretCommit.Should().NotBeNull();
            secretCommit!.Redacted.Should().BeTrue();
            secretCommit.Value.Should().BeNull();

            var freeText = Control("Edit", "Fictional rack", "TestHost.FictionalRack", "TextBox", isTextInput: true, isDeclaredSynthetic: false);
            capture.ObserveTextChanged(freeText, PrivateMarker);
            var redactedCommit = capture.ObserveFocusChanged(Control("Button", "Show flyout", "TestHost.ShowFlyout", "Button"));
            redactedCommit.Should().NotBeNull();
            redactedCommit!.Redacted.Should().BeTrue();
            redactedCommit.Value.Should().BeNull();
            capture.ObserveKeyPress("A", null, freeText);
            capture.ObserveMouseClick("left", false, freeText, null);

            var paths = workspace.GetPaths(temp.Path, "Privacy Flow");
            var activityText = File.ReadAllText(paths.ActivityLogFilePath);
            var controlsText = File.ReadAllText(paths.ControlsFilePath);
            activityText.Should().NotContain(PrivateMarker);
            controlsText.Should().NotContain(PrivateMarker);
            activityText.Should().Contain("\"redacted\": true");
            activityText.Should().NotContain("\"value\"");
        }
        finally
        {
            temp.Dispose();
        }
    }

    [Fact]
    public void PasswordClassOrType_ShouldBeTreatedAsSensitive_EvenWithoutTheFlag()
    {
        var (session, capture, _, temp) = CreateCapture("Auto Sensitive Flow");
        using var cleanup = temp;
        var passwordByClass = Control("Edit", "Protected test field", "TestHost.ProtectedField", "PasswordBox", isTextInput: true, isDeclaredSynthetic: true);
        capture.ObserveTextChanged(passwordByClass, PrivateMarker);
        var committed = capture.ObserveFocusChanged(null);
        committed.Should().NotBeNull();
        committed!.Redacted.Should().BeTrue();
        committed.Value.Should().BeNull();
        ReadActivity(session).Events.Should().NotContain(item => item.Value != null && item.Value.Contains(PrivateMarker));
    }

    [Fact]
    public void ForwardedExceptionsAndProperties_ShouldNotLeakPrivateContent()
    {
        var exception = new InvalidOperationException($"Failed for {PrivateMarker}");
        Helper_WorkflowScreenshotEventSanitizer.SanitizeExceptionType(exception).Should().Be("System.InvalidOperationException");
        Helper_WorkflowScreenshotEventSanitizer.SanitizeExceptionMessage(exception).Should().Be("[redacted]");
        Helper_WorkflowScreenshotEventSanitizer.SanitizePropertyValue("password", PrivateMarker).Should().Be("[redacted]");
        Helper_WorkflowScreenshotEventSanitizer.SanitizePropertyValue("debugPayload", new object()).Should().Be("[redacted]");
        Helper_WorkflowScreenshotEventSanitizer.SanitizeLabel($"Fictional rack\t{PrivateMarker}\r\n").Should().NotContain("\t");
    }

    [Fact]
    public void CallsOutsideActiveSession_ShouldBeIgnored_AndLateCallbacksShouldNotLeak()
    {
        var temp = new TempDirectory();
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var session = new Service_WorkflowScreenshotSession(workspace, new Service_WorkflowScreenshotManifestStore());
        var capture = new Service_WorkflowScreenshotSemanticCapture(session);
        var rack = Control("Edit", "Fictional rack", "TestHost.FictionalRack", "TextBox", isTextInput: true, isDeclaredSynthetic: true);

        capture.ObserveMouseClick("left", false, rack, null).Should().BeNull();
        capture.ObserveKeyPress("Tab", null, rack).Should().BeNull();
        capture.ObserveTextChanged(rack, PrivateMarker);
        capture.HasPendingTextEdit.Should().BeFalse();

        session.Start(temp.Path, "TestApp", "Inactive Callback Flow");
        capture.ObserveTextChanged(rack, PrivateMarker);
        session.Stop();
        var paths = workspace.GetPaths(temp.Path, "Inactive Callback Flow");
        var finalActivity = File.ReadAllText(paths.ActivityLogFilePath);

        capture.ObserveFocusChanged(null).Should().BeNull();
        capture.ObserveMouseClick("left", false, rack, null).Should().BeNull();
        capture.ObserveKeyPress("Tab", null, rack).Should().BeNull();
        capture.ObserveUiChange(false).Should().BeNull();

        File.ReadAllText(paths.ActivityLogFilePath).Should().Be(finalActivity);
        finalActivity.Should().NotContain(PrivateMarker);
    }

    private static bool ControlRegistryContains(Service_WorkflowScreenshotSession session, string controlId)
    {
        var path = session.Paths!.ControlsFilePath;
        var controls = new Service_WorkflowScreenshotControlsStore().Load(path);
        return controls is not null && controls.Controls.ContainsKey(controlId);
    }
}
