using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Owns one screenshot capture session: folder creation, numbered PNG files, and the manifest.
/// </summary>
public sealed class Service_WorkflowScreenshotSession
{
    private readonly Service_WorkflowScreenshotWorkspace _workspace;
    private readonly IService_WorkflowScreenshotManifestStore _manifestStore;
    private readonly TimeProvider _timeProvider;
    private int _stepPadding = Model_WorkflowScreenshotSettings.DefaultStepNumberPadding;

    public Service_WorkflowScreenshotSession(
        Service_WorkflowScreenshotWorkspace workspace,
        IService_WorkflowScreenshotManifestStore manifestStore,
        TimeProvider? timeProvider = null)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _manifestStore = manifestStore ?? throw new ArgumentNullException(nameof(manifestStore));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Model_WorkflowScreenshotManifest? Manifest { get; private set; }

    public Model_WorkflowScreenshotWorkflowPaths? Paths { get; private set; }

    public bool IsActive => Manifest is not null && Paths is not null;

    public string? WorkflowName => Manifest?.WorkflowName;

    public int StepCount => Manifest?.Steps.Count ?? 0;

    public Model_WorkflowScreenshotSessionStartResult Start(
        string repoRoot,
        string appName,
        string? requestedWorkflowName,
        string? outputFolderRelativePath = null,
        int stepNumberPadding = Model_WorkflowScreenshotSettings.DefaultStepNumberPadding,
        bool startOver = false)
    {
        if (IsActive)
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(
                "A workflow screenshot session is already running. Stop it before starting another.");
        }

        if (string.IsNullOrWhiteSpace(repoRoot) || !Directory.Exists(repoRoot))
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(
                "The repository root could not be found. Set it in Workflow Screenshots settings.");
        }

        if (!Helper_WorkflowScreenshotName.TryNormalize(requestedWorkflowName, out var workflowName, out var nameError))
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(nameError);
        }

        var paths = _workspace.GetPaths(repoRoot, workflowName, outputFolderRelativePath);
        if (Directory.Exists(paths.WorkflowDirectory))
        {
            if (!startOver)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    $"A workflow named \"{workflowName}\" already exists. Choose a different name or use Start Over.");
            }

            try
            {
                _workspace.DeleteWorkflow(repoRoot, workflowName, outputFolderRelativePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    $"Could not delete the existing workflow folder: {ex.Message}");
            }
        }

        try
        {
            Directory.CreateDirectory(paths.RawDirectory);
            Directory.CreateDirectory(paths.AnnotatedDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(
                $"Could not create the workflow folders: {ex.Message}");
        }

        _stepPadding = Math.Clamp(stepNumberPadding, 1, 6);
        Paths = paths;
        Manifest = new Model_WorkflowScreenshotManifest
        {
            WorkflowName = workflowName,
            AppName = appName ?? string.Empty,
            StartedAtUtc = _timeProvider.GetUtcNow(),
            RepoRoot = paths.RepoRoot,
            OutputFolderRelativePath = Service_WorkflowScreenshotWorkspace.NormalizeRelativeOutputPath(outputFolderRelativePath),
        };

        try
        {
            SaveManifest();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Manifest = null;
            Paths = null;
            return Model_WorkflowScreenshotSessionStartResult.Failed(
                $"Could not write the workflow manifest: {ex.Message}");
        }

        return Model_WorkflowScreenshotSessionStartResult.Succeeded(paths, workflowName);
    }

    public Model_WorkflowScreenshotCaptureResult? SaveCapture(
        byte[] pngBytes,
        Enum_WorkflowScreenshotCaptureTrigger trigger,
        string? stepName = null,
        string? windowTitle = null)
    {
        ArgumentNullException.ThrowIfNull(pngBytes);
        if (Manifest is null || Paths is null)
        {
            return null;
        }

        var stepNumber = Manifest.Steps.Count + 1;
        var fileName = Helper_WorkflowScreenshotName.GetStepFileName(
            Manifest.WorkflowName,
            stepNumber,
            _stepPadding);
        var filePath = Path.Combine(Paths.RawDirectory, fileName);
        WriteFileAtomically(filePath, pngBytes);

        var step = new Model_WorkflowScreenshotStep
        {
            StepNumber = stepNumber,
            FileName = fileName,
            CapturedAtUtc = _timeProvider.GetUtcNow(),
            Trigger = trigger,
            StepName = string.IsNullOrWhiteSpace(stepName) ? null : stepName.Trim(),
            WindowTitle = string.IsNullOrWhiteSpace(windowTitle) ? null : windowTitle.Trim(),
        };

        Manifest.Steps.Add(step);
        SaveManifest();
        return new Model_WorkflowScreenshotCaptureResult(step, filePath);
    }

    /// <summary>
    /// Records workflow completion independently from the session end timestamp.
    /// </summary>
    public void MarkWorkflowCompleted()
    {
        if (Manifest is null)
        {
            return;
        }

        Manifest.Completion = Enum_WorkflowScreenshotWorkflowCompletion.Completed;
        Manifest.WorkflowCompletedAtUtc = _timeProvider.GetUtcNow();
        SaveManifest();
    }

    public void MarkWorkflowIncomplete()
    {
        if (Manifest is null)
        {
            return;
        }

        Manifest.Completion = Enum_WorkflowScreenshotWorkflowCompletion.Incomplete;
        SaveManifest();
    }

    public void Stop()
    {
        if (Manifest is null)
        {
            return;
        }

        if (Manifest.Completion == Enum_WorkflowScreenshotWorkflowCompletion.InProgress)
        {
            Manifest.Completion = Enum_WorkflowScreenshotWorkflowCompletion.Incomplete;
        }

        Manifest.EndedAtUtc = _timeProvider.GetUtcNow();
        try
        {
            SaveManifest();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A failed final manifest write must not crash the host application.
        }

        Manifest = null;
        Paths = null;
    }

    private static void WriteFileAtomically(string filePath, byte[] bytes)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(tempPath, bytes);
            File.Move(tempPath, filePath, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Best-effort cleanup of a partially written temporary file.
            }
        }
    }

    private void SaveManifest()
    {
        if (Manifest is not null && Paths is not null)
        {
            _manifestStore.Save(Paths.ManifestFilePath, Manifest);
        }
    }
}
