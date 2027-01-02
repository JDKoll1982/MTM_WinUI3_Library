using System.Diagnostics;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Contracts;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit;

public sealed class Service_WorkflowScreenshots_OpenWorkflowFolderAsyncTests : IDisposable
{
    private const string OutputFolder = "captures";

    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "MTM_WinUI3_Library",
        "Workflow_Screenshots_WinUI_Tests",
        Guid.NewGuid().ToString("N"));

    public Service_WorkflowScreenshots_OpenWorkflowFolderAsyncTests()
    {
        Directory.CreateDirectory(_root);
    }

    [Fact]
    public async Task OpenWorkflowFolderAsync_ShouldOpenTheWorkflowFolderOnce_ForAnOwnedWorkflowFolder()
    {
        CreateSavedWorkflow("Print Single Rack Label");
        var opened = new List<string>();
        using var service = CreateService(opened.Add);

        var result = await service.OpenWorkflowFolderAsync("Print Single Rack Label");

        result.Success.Should().BeTrue(result.ErrorMessage);
        result.WorkflowName.Should().Be("Print Single Rack Label");
        var expected = new Service_WorkflowScreenshotWorkspace()
            .GetPaths(_root, "Print Single Rack Label", OutputFolder)
            .WorkflowDirectory;
        opened.Should().ContainSingle();
        opened[0].Should().Be(expected);
        Directory.Exists(opened[0]).Should().BeTrue();
    }

    [Fact]
    public async Task OpenWorkflowFolderAsync_ShouldReturnTheRefusal_WithoutOpeningAnything_ForARemovedFolder()
    {
        CreateSavedWorkflow("Removed Flow");
        var folder = new Service_WorkflowScreenshotWorkspace()
            .GetPaths(_root, "Removed Flow", OutputFolder)
            .WorkflowDirectory;
        Directory.Delete(folder, recursive: true);
        var opened = new List<string>();
        using var service = CreateService(opened.Add);

        var result = await service.OpenWorkflowFolderAsync("Removed Flow");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("UnownedTarget");
        opened.Should().BeEmpty();
    }

    [Fact]
    public async Task OpenWorkflowFolderAsync_ShouldReturnTheRefusal_WithoutOpeningAnything_ForALinkedFolder()
    {
        var outputRoot = Path.Combine(_root, OutputFolder);
        Directory.CreateDirectory(outputRoot);
        var external = Path.Combine(_root, "external-workflow");
        Directory.CreateDirectory(external);
        var linkPath = Path.Combine(outputRoot, "Linked Flow");
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{linkPath}\" \"{external}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        process.WaitForExit(10000).Should().BeTrue();
        if (process.ExitCode != 0)
        {
            // Creating junctions can be blocked in constrained environments.
            return;
        }

        try
        {
            var opened = new List<string>();
            using var service = CreateService(opened.Add);

            var result = await service.OpenWorkflowFolderAsync("Linked Flow");

            result.Success.Should().BeFalse();
            result.ErrorCode.Should().Be("UnownedTarget");
            result.ErrorMessage.Should().Contain("linked folders");
            opened.Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(linkPath, recursive: false);
        }
    }

    [Fact]
    public async Task OpenWorkflowFolderAsync_ShouldReturnTheRefusal_WithoutOpeningAnything_ForANameThatIsNotAWorkflow()
    {
        CreateSavedWorkflow("Print Single Rack Label");
        var opened = new List<string>();
        using var service = CreateService(opened.Add);

        var result = await service.OpenWorkflowFolderAsync("Missing Flow");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("UnownedTarget");
        opened.Should().BeEmpty();
    }

    [Fact]
    public async Task OpenWorkflowFolderAsync_ShouldReturnOperationFailed_WhenTheFolderOpenerThrows()
    {
        CreateSavedWorkflow("Print Single Rack Label");
        using var service = CreateService(_ => throw new InvalidOperationException("Synthetic Explorer failure."));

        var result = await service.OpenWorkflowFolderAsync("Print Single Rack Label");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("OperationFailed");
        result.ErrorMessage.Should().Be("Synthetic Explorer failure.");
    }

    [Fact]
    public void OpenManagementWindow_ShouldReturnNotAvailable_OnlyWhenNoWindowHostIsRegistered()
    {
        using var service = CreateService(_ => { });

        var result = service.OpenManagementWindow();

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("NotAvailable");
        result.ErrorMessage.Should().Be("Workflow management is not available yet.");
    }

    [Fact]
    public void OpenManagementWindow_ShouldReturnAnInjectedHostsOkResultUnchanged()
    {
        var host = new StubManagementWindowHost();
        using var service = CreateService(_ => { }, host);

        var result = service.OpenManagementWindow();

        result.Success.Should().BeTrue();
        result.Should().BeSameAs(host.Result);
        result.WorkflowName.Should().Be("Print Single Rack Label");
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

    private void CreateSavedWorkflow(string workflowName)
    {
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var session = new Service_WorkflowScreenshotSession(workspace, new Service_WorkflowScreenshotManifestStore());
        var started = session.Start(_root, "TestApp", workflowName, OutputFolder);
        started.Success.Should().BeTrue(started.Error);
        session.Stop();
    }

    private Service_WorkflowScreenshots CreateService(
        Action<string> openFolder,
        IService_WorkflowScreenshotManagementWindow? managementWindow = null)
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
            openFolder,
            managementWindow);
    }

    private sealed class StubManagementWindowHost : IService_WorkflowScreenshotManagementWindow
    {
        public Model_WorkflowScreenshotManagementResult Result { get; } =
            Model_WorkflowScreenshotManagementResult.Ok("Print Single Rack Label");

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


