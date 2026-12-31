using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotSemanticLogTests
{
    private static (Service_WorkflowScreenshotSession Session, Service_WorkflowScreenshotWorkspace Workspace, TestTimeProvider Time)
        CreateSession(IService_WorkflowScreenshotManifestStore? manifestStore = null)
    {
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var time = new TestTimeProvider();
        return (
            new Service_WorkflowScreenshotSession(workspace, manifestStore ?? new Service_WorkflowScreenshotManifestStore(), time),
            workspace,
            time);
    }

    private static Model_WorkflowScreenshotControlDescriptor ButtonControl(string automationId, string name, int[] bounds, string window = "Training") =>
        new()
        {
            Type = "Button",
            Name = name,
            AutomationId = automationId,
            ClassName = "Button",
            Bounds = bounds,
            WindowLabel = window,
        };

    [Fact]
    public void Start_ShouldWriteActivitySchemaVersion2AndEmptyControlsCompanion_BesideManifest()
    {
        using var temp = new TempDirectory();
        var (session, workspace, time) = CreateSession();

        var result = session.Start(temp.Path, "TestApp", "Training Flow");

        result.Success.Should().BeTrue();
        var paths = workspace.GetPaths(temp.Path, "Training Flow");
        paths.ActivityLogFilePath.Should().EndWith("Training Flow.activity.json");
        File.Exists(paths.ActivityLogFilePath).Should().BeTrue();
        File.Exists(paths.ControlsFilePath).Should().BeTrue();
        using var activityDocument = JsonDocument.Parse(File.ReadAllText(paths.ActivityLogFilePath));
        activityDocument.RootElement.GetProperty("schemaVersion").GetInt32().Should().Be(2);
        var started = activityDocument.RootElement.GetProperty("events")[0];
        started.GetProperty("sequence").GetInt64().Should().Be(1);
        started.GetProperty("timestampUtc").GetDateTimeOffset().Should().Be(time.UtcNow);
        started.GetProperty("timestampUtc").GetDateTimeOffset().Offset.Should().Be(TimeSpan.Zero);
        started.GetProperty("elapsedMs").GetDouble().Should().Be(0);
        started.GetProperty("category").GetString().Should().Be("App");
        started.GetProperty("action").GetString().Should().Be("sessionStarted");

        using var controlsDocument = JsonDocument.Parse(File.ReadAllText(paths.ControlsFilePath));
        controlsDocument.RootElement.GetProperty("schemaVersion").GetInt32().Should().Be(2);
        controlsDocument.RootElement.GetProperty("controls").EnumerateObject().Should().BeEmpty();
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(paths.ManifestFilePath);
        manifest!.ActivityFileName.Should().Be("Training Flow.activity.json");
    }

    [Fact]
    public void Lifecycle_ShouldKeepApprovedEventsWithMonotonicSequenceAndElapsedMilliseconds()
    {
        using var temp = new TempDirectory();
        var (session, workspace, time) = CreateSession();
        session.Start(temp.Path, "TestApp", "Lifecycle Flow");
        time.UtcNow = time.UtcNow.AddSeconds(1);
        session.SaveCapture(TestImages.CreatePng(8, 8, SkiaSharp.SKColors.White), Enum_WorkflowScreenshotCaptureTrigger.Manual, "Manual");
        time.UtcNow = time.UtcNow.AddSeconds(1);
        session.MarkWorkflowCompleted();
        time.UtcNow = time.UtcNow.AddSeconds(1);
        session.Stop();

        var activity = JsonSerializer.Deserialize<Model_WorkflowScreenshotActivityLog>(
            File.ReadAllText(workspace.GetPaths(temp.Path, "Lifecycle Flow").ActivityLogFilePath),
            WorkflowScreenshotJson.Options)!;
        activity.SchemaVersion.Should().Be(2);
        activity.Events.Select(item => item.Action).Should().Equal("sessionStarted", "captureSaved", "workflowCompleted", "sessionStopped");
        activity.Events.Select(item => item.Sequence).Should().Equal([1, 2, 3, 4]);
        activity.Events.Select(item => item.ElapsedMs).Should().Equal(0, 1000, 2000, 3000);
        activity.Events.Should().OnlyContain(item => item.TimestampUtc.Offset == TimeSpan.Zero);
    }

    [Fact]
    public void SemanticInteractionEvents_ShouldMatchV2FixtureShape_AndReferenceRegisteredControls()
    {
        using var temp = new TempDirectory();
        var (session, workspace, time) = CreateSession();
        session.Start(temp.Path, "TestApp", "Training");
        var first = session.RegisterControl(new Model_WorkflowScreenshotControlDescriptor
        {
            Type = "Button",
            Name = "Preview",
            AutomationId = "Training.Preview",
            ClassName = "Button",
            Bounds = [40, 80, 120, 36],
            WindowLabel = "Training",
        });
        var second = session.RegisterControl(new Model_WorkflowScreenshotControlDescriptor
        {
            Type = "Edit",
            Name = "Protected field",
            AutomationId = "Training.Private",
            ClassName = "PasswordBox",
            Bounds = [40, 140, 240, 36],
            WindowLabel = "Training",
        });
        first.Should().Be("c1");
        second.Should().Be("c2");
        time.UtcNow = time.UtcNow.AddSeconds(1);
        session.AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.Interaction,
            "invoke",
            configure: item => item.ControlId = "c1");
        time.UtcNow = time.UtcNow.AddSeconds(1);
        session.AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.Interaction,
            "commit",
            configure: item =>
            {
                item.ControlId = "c2";
                item.Redacted = true;
            });
        session.MarkWorkflowIncomplete();
        session.SaveActivityLog();

        var paths = workspace.GetPaths(temp.Path, "Training");
        var expectedEvents = new[]
        {
            (Sequence: 1L, Timestamp: "2026-12-29T12:00:00Z", ElapsedMs: 0d, Category: "App", Action: "sessionStarted", ControlId: (string?)null, Redacted: (bool?)null),
            (Sequence: 2L, Timestamp: "2026-12-29T12:00:01Z", ElapsedMs: 1000d, Category: "Interaction", Action: "invoke", ControlId: (string?)"c1", Redacted: (bool?)null),
            (Sequence: 3L, Timestamp: "2026-12-29T12:00:02Z", ElapsedMs: 2000d, Category: "Interaction", Action: "commit", ControlId: (string?)"c2", Redacted: (bool?)true),
            (Sequence: 4L, Timestamp: "2026-12-29T12:00:02Z", ElapsedMs: 2000d, Category: "App", Action: "workflowIncomplete", ControlId: (string?)null, Redacted: (bool?)null),
        };
        var actualActivity = JsonNode.Parse(File.ReadAllText(paths.ActivityLogFilePath))!;
        actualActivity["schemaVersion"]!.GetValue<int>().Should().Be(2);
        actualActivity["workflowName"]!.GetValue<string>().Should().Be("Training");
        var actualEvents = actualActivity["events"]!.AsArray();
        actualEvents.Should().HaveCount(expectedEvents.Length);
        for (var index = 0; index < expectedEvents.Length; index++)
        {
            var expected = expectedEvents[index];
            var actual = actualEvents[index]!.AsObject();
            actual.ContainsKey("sequence").Should().BeTrue();
            actual["sequence"]!.GetValue<long>().Should().Be(expected.Sequence);
            actual["timestampUtc"]!.GetValue<DateTimeOffset>().Should().Be(DateTimeOffset.Parse(expected.Timestamp));
            actual["elapsedMs"]!.GetValue<double>().Should().Be(expected.ElapsedMs);
            actual["category"]!.GetValue<string>().Should().Be(expected.Category);
            actual["action"]!.GetValue<string>().Should().Be(expected.Action);
            actual.ContainsKey("controlId").Should().Be(expected.ControlId is not null);
            if (expected.ControlId is not null)
            {
                actual["controlId"]!.GetValue<string>().Should().Be(expected.ControlId);
            }

            actual.ContainsKey("redacted").Should().Be(expected.Redacted is true);
            if (expected.Redacted is true)
            {
                actual["redacted"]!.GetValue<bool>().Should().BeTrue();
            }
        }

        var expectedControls = JsonNode.Parse(
            """{"schemaVersion":2,"controls":{"c1":{"t":"Button","n":"Preview","id":"Training.Preview","c":"Button","r":[40,80,120,36],"w":"Training"},"c2":{"t":"Edit","n":"Protected field","id":"Training.Private","c":"PasswordBox","r":[40,140,240,36],"w":"Training"}}}""")!;
        var actualControls = JsonNode.Parse(File.ReadAllText(paths.ControlsFilePath))!;
        JsonNode.DeepEquals(actualControls, expectedControls).Should().BeTrue();
    }

    [Fact]
    public void ControlRegistry_ShouldDeduplicateRepeatedDescriptors_AndKeepStableIdentityAcrossResume()
    {
        var registry = new Service_WorkflowScreenshotControlRegistry();
        var descriptor = ButtonControl("Training.Preview", "Preview", [40, 80, 120, 36]);

        registry.Register(descriptor).Should().Be("c1");
        registry.Register(descriptor).Should().Be("c1");
        registry.Register(ButtonControl("Training.Preview", "Preview", [44, 80, 120, 36])).Should().Be("c1");
        registry.Register(ButtonControl("Training.Other", "Other", [1, 2, 3, 4], "Training")).Should().Be("c2");
        registry.Register(ButtonControl("Training.Preview2", "Preview", [40, 80, 120, 36], "Training secondary")).Should().Be("c3");
        registry.Count.Should().Be(3);
        registry.Controls["c1"].Bounds.Should().Equal(44, 80, 120, 36);

        var resumed = new Service_WorkflowScreenshotControlRegistry(registry.ToFile());
        resumed.Contains("c1").Should().BeTrue();
        resumed.Register(descriptor).Should().Be("c1");
        resumed.Register(ButtonControl("Training.New", "New", [0, 0, 10, 10])).Should().Be("c4");
    }

    [Fact]
    public void ControlsStore_ShouldRoundTripAndRejectUnsupportedSchemaVersions()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("Flow.controls.json");
        var store = new Service_WorkflowScreenshotControlsStore();
        store.Load(path).Should().BeNull();
        var file = new Model_WorkflowScreenshotControlsFile
        {
            Controls =
            {
                ["c1"] = ButtonControl("Training.Preview", "Preview\nbutton", [40, 80, 120, 36]),
            },
        };

        store.Save(path, file);

        var loaded = store.Load(path)!;
        loaded.SchemaVersion.Should().Be(2);
        loaded.Controls.Should().ContainKey("c1");
        loaded.Controls["c1"].Name.Should().Be("Preview\nbutton");
        File.WriteAllText(path, """{ "schemaVersion": 3, "controls": {} }""");
        store.Invoking(item => item.Load(path))
            .Should().Throw<WorkflowScreenshotControlsException>()
            .WithMessage("*Unsupported controls schemaVersion 3*");
    }

    [Fact]
    public void ActivityEvent_ShouldRejectUnregisteredControlReference_AndLeaveNoDanglingId()
    {
        using var temp = new TempDirectory();
        var (session, workspace, _) = CreateSession();
        session.Start(temp.Path, "TestApp", "Missing Control Flow");
        session.RegisterControl(ButtonControl("Training.Preview", "Preview", [1, 2, 3, 4]));

        session.Invoking(item => item.AddActivityEvent(
                Enum_WorkflowScreenshotActivityCategory.Interaction,
                "invoke",
                configure: activityEvent => activityEvent.ControlId = "c99"))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*c99*has not been published*");

        session.ActivityLog!.Events.Should().ContainSingle();
        session.SaveActivityLog();
        var activityText = File.ReadAllText(workspace.GetPaths(temp.Path, "Missing Control Flow").ActivityLogFilePath);
        activityText.Should().NotContain("\"controlId\"");
        activityText.Should().NotContain("c99");
    }

    [Fact]
    public void SaveActivityLog_ShouldWriteControlsBeforeActivity_AndNotWriteActivityWhenControlsFail()
    {
        using var temp = new TempDirectory();
        var (session, workspace, _) = CreateSession();
        session.Start(temp.Path, "TestApp", "Ordered Writes Flow");
        var paths = workspace.GetPaths(temp.Path, "Ordered Writes Flow");
        File.Delete(paths.ControlsFilePath);
        Directory.CreateDirectory(paths.ControlsFilePath);
        var controlId = session.RegisterControl(ButtonControl("Training.Preview", "Preview", [10, 20, 30, 40]));
        controlId.Should().Be("c1");
        session.AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.Interaction,
            "invoke",
            configure: item => item.ControlId = "c1");

        session.SaveActivityLog();

        session.LastControlsError.Should().NotBeNullOrWhiteSpace();
        session.LastActivityError.Should().BeNull();
        File.ReadAllText(paths.ActivityLogFilePath).Should().NotContain("\"controlId\"");
        Directory.Delete(paths.ControlsFilePath);

        session.SaveActivityLog();

        session.LastControlsError.Should().BeNull();
        File.ReadAllText(paths.ActivityLogFilePath).Should().Contain("\"controlId\": \"c1\"");
        var controls = new Service_WorkflowScreenshotControlsStore().Load(paths.ControlsFilePath)!;
        controls.Controls.Should().ContainKey("c1");
        Directory.GetFiles(paths.WorkflowDirectory, "*.tmp").Should().BeEmpty();
    }

    [Fact]
    public void Start_ShouldSurfaceManifestAndActivityFailuresSeparately_AndRollBackManifest()
    {
        using var temp = new TempDirectory();
        var manifestFailingSession = new Service_WorkflowScreenshotSession(
            new Service_WorkflowScreenshotWorkspace(),
            new FailingManifestStore());
        var manifestFailure = manifestFailingSession.Start(temp.Path, "TestApp", "Manifest Failure Flow");

        manifestFailure.Success.Should().BeFalse();
        manifestFailure.Error.Should().StartWith("Could not write the workflow manifest:");
        manifestFailingSession.IsActive.Should().BeFalse();

        var (session, workspace, _) = CreateSession();
        session.WriteFaultInjector = (path, _) =>
        {
            if (path.EndsWith(".activity.json", StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("Simulated timeline failure.");
            }
        };
        var activityFailure = session.Start(temp.Path, "TestApp", "Activity Failure Flow");

        activityFailure.Success.Should().BeFalse();
        activityFailure.Error.Should().StartWith("Could not write the workflow activity log:");
        activityFailure.Error.Should().Contain("Simulated timeline failure");
        session.IsActive.Should().BeFalse();
        var paths = workspace.GetPaths(temp.Path, "Activity Failure Flow");
        File.Exists(paths.ManifestFilePath).Should().BeFalse();
        File.Exists(paths.ActivityLogFilePath).Should().BeFalse();
        File.Exists(paths.ControlsFilePath).Should().BeFalse();
    }

    [Fact]
    public void SaveActivityLog_ShouldSurfaceActivityFailureSeparately_WhenActivityPathIsBlocked()
    {
        using var temp = new TempDirectory();
        var (session, workspace, _) = CreateSession();
        session.Start(temp.Path, "TestApp", "Blocked Activity Flow");
        var paths = workspace.GetPaths(temp.Path, "Blocked Activity Flow");
        File.Delete(paths.ActivityLogFilePath);
        Directory.CreateDirectory(paths.ActivityLogFilePath);
        session.AddActivityEvent(Enum_WorkflowScreenshotActivityCategory.App, "log");

        session.SaveActivityLog();

        session.LastActivityError.Should().NotBeNullOrWhiteSpace();
        session.LastControlsError.Should().BeNull();
        Directory.Delete(paths.ActivityLogFilePath);
        session.SaveActivityLog();
        session.LastActivityError.Should().BeNull();
        File.Exists(paths.ActivityLogFilePath).Should().BeTrue();
    }

    [Fact]
    public void LateCallbacks_ShouldBeIgnoredAfterStop_WithoutResurrectingSession()
    {
        using var temp = new TempDirectory();
        var (session, workspace, _) = CreateSession();
        session.Start(temp.Path, "TestApp", "Late Callback Flow");
        var paths = workspace.GetPaths(temp.Path, "Late Callback Flow");
        session.Stop();
        var finalText = File.ReadAllText(paths.ActivityLogFilePath);

        session.AddActivityEvent(Enum_WorkflowScreenshotActivityCategory.App, "lateCallback").Should().BeNull();
        session.RegisterControl(ButtonControl("Training.Late", "Late", [0, 0, 1, 1])).Should().BeNull();
        session.SaveActivityLog();
        session.Stop();

        File.ReadAllText(paths.ActivityLogFilePath).Should().Be(finalText);
        finalText.Should().Contain("sessionStopped");
        finalText.Should().NotContain("lateCallback");
    }

    [Fact]
    public void SimultaneousEventsAndStop_ShouldRemainSerializedWithTerminalEventLast()
    {
        using var temp = new TempDirectory();
        var (session, workspace, _) = CreateSession();
        session.Start(temp.Path, "TestApp", "Simultaneous Flow");
        var controlId = session.RegisterControl(ButtonControl("Training.Simultaneous", "Simultaneous", [1, 1, 2, 2]))!;
        var paths = workspace.GetPaths(temp.Path, "Simultaneous Flow");

        Parallel.For(0, 60, index =>
        {
            if (index == 30)
            {
                session.Stop();
                return;
            }

            try
            {
                session.AddActivityEvent(
                    Enum_WorkflowScreenshotActivityCategory.Interaction,
                    "invoke",
                    configure: item => item.ControlId = controlId);
                if (index % 10 == 0)
                {
                    session.SaveActivityLog();
                }
            }
            catch (InvalidOperationException)
            {
                // A control reference after Stop is rejected as a late callback.
            }
        });

        var activity = JsonSerializer.Deserialize<Model_WorkflowScreenshotActivityLog>(
            File.ReadAllText(paths.ActivityLogFilePath),
            WorkflowScreenshotJson.Options)!;
        activity.Events.Select(item => item.Sequence).Should().Equal(Enumerable.Range(1, activity.Events.Count).Select(value => (long)value));
        activity.Events[^1].Action.Should().Be("sessionStopped");
        activity.Events.Count(item => item.Action == "sessionStopped").Should().Be(1);
        activity.Events.Where(item => item.ControlId is not null).Should().NotBeEmpty();
        activity.Events.Where(item => item.ControlId is not null)
            .All(item => string.Equals(item.ControlId, controlId, StringComparison.Ordinal))
            .Should().BeTrue();
        var controls = new Service_WorkflowScreenshotControlsStore().Load(paths.ControlsFilePath)!;
        activity.Events.Where(item => item.ControlId is not null)
            .All(item => controls.Controls.ContainsKey(item.ControlId!))
            .Should().BeTrue();
        Directory.GetFiles(paths.WorkflowDirectory, "*.tmp").Should().BeEmpty();
    }

    [Fact]
    public void LegacyV1Activity_ShouldStillDeserialize_WithMissingControlsCompanion()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("Legacy.activity.json");
        File.WriteAllText(path, """
            {
              "schemaVersion": 1,
              "workflowName": "Legacy",
              "appName": "Synthetic Host",
              "startedAtUtc": "2026-12-29T12:00:00+00:00",
              "endedAtUtc": "2026-12-29T12:00:05+00:00",
              "completion": "Incomplete",
              "events": [
                {
                  "sequence": 1,
                  "timestampUtc": "2026-12-29T12:00:01+00:00",
                  "elapsedMs": 1000,
                  "category": "Mouse",
                  "action": "leftButtonDown",
                  "windowTitle": "Synthetic window",
                  "screenX": 10,
                  "screenY": 20,
                  "clientX": 3,
                  "clientY": 4,
                  "button": "left"
                }
              ]
            }
            """);

        var activity = JsonSerializer.Deserialize<Model_WorkflowScreenshotActivityLog>(
            File.ReadAllText(path),
            WorkflowScreenshotJson.Options)!;

        activity.SchemaVersion.Should().Be(Model_WorkflowScreenshotActivityLog.LegacySchemaVersion);
        activity.Events.Should().ContainSingle();
        activity.Events[0].Category.Should().Be(Enum_WorkflowScreenshotActivityCategory.Mouse);
        activity.Events[0].ScreenX.Should().Be(10);
        activity.Events[0].ControlId.Should().BeNull();
        activity.Events[0].Redacted.Should().BeNull();
        new Service_WorkflowScreenshotControlsStore().Load(temp.Combine("Legacy.controls.json")).Should().BeNull();
    }

    [Fact]
    public void Sanitizer_ShouldRedactSecretsTruncateAndDropUnsafePropertyValues()
    {
        Helper_WorkflowScreenshotEventSanitizer.SanitizeSeverity("INFO").Should().Be("INFO");
        Helper_WorkflowScreenshotEventSanitizer.SanitizeSeverity("bad severity!").Should().Be("Information");
        Helper_WorkflowScreenshotEventSanitizer.SanitizeText("Saved\torder   A-12\r\n")
            .Should().Be("Saved order A-12");
        Helper_WorkflowScreenshotEventSanitizer.SanitizeText("login password=hunter2 token: abc123")
            .Should().Be("login password=[redacted] token: [redacted]");
        var longText = new string('x', 400);
        Helper_WorkflowScreenshotEventSanitizer.SanitizeText(longText)!.Length
            .Should().Be(Helper_WorkflowScreenshotEventSanitizer.DefaultMessageLength);

        Helper_WorkflowScreenshotEventSanitizer.SanitizePropertyKey("bad key!").Should().BeNull();
        Helper_WorkflowScreenshotEventSanitizer.SanitizePropertyValue("password", "hunter2").Should().Be("[redacted]");
        Helper_WorkflowScreenshotEventSanitizer.SanitizePropertyValue("token", 12).Should().Be("[redacted]");
        Helper_WorkflowScreenshotEventSanitizer.SanitizePropertyValue("stepNumber", 3).Should().Be(3);
        Helper_WorkflowScreenshotEventSanitizer.SanitizePropertyValue("note", "safe\nvalue").Should().Be("safe value");
        Helper_WorkflowScreenshotEventSanitizer.SanitizePropertyValue("payload", new[] { 1, 2, 3 }).Should().Be("[redacted]");
    }

    private sealed class FailingManifestStore : IService_WorkflowScreenshotManifestStore
    {
        public void Save(string filePath, Model_WorkflowScreenshotManifest manifest) =>
            throw new IOException("Simulated manifest failure.");
    }
}
