using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Contracts;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit;

public sealed class Service_WorkflowScreenshots_OpenManagementWindowTests : IDisposable
{
    private const string OutputFolder = "captures";

    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "MTM_WinUI3_Library",
        "Workflow_Screenshots_WinUI_Tests",
        Guid.NewGuid().ToString("N"));

    public Service_WorkflowScreenshots_OpenManagementWindowTests()
    {
        Directory.CreateDirectory(_root);
    }

    [Fact]
    public void OpenManagementWindow_ShouldReturnTheHostResultUnchanged_AndCallOpenOrActivateExactlyOnce()
    {
        var host = new RecordingManagementWindowHost
        {
            Result = Model_WorkflowScreenshotManagementResult.Ok("Receive material"),
        };
        using var service = CreateService(host);

        var result = service.OpenManagementWindow();

        result.Should().BeSameAs(host.Result);
        result.Success.Should().BeTrue();
        host.Calls.Should().Be(1);
    }

    [Fact]
    public void OpenManagementWindow_ShouldReturnAHostRefusalUnchanged()
    {
        var host = new RecordingManagementWindowHost
        {
            Result = Model_WorkflowScreenshotManagementResult.Fail(
                "NotAvailable",
                "The management window could not be shown."),
        };
        using var service = CreateService(host);

        var result = service.OpenManagementWindow();

        result.Should().BeSameAs(host.Result);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("NotAvailable");
        result.ErrorMessage.Should().Be("The management window could not be shown.");
        host.Calls.Should().Be(1);
    }

    [Fact]
    public void OpenManagementWindow_ShouldReturnNotAvailable_WhenNoHostIsRegistered()
    {
        using var service = CreateService(null);

        var result = service.OpenManagementWindow();

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("NotAvailable");
        result.ErrorMessage.Should().Be("Workflow management is not available yet.");
    }

    [Fact]
    public void OpenManagementWindow_Repeated_ShouldReuseTheSameSingleHost()
    {
        var host = new RecordingManagementWindowHost();
        using var service = CreateService(host);

        var first = service.OpenManagementWindow();
        var second = service.OpenManagementWindow();

        first.Should().BeSameAs(host.Result);
        second.Should().BeSameAs(host.Result);
        host.Calls.Should().Be(2);
    }

    [Fact]
    public async Task OpenManagementWindow_ShouldBeReachedOnceFromTheSharedManagementCommands()
    {
        var host = new RecordingManagementWindowHost
        {
            Result = Model_WorkflowScreenshotManagementResult.Ok("Receive material"),
        };
        using var service = CreateService(host);
        var commands = new Service_WorkflowScreenshotManagementCommands(service);

        var result = await commands.ManageWorkflowsAsync();

        result.Success.Should().BeTrue();
        host.Calls.Should().Be(1);
    }

    [Fact]
    public void ManagementWindowHost_ShouldReturnNotAvailable_WhenTheWindowFactoryThrows()
    {
        var host = new Service_WorkflowScreenshotManagementWindow(
            () => throw new InvalidOperationException("Synthetic window failure."));

        var result = host.OpenOrActivate();

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("NotAvailable");
        result.ErrorMessage.Should().Contain("could not be shown");
        result.ErrorMessage.Should().Contain("Synthetic window failure.");
    }

    [Fact]
    public void HostDispatcherRule_ShouldEnqueueOnce_OnlyWhenAHostIsAttachedAndTheCallerIsOffItsThread()
    {
        var enqueued = new List<Action>();
        var called = 0;

        var marshalled = Service_WorkflowScreenshots.TryEnqueueThroughHostDispatcher(
            hostAttached: true,
            hostHasThreadAccess: false,
            enqueueToHost: enqueued.Add,
            callback: () => called++);

        marshalled.Should().BeTrue();
        enqueued.Should().ContainSingle();
        called.Should().Be(0);

        enqueued[0]();

        called.Should().Be(1);
    }

    [Fact]
    public void HostDispatcherRule_ShouldCallDirectly_OnTheHostThreadOrWhenNoHostIsAttached()
    {
        var enqueued = 0;

        var onHostThread = Service_WorkflowScreenshots.TryEnqueueThroughHostDispatcher(
            hostAttached: true,
            hostHasThreadAccess: true,
            enqueueToHost: _ => enqueued++,
            callback: () => { });
        var noHost = Service_WorkflowScreenshots.TryEnqueueThroughHostDispatcher(
            hostAttached: false,
            hostHasThreadAccess: false,
            enqueueToHost: _ => enqueued++,
            callback: () => { });

        onHostThread.Should().BeFalse();
        noHost.Should().BeFalse();
        enqueued.Should().Be(0);
    }

    [Fact]
    public void OpenManagementWindow_ShouldCallTheHostDirectly_WhenNoHostWindowIsAttached()
    {
        var host = new RecordingManagementWindowHost();
        using var service = CreateService(host);

        var result = service.OpenManagementWindow();

        result.Should().BeSameAs(host.Result);
        host.Calls.Should().Be(1);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort cleanup of the private temporary test root.
        }
    }

    private Service_WorkflowScreenshots CreateService(IService_WorkflowScreenshotManagementWindow? managementWindow)
    {
        var settingsStore = new FixedSettingsStore(_root);
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var session = new Service_WorkflowScreenshotSession(workspace, new Service_WorkflowScreenshotManifestStore());
        return new Service_WorkflowScreenshots(
            settingsStore,
            workspace,
            session,
            new NullWindowCapture(),
            new Service_WorkflowScreenshotImageDiff(),
            new Service_WorkflowScreenshotWindowHooks(),
            new Service_WorkflowScreenshotUiObserver(),
            new Model_WorkflowScreenshotLibraryOptions { AppName = "TestApp" },
            openFolder: _ => { },
            managementWindow);
    }

    private sealed class RecordingManagementWindowHost : IService_WorkflowScreenshotManagementWindow
    {
        public Model_WorkflowScreenshotManagementResult Result { get; set; } =
            Model_WorkflowScreenshotManagementResult.Ok();

        public int Calls { get; private set; }

        public Model_WorkflowScreenshotManagementResult OpenOrActivate()
        {
            Calls++;
            return Result;
        }
    }

    private sealed class FixedSettingsStore(string root) : IService_WorkflowScreenshotSettingsStore
    {
        public string SettingsFilePath { get; } = Path.Combine(root, "settings.json");

        public Model_WorkflowScreenshotSettings Load() =>
            new()
            {
                RepoRootOverride = root,
                OutputFolderRelativePath = OutputFolder,
            };

        public void Save(Model_WorkflowScreenshotSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
        }
    }

    private sealed class NullWindowCapture : ICapture_WorkflowScreenshotWindow
    {
        public Task<byte[]> CapturePngAsync(IntPtr windowHandle, CancellationToken cancellationToken = default) =>
            Task.FromResult(Array.Empty<byte>());

        public string? GetWindowTitle(IntPtr windowHandle) => null;

        public bool IsWindowCapturable(IntPtr windowHandle) => false;
    }
}
