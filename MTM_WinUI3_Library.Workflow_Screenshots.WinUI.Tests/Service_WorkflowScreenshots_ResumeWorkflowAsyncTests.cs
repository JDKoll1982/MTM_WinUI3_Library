using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Contracts;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests;

public sealed class Service_WorkflowScreenshots_ResumeWorkflowAsyncTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "MTM_WinUI3_Library",
        "Workflow_Screenshots_WinUI_Tests",
        Guid.NewGuid().ToString("N"));

    public Service_WorkflowScreenshots_ResumeWorkflowAsyncTests()
    {
        Directory.CreateDirectory(_root);
    }

    [Fact]
    public async Task ResumeWorkflowAsync_ShouldResumeASavedScreenshotWorkflow_ThroughTheWinUiFacade()
    {
        CreateSavedWorkflow("Resume Flow", steps: 2);
        using var service = CreateService();

        var result = await service.ResumeWorkflowAsync("Resume Flow");

        result.Success.Should().BeTrue(result.ErrorMessage);
        result.WorkflowName.Should().Be("Resume Flow");
        service.IsCapturing.Should().BeTrue();
        service.ActiveWorkflowName.Should().Be("Resume Flow");
        service.ActiveStepCount.Should().Be(2);
        await service.StopSessionAsync();
    }

    [Fact]
    public async Task ResumeWorkflowAsync_ShouldReturnARefusal_WithoutStartingASession_ForAMissingWorkflow()
    {
        using var service = CreateService();

        var result = await service.ResumeWorkflowAsync("Missing Flow");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("UnownedTarget");
        service.IsCapturing.Should().BeFalse();
        service.ActiveWorkflowName.Should().BeNull();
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

    private void CreateSavedWorkflow(string workflowName, int steps)
    {
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var session = new Service_WorkflowScreenshotSession(
            workspace,
            new Service_WorkflowScreenshotManifestStore());
        var started = session.Start(_root, "TestApp", workflowName);
        started.Success.Should().BeTrue(started.Error);
        var png = CreatePng();
        for (var index = 0; index < steps; index++)
        {
            var captured = session.SaveCapture(
                png,
                Enum_WorkflowScreenshotCaptureTrigger.Manual,
                $"Step {index + 1}",
                "Test Window");
            captured.Should().NotBeNull();
            File.Exists(captured!.FilePath).Should().BeTrue();
        }

        session.Stop();
    }

    private Service_WorkflowScreenshots CreateService()
    {
        var settingsStore = new FixedSettingsStore(_root);
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var session = new Service_WorkflowScreenshotSession(
            workspace,
            new Service_WorkflowScreenshotManifestStore());
        return new Service_WorkflowScreenshots(
            settingsStore,
            workspace,
            session,
            new NullWindowCapture(),
            new Service_WorkflowScreenshotImageDiff(),
            new Service_WorkflowScreenshotWindowHooks(),
            new Service_WorkflowScreenshotUiObserver(),
            new Model_WorkflowScreenshotLibraryOptions { AppName = "TestApp" });
    }

    private static byte[] CreatePng()
    {
        using var bitmap = new SKBitmap(20, 10);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private sealed class FixedSettingsStore(string root) : IService_WorkflowScreenshotSettingsStore
    {
        public string SettingsFilePath { get; } = Path.Combine(root, "settings.json");

        public Model_WorkflowScreenshotSettings Load() =>
            new() { RepoRootOverride = root };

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
