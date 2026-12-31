using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

namespace MTM_WinUI3_Library.Workflow_Screenshots.TestHost;

/// <summary>
/// Disposable, synthetic fixture for the capture lab. Every file the library writes is routed
/// under a unique per-launch temporary root and removed when the host closes.
/// </summary>
public sealed class TestHostFixture : IDisposable
{
    private readonly string _blockedRootPath;

    public TestHostFixture()
    {
        RootPath = Path.Combine(
            Path.GetTempPath(),
            "MTM_WinUI3_Library",
            "Workflow_Screenshots_TestHost",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(RootPath);
        _blockedRootPath = Path.Combine(RootPath, "blocked-root");
        Current = new Model_WorkflowScreenshotSettings
        {
            RepoRootOverride = RootPath,
            OutputFolderRelativePath = "captures",
        };
    }

    public string RootPath { get; }

    public string SettingsFilePath => Path.Combine(RootPath, "settings.json");

    public Model_WorkflowScreenshotSettings Current { get; }

    public bool SimulateWriteFailure { get; private set; }

    public void SetSimulatedWriteFailure(bool enabled)
    {
        SimulateWriteFailure = enabled;
        if (enabled)
        {
            // A file at the would-be repository root makes every write fail with an IOException.
            File.WriteAllText(_blockedRootPath, "synthetic write-failure switch");
        }
        else if (File.Exists(_blockedRootPath))
        {
            File.Delete(_blockedRootPath);
        }
    }

    public Model_WorkflowScreenshotSettings LoadSettings()
    {
        Current.RepoRootOverride = SimulateWriteFailure ? _blockedRootPath : RootPath;
        Current.OutputFolderRelativePath = "captures";
        Current.Normalize();
        return Current;
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(RootPath))
            {
                Directory.Delete(RootPath, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort cleanup of the private temporary test root.
        }
    }
}

public sealed class TestHostSettingsStore : IService_WorkflowScreenshotSettingsStore
{
    private readonly TestHostFixture _fixture;

    public TestHostSettingsStore(TestHostFixture fixture)
    {
        _fixture = fixture;
    }

    public string SettingsFilePath => _fixture.SettingsFilePath;

    public Model_WorkflowScreenshotSettings Load() => _fixture.LoadSettings();

    public void Save(Model_WorkflowScreenshotSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.RepoRootOverride = _fixture.RootPath;
        settings.OutputFolderRelativePath = "captures";
        settings.Normalize();
    }
}
