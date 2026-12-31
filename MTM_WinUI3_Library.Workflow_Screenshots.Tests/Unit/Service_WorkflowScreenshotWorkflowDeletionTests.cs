using System.Security.Cryptography;
using System.Text.Json;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotWorkflowDeletionTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    private static string OutputRoot(string repoRoot) =>
        Path.Combine(repoRoot, "docs", "Tutorial Screenshots");

    private static Service_WorkflowScreenshotWorkflowCommands CreateCommands() =>
        new(new Service_WorkflowScreenshotWorkspace(), new Service_WorkflowScreenshotManifestStore());

    private static string CreateWorkflow(string repoRoot, string name, int steps = 1)
    {
        var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(repoRoot, name);
        Directory.CreateDirectory(Path.Combine(paths.WorkflowDirectory, "raw"));
        Directory.CreateDirectory(Path.Combine(paths.WorkflowDirectory, "annotated"));
        var manifest = new Model_WorkflowScreenshotManifest
        {
            SchemaVersion = 2,
            WorkflowName = name,
            AppName = "TestApp",
            StartedAtUtc = Started,
            RepoRoot = repoRoot,
            OutputFolderRelativePath = "docs/Tutorial Screenshots",
            ActivityFileName = $"{name}.activity.json",
            Steps = Enumerable.Range(1, steps).Select(index => new Model_WorkflowScreenshotStep
            {
                StepNumber = index,
                FileName = $"{name}-{index:000}.png",
                CapturedAtUtc = Started.AddSeconds(index),
                Trigger = Enum_WorkflowScreenshotCaptureTrigger.Manual,
                StepName = $"Step {index}",
            }).ToList(),
        };
        new Service_WorkflowScreenshotManifestStore().Save(paths.ManifestFilePath, manifest);
        for (var index = 1; index <= steps; index++)
        {
            File.WriteAllBytes(Path.Combine(paths.WorkflowDirectory, "raw", $"{name}-{index:000}.png"), [(byte)1, (byte)2, (byte)index]);
            File.WriteAllBytes(Path.Combine(paths.WorkflowDirectory, "annotated", $"{name}-{index:000}.png"), [(byte)3, (byte)4, (byte)index]);
        }

        return paths.WorkflowDirectory;
    }

    private static Model_WorkflowScreenshotDestructiveRequest ConfirmedRequest(
        string repoRoot,
        string name,
        string action = Model_WorkflowScreenshotDestructiveRequest.DeleteAction) =>
        new(
            action,
            name,
            new Service_WorkflowScreenshotWorkspace().GetPaths(repoRoot, name).WorkflowDirectory,
            Confirmed: true);

    private static Dictionary<string, string> HashInventory(string directory)
    {
        var inventory = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(directory, file).Replace('\\', '/');
            inventory[relative] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
        }

        return inventory;
    }

    private static string[] RootEntries(string repoRoot) =>
        Directory.GetFileSystemEntries(OutputRoot(repoRoot))
            .Select(entry => Path.GetFileName(entry)!)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

    [Fact]
    public async Task Delete_ShouldRefuseMissingAndUnconfirmedRequests_WithoutTouchingTheWorkflow()
    {
        using var temp = new TempDirectory();
        var directory = CreateWorkflow(temp.Path, "Guarded Flow");
        var before = HashInventory(directory);
        var commands = CreateCommands();
        var request = ConfirmedRequest(temp.Path, "Guarded Flow");

        var missing = await commands.DeleteAsync(temp.Path, null, "Guarded Flow", null, () => false);
        var unconfirmed = await commands.DeleteAsync(temp.Path, null, "Guarded Flow", request with { Confirmed = false }, () => false);

        missing.Success.Should().BeFalse();
        missing.ErrorCode.Should().Be("ConfirmationRequired");
        unconfirmed.Success.Should().BeFalse();
        unconfirmed.ErrorCode.Should().Be("ConfirmationRequired");
        HashInventory(directory).Should().Equal(before);
        RootEntries(temp.Path).Should().Equal("Guarded Flow");
    }

    [Fact]
    public async Task Delete_ShouldRefuseMismatchedNameFolderAndAction_AndReportVanishedTarget()
    {
        using var temp = new TempDirectory();
        var directory = CreateWorkflow(temp.Path, "Identity Flow");
        var before = HashInventory(directory);
        var commands = CreateCommands();
        var request = ConfirmedRequest(temp.Path, "Identity Flow");

        var wrongName = await commands.DeleteAsync(
            temp.Path, null, "Identity Flow", request with { WorkflowName = "Another Flow" }, () => false);
        var wrongPath = await commands.DeleteAsync(
            temp.Path, null, "Identity Flow", request with { ExpectedFolderPath = Path.Combine(temp.Path, "elsewhere", "Identity Flow") }, () => false);
        var wrongAction = await commands.DeleteAsync(
            temp.Path, null, "Identity Flow",
            ConfirmedRequest(temp.Path, "Identity Flow", Model_WorkflowScreenshotDestructiveRequest.StartOverAction),
            () => false);

        wrongName.ErrorCode.Should().Be("ConfirmationMismatch");
        wrongPath.ErrorCode.Should().Be("ConfirmationMismatch");
        wrongAction.ErrorCode.Should().Be("ConfirmationMismatch");
        HashInventory(directory).Should().Equal(before);
        RootEntries(temp.Path).Should().Equal("Identity Flow");

        CreateWorkflow(temp.Path, "Vanished Flow");
        var vanishedRequest = ConfirmedRequest(temp.Path, "Vanished Flow");
        Directory.Delete(Path.Combine(OutputRoot(temp.Path), "Vanished Flow"), recursive: true);
        var vanished = await commands.DeleteAsync(temp.Path, null, "Vanished Flow", vanishedRequest, () => false);

        vanished.Success.Should().BeFalse();
        vanished.ErrorCode.Should().Be("TargetMissing");
        RootEntries(temp.Path).Should().Equal("Identity Flow");
    }

    [Fact]
    public async Task Delete_ShouldRefuseActiveSession_EvenWhenTheWindowReportsIdle_AndAfterTheLock()
    {
        using var temp = new TempDirectory();
        var directory = CreateWorkflow(temp.Path, "Busy Flow");
        var before = HashInventory(directory);
        var commands = CreateCommands();
        var request = ConfirmedRequest(temp.Path, "Busy Flow");

        var refused = await commands.DeleteAsync(temp.Path, null, "Busy Flow", request, () => true);
        var calls = 0;
        var becameActive = await commands.DeleteAsync(temp.Path, null, "Busy Flow", request, () => calls++ > 0);

        refused.ErrorCode.Should().Be("SessionActive");
        becameActive.ErrorCode.Should().Be("SessionActive");
        File.Exists(Path.Combine(OutputRoot(temp.Path), ".mtm-delete.journal.json")).Should().BeFalse();
        Directory.Exists(Path.Combine(OutputRoot(temp.Path), ".mtm-staging")).Should().BeFalse();
        HashInventory(directory).Should().Equal(before);
    }

    [Fact]
    public async Task Delete_ShouldChangeOnlyTheNamedWorkflow_WhenConfirmedWithTheExactIdentity()
    {
        using var temp = new TempDirectory();
        var sibling = CreateWorkflow(temp.Path, "Receiving - Take 2", steps: 2);
        var target = CreateWorkflow(temp.Path, "Receiving", steps: 2);
        var unowned = Path.Combine(OutputRoot(temp.Path), "Unowned Notes");
        Directory.CreateDirectory(unowned);
        File.WriteAllText(Path.Combine(unowned, "notes.txt"), "keep me");
        var siblingBefore = HashInventory(sibling);
        var unownedBefore = HashInventory(unowned);

        var result = await CreateCommands().DeleteAsync(
            temp.Path,
            null,
            "Receiving",
            ConfirmedRequest(temp.Path, "Receiving"),
            () => false);

        result.Success.Should().BeTrue();
        result.WorkflowName.Should().Be("Receiving");
        Directory.Exists(target).Should().BeFalse();
        HashInventory(sibling).Should().Equal(siblingBefore);
        HashInventory(unowned).Should().Equal(unownedBefore);
        RootEntries(temp.Path).Should().Equal("Receiving - Take 2", "Unowned Notes");
    }

    [Fact]
    public void Stage_ShouldMoveTheOwnedFolderToPrivateHolding_AndCommitShouldRetireItOnlyAfterTheReplacementExists()
    {
        using var temp = new TempDirectory();
        var directory = CreateWorkflow(temp.Path, "Staged Flow", steps: 2);
        var before = HashInventory(directory);
        var root = OutputRoot(temp.Path);
        var deletion = new Service_WorkflowScreenshotWorkflowDeletion();
        var request = ConfirmedRequest(temp.Path, "Staged Flow", Model_WorkflowScreenshotDestructiveRequest.StartOverAction);

        var staged = deletion.Stage(
            root,
            Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
            "Staged Flow",
            request);

        staged.Success.Should().BeTrue();
        var stage = staged.Stage!;
        stage.HoldingPath.Should().Be(Path.Combine(root, ".mtm-staging", stage.OperationId));
        Directory.Exists(directory).Should().BeFalse("the visible folder is moved, never deleted in place");
        Directory.Exists(stage.HoldingPath).Should().BeTrue();
        HashInventory(stage.HoldingPath).Should().Equal(before, "the previous take is moved byte for byte");
        var journalPath = Path.Combine(root, ".mtm-delete.journal.json");
        File.Exists(journalPath).Should().BeTrue();
        var journal = JsonSerializer.Deserialize<Model_WorkflowScreenshotDeletionJournal>(
            File.ReadAllText(journalPath),
            WorkflowScreenshotJson.Options)!;
        journal.SchemaVersion.Should().Be(1);
        journal.OperationId.Should().Be(stage.OperationId);
        journal.Action.Should().Be("StartOver");
        journal.WorkflowName.Should().Be("Staged Flow");
        journal.OriginalFolderPath.Should().Be(directory);
        journal.HoldingPath.Should().Be(stage.HoldingPath);
        journal.Phase.Should().Be("Held");
        journal.ReplacementPrepared.Should().BeFalse();

        var withoutReplacement = deletion.CommitReplacement(stage);
        withoutReplacement.Success.Should().BeFalse("the held copy is never retired before a replacement exists");
        Directory.Exists(stage.HoldingPath).Should().BeTrue();

        CreateWorkflow(temp.Path, "Staged Flow");
        var committed = deletion.CommitReplacement(stage);

        committed.Success.Should().BeTrue();
        committed.CleanupNotice.Should().BeEmpty();
        Directory.Exists(stage.HoldingPath).Should().BeFalse();
        Directory.Exists(Path.Combine(root, ".mtm-staging")).Should().BeFalse();
        File.Exists(journalPath).Should().BeFalse();
        File.Exists(Path.Combine(directory, "Staged Flow.json")).Should().BeTrue();
    }

    [Fact]
    public void Stage_ShouldKeepTheJournalAndReportRecoveryRequired_WhenTheStagedFolderCannotBePutBack()
    {
        using var temp = new TempDirectory();
        var directory = CreateWorkflow(temp.Path, "Stranded Flow", steps: 2);
        var root = OutputRoot(temp.Path);
        var before = HashInventory(directory);
        var deletion = new Service_WorkflowScreenshotWorkflowDeletion();
        var request = ConfirmedRequest(temp.Path, "Stranded Flow", Model_WorkflowScreenshotDestructiveRequest.StartOverAction);
        deletion.BoundaryHook = name =>
        {
            if (name == "after-stage")
            {
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory, "blocker.txt"), "blocks the move back");
                throw new IOException("Injected failure after the stage move.");
            }
        };

        var staged = deletion.Stage(root, Model_WorkflowScreenshotDestructiveRequest.StartOverAction, "Stranded Flow", request);

        staged.Success.Should().BeFalse();
        staged.ErrorCode.Should().Be("DeleteRecoveryRequired");
        staged.LeftoverPath.Should().StartWith(Path.Combine(root, ".mtm-staging"));
        Directory.Exists(staged.LeftoverPath).Should().BeTrue();
        HashInventory(staged.LeftoverPath).Should().Equal(before, "the held copy is intact");
        File.Exists(Path.Combine(root, ".mtm-delete.journal.json")).Should().BeTrue("the journal is kept for recovery");

        deletion.BoundaryHook = null;
        var recovered = deletion.Recover(root);

        recovered.Success.Should().BeTrue();
        HashInventory(directory).Should().Equal(before, "recovery drops the blocker and restores the previous take");
        Directory.EnumerateFileSystemEntries(root).Select(Path.GetFileName).Should().Equal("Stranded Flow");
    }

    [Fact]
    public async Task Delete_ShouldRunThroughTheStagedPrimitive_BeforeRemovingTheHeldCopy()
    {
        using var temp = new TempDirectory();
        var directory = CreateWorkflow(temp.Path, "Staged Delete", steps: 2);
        var originalBytes = File.ReadAllBytes(Path.Combine(directory, "raw", "Staged Delete-001.png"));
        var root = OutputRoot(temp.Path);
        var commands = CreateCommands();
        var observations = new List<string>();
        byte[]? heldBytes = null;
        commands.DeletionBoundaryHook = name =>
        {
            observations.Add(name);
            if (name == "before-remove-held")
            {
                Directory.Exists(directory).Should().BeFalse("the visible folder is never deleted in place");
                var journal = JsonSerializer.Deserialize<Model_WorkflowScreenshotDeletionJournal>(
                    File.ReadAllText(Path.Combine(root, ".mtm-delete.journal.json")),
                    WorkflowScreenshotJson.Options)!;
                journal.Action.Should().Be("Delete");
                journal.Phase.Should().Be("Held");
                heldBytes = File.ReadAllBytes(Path.Combine(journal.HoldingPath, "raw", "Staged Delete-001.png"));
            }
        };

        var result = await commands.DeleteAsync(
            temp.Path, null, "Staged Delete", ConfirmedRequest(temp.Path, "Staged Delete"), () => false);

        result.Success.Should().BeTrue();
        observations.Should().ContainInOrder("after-stage", "before-remove-held", "after-cleanup");
        heldBytes.Should().Equal(originalBytes, "the previous take is moved and never rewritten");
        Directory.Exists(directory).Should().BeFalse();
        RootEntries(temp.Path).Should().BeEmpty();
    }

    [Fact]
    public async Task Delete_ShouldRemoveTheWorkflowFromTheOutputRootAndList_AndLeaveNoHeldCopy()
    {
        using var temp = new TempDirectory();
        var directory = CreateWorkflow(temp.Path, "Listed Flow", steps: 2);
        var root = OutputRoot(temp.Path);
        var commands = CreateCommands();
        commands.List(temp.Path).Workflows.Select(item => item.Name).Should().Equal("Listed Flow");

        var result = await commands.DeleteAsync(
            temp.Path, null, "Listed Flow", ConfirmedRequest(temp.Path, "Listed Flow"), () => false);

        result.Success.Should().BeTrue();
        Directory.Exists(directory).Should().BeFalse();
        commands.List(temp.Path).Workflows.Should().BeEmpty();
        Directory.EnumerateFileSystemEntries(root).Should().BeEmpty("no held copy, staging folder or journal remains");
    }

    [Fact]
    public async Task Delete_ShouldLeaveSimilarSiblingUnownedFolderAndRootFilesByteIdentical()
    {
        using var temp = new TempDirectory();
        var root = OutputRoot(temp.Path);
        var sibling = CreateWorkflow(temp.Path, "Receiving - Take 2", steps: 2);
        var unowned = Path.Combine(root, "Unowned Notes");
        Directory.CreateDirectory(unowned);
        File.WriteAllText(Path.Combine(unowned, "notes.txt"), "keep me");
        var rootFile = Path.Combine(root, "readme.txt");
        File.WriteAllText(rootFile, "root file stays");
        var target = CreateWorkflow(temp.Path, "Receiving", steps: 2);
        var siblingBefore = HashInventory(sibling);
        var unownedBefore = HashInventory(unowned);
        var rootFileHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(rootFile)));

        var result = await CreateCommands().DeleteAsync(
            temp.Path, null, "Receiving", ConfirmedRequest(temp.Path, "Receiving"), () => false);

        result.Success.Should().BeTrue();
        Directory.Exists(target).Should().BeFalse();
        HashInventory(sibling).Should().Equal(siblingBefore);
        HashInventory(unowned).Should().Equal(unownedBefore);
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(rootFile))).Should().Be(rootFileHash);
        RootEntries(temp.Path).Should().Equal("Receiving - Take 2", "Unowned Notes", "readme.txt");
    }

    [Fact]
    public async Task Delete_ShouldRefuseUnownedLinkedNestedEscapingAndBusyTargets_WithoutMovingAnything()
    {
        using var temp = new TempDirectory();
        var root = OutputRoot(temp.Path);
        Directory.CreateDirectory(root);
        var unowned = Path.Combine(root, "Plain Folder");
        Directory.CreateDirectory(unowned);
        File.WriteAllText(Path.Combine(unowned, "keep.txt"), "untouched");
        var owned = CreateWorkflow(temp.Path, "Linked Flow");
        var nested = Path.Combine(root, "Group", "Nested Flow");
        Directory.CreateDirectory(nested);
        File.WriteAllText(Path.Combine(nested, "keep.txt"), "nested");
        var deletion = new Service_WorkflowScreenshotWorkflowDeletion();

        var unownedResult = deletion.Delete(
            root,
            "Plain Folder",
            new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.DeleteAction,
                "Plain Folder",
                unowned,
                Confirmed: true));
        var nestedResult = await CreateCommands().DeleteAsync(
            temp.Path,
            null,
            "Nested Flow",
            new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.DeleteAction,
                "Nested Flow",
                nested,
                Confirmed: true),
            () => false);
        var escapingResult = await CreateCommands().DeleteAsync(
            temp.Path,
            null,
            "Linked Flow",
            new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.DeleteAction,
                "Linked Flow",
                Path.Combine(temp.Path, "outside"),
                Confirmed: true),
            () => false);

        unownedResult.ErrorCode.Should().Be("UnownedTarget");
        nestedResult.ErrorCode.Should().Be("ConfirmationMismatch");
        escapingResult.ErrorCode.Should().Be("ConfirmationMismatch");
        File.Exists(Path.Combine(unowned, "keep.txt")).Should().BeTrue();
        File.Exists(Path.Combine(nested, "keep.txt")).Should().BeTrue();
        Directory.Exists(owned).Should().BeTrue();
        File.Exists(Path.Combine(owned, "Linked Flow.json")).Should().BeTrue();

        var external = Path.Combine(temp.Path, "outside");
        Directory.CreateDirectory(external);
        File.WriteAllText(Path.Combine(external, "outside.txt"), "outside");
        var linkPath = Path.Combine(owned, "linked");
        var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            "cmd.exe",
            $"/c mklink /J \"{linkPath}\" \"{external}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        process.WaitForExit(10000).Should().BeTrue();
        if (process.ExitCode == 0)
        {
            try
            {
                var linkedResult = deletion.Delete(
                    root,
                    "Linked Flow",
                    ConfirmedRequest(temp.Path, "Linked Flow"));
                linkedResult.ErrorCode.Should().Be("UnownedTarget");
                Directory.Exists(owned).Should().BeTrue();
                File.Exists(Path.Combine(owned, "Linked Flow.json")).Should().BeTrue();
                File.Exists(Path.Combine(external, "outside.txt")).Should().BeTrue();
            }
            finally
            {
                if (Directory.Exists(linkPath))
                {
                    Directory.Delete(linkPath, recursive: false);
                }
            }
        }

        var lockFilePath = Service_WorkflowScreenshotOutputLock.GetLockFilePath(temp.Path, null);
        Directory.CreateDirectory(Path.GetDirectoryName(lockFilePath)!);
        var before = HashInventory(owned);
        using (new FileStream(lockFilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var busy = await CreateCommands().DeleteAsync(
                temp.Path, null, "Linked Flow", ConfirmedRequest(temp.Path, "Linked Flow"), () => false);

            busy.Success.Should().BeFalse();
            busy.ErrorCode.Should().Be("Busy");
        }

        HashInventory(owned).Should().Equal(before);
        File.Exists(Path.Combine(root, ".mtm-delete.journal.json")).Should().BeFalse();
        Directory.Exists(Path.Combine(root, ".mtm-staging")).Should().BeFalse();
    }

    [Fact]
    public async Task Delete_ShouldRestoreTheOriginalAndReportCleanupFailed_WhenTheHeldCopyCannotBeRemoved()
    {
        using var temp = new TempDirectory();
        var directory = CreateWorkflow(temp.Path, "Cleanup Flow", steps: 2);
        var root = OutputRoot(temp.Path);
        var before = HashInventory(directory);
        var commands = CreateCommands();
        commands.DeletionBoundaryHook = name =>
        {
            if (name == "before-remove-held")
            {
                throw new IOException("Injected removal failure.");
            }
        };

        var result = await commands.DeleteAsync(
            temp.Path, null, "Cleanup Flow", ConfirmedRequest(temp.Path, "Cleanup Flow"), () => false);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("CleanupFailed");
        result.CleanupNotice.Should().Contain("could not be removed");
        result.CleanupNotice.Should().Contain(directory);
        result.LeftoverPath.Should().BeEmpty("the restored workflow sits at its original folder, not in holding");
        HashInventory(directory).Should().Equal(before);
        Directory.EnumerateFileSystemEntries(root).Select(Path.GetFileName).Should().Equal("Cleanup Flow");

        commands.DeletionBoundaryHook = null;
        var retry = await commands.DeleteAsync(
            temp.Path, null, "Cleanup Flow", ConfirmedRequest(temp.Path, "Cleanup Flow"), () => false);

        retry.Success.Should().BeTrue("retrying after the cause clears succeeds");
        Directory.EnumerateFileSystemEntries(root).Should().BeEmpty();
    }

    [Fact]
    public async Task Delete_ShouldRestoreTheOriginalUnchanged_WhenAFileInTheHeldCopyCannotBeRemoved()
    {
        using var temp = new TempDirectory();
        var directory = CreateWorkflow(temp.Path, "Read Only Hold", steps: 2);
        var root = OutputRoot(temp.Path);
        var before = HashInventory(directory);
        var commands = CreateCommands();
        commands.DeletionBoundaryHook = name =>
        {
            if (name == "before-remove-held")
            {
                var journal = JsonSerializer.Deserialize<Model_WorkflowScreenshotDeletionJournal>(
                    File.ReadAllText(Path.Combine(root, ".mtm-delete.journal.json")),
                    WorkflowScreenshotJson.Options)!;
                File.SetAttributes(
                    Path.Combine(journal.HoldingPath, "raw", "Read Only Hold-001.png"),
                    FileAttributes.ReadOnly);
            }
        };

        var result = await commands.DeleteAsync(
            temp.Path, null, "Read Only Hold", ConfirmedRequest(temp.Path, "Read Only Hold"), () => false);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("CleanupFailed");
        result.CleanupNotice.Should().Contain("could not be removed");
        HashInventory(directory).Should().Equal(before, "the unremovable held copy is restored byte for byte");
        Directory.EnumerateFileSystemEntries(root).Select(Path.GetFileName).Should().Equal("Read Only Hold");
        File.Exists(Path.Combine(root, ".mtm-delete.journal.json")).Should().BeFalse();
        File.SetAttributes(Path.Combine(directory, "raw", "Read Only Hold-001.png"), FileAttributes.Normal);
    }

    [Fact]
    public async Task Delete_ShouldReportDeleteRecoveryRequired_WhenTheRestoreCannotFinish()
    {
        using var temp = new TempDirectory();
        var directory = CreateWorkflow(temp.Path, "Stuck Flow", steps: 2);
        var root = OutputRoot(temp.Path);
        var commands = CreateCommands();
        commands.DeletionBoundaryHook = name =>
        {
            if (name is "before-remove-held" or "before-move-back")
            {
                throw new IOException($"Injected failure at {name}.");
            }
        };

        var result = await commands.DeleteAsync(
            temp.Path, null, "Stuck Flow", ConfirmedRequest(temp.Path, "Stuck Flow"), () => false);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("DeleteRecoveryRequired");
        result.LeftoverPath.Should().StartWith(Path.Combine(root, ".mtm-staging"));
        Directory.Exists(result.LeftoverPath).Should().BeTrue();
        File.Exists(Path.Combine(root, ".mtm-delete.journal.json")).Should().BeTrue("the journal is kept for recovery");
        Directory.Exists(directory).Should().BeFalse();

        commands.DeletionBoundaryHook = null;
        var recovered = await commands.RecoverPendingDeleteAsync(temp.Path, null, () => false);

        recovered.Success.Should().BeTrue();
        File.Exists(Path.Combine(directory, "Stuck Flow.json")).Should().BeTrue();
        Directory.EnumerateFileSystemEntries(root).Select(Path.GetFileName).Should().Equal("Stuck Flow");
    }

    [Fact]
    public async Task Recovery_ShouldRestoreThePreviousTakeOrFinishRemoval_AfterAnInterruptionAtEveryBoundary()
    {
        foreach (var boundary in new[] { "after-journal", "before-stage", "after-stage", "after-held-journal" })
        {
            using var temp = new TempDirectory();
            var directory = CreateWorkflow(temp.Path, "Interrupt Flow", steps: 2);
            var root = OutputRoot(temp.Path);
            var before = HashInventory(directory);
            var commands = CreateCommands();
            commands.DeletionBoundaryHook = name =>
            {
                if (string.Equals(name, boundary, StringComparison.Ordinal))
                {
                    throw new WorkflowScreenshotDeletionInterruptedException(name);
                }
            };

            var interrupted = await commands.DeleteAsync(
                temp.Path, null, "Interrupt Flow", ConfirmedRequest(temp.Path, "Interrupt Flow"), () => false);

            interrupted.Success.Should().BeFalse($"interruption at {boundary} must not report success");
            commands.DeletionBoundaryHook = null;
            var recovered = await commands.RecoverPendingDeleteAsync(temp.Path, null, () => false);

            recovered.Success.Should().BeTrue($"recovery after {boundary} must succeed");
            HashInventory(directory).Should().Equal(before, $"recovery after {boundary} restores the previous take");
            Directory.EnumerateFileSystemEntries(root).Select(Path.GetFileName).Should().Equal("Interrupt Flow");
            var second = await commands.RecoverPendingDeleteAsync(temp.Path, null, () => false);
            second.Success.Should().BeTrue();
            Directory.EnumerateFileSystemEntries(root).Select(Path.GetFileName).Should().Equal("Interrupt Flow");
            HashInventory(directory).Should().Equal(before, $"a second recovery after {boundary} changes nothing");
        }

        foreach (var boundary in new[] { "before-delete-held", "after-remove-held" })
        {
            using var temp = new TempDirectory();
            var directory = CreateWorkflow(temp.Path, "Removed Flow", steps: 2);
            var root = OutputRoot(temp.Path);
            var commands = CreateCommands();
            commands.DeletionBoundaryHook = name =>
            {
                if (string.Equals(name, boundary, StringComparison.Ordinal))
                {
                    throw new WorkflowScreenshotDeletionInterruptedException(name);
                }
            };

            var interrupted = await commands.DeleteAsync(
                temp.Path, null, "Removed Flow", ConfirmedRequest(temp.Path, "Removed Flow"), () => false);

            interrupted.Success.Should().BeFalse();
            File.Exists(Path.Combine(root, ".mtm-delete.journal.json")).Should().BeTrue();
            Directory.Exists(directory).Should().BeFalse();

            commands.DeletionBoundaryHook = null;
            var recovered = await commands.RecoverPendingDeleteAsync(temp.Path, null, () => false);

            recovered.Success.Should().BeTrue($"recovery after {boundary} must succeed");
            Directory.EnumerateFileSystemEntries(root).Should().BeEmpty($"recovery after {boundary} finishes the removal and clears the journal");
        }
    }

    [Fact]
    public async Task Recovery_ShouldClearStaleJournals_AndKeepInvalidJournalsReported()
    {
        using (var temp = new TempDirectory())
        {
            var directory = CreateWorkflow(temp.Path, "Stale Flow", steps: 2);
            var root = OutputRoot(temp.Path);
            var before = HashInventory(directory);
            var journalPath = Path.Combine(root, ".mtm-delete.journal.json");
            var commands = CreateCommands();
            var operationId = Guid.NewGuid().ToString("N");
            File.WriteAllText(journalPath, JsonSerializer.Serialize(
                new Model_WorkflowScreenshotDeletionJournal
                {
                    OperationId = operationId,
                    Action = "Delete",
                    WorkflowName = "Stale Flow",
                    OriginalFolderPath = directory,
                    HoldingPath = Path.Combine(root, ".mtm-staging", operationId),
                    Phase = "Planned",
                },
                WorkflowScreenshotJson.Options));

            var cleared = await commands.RecoverPendingDeleteAsync(temp.Path, null, () => false);

            cleared.Success.Should().BeTrue();
            File.Exists(journalPath).Should().BeFalse("an already-settled journal is cleared");
            HashInventory(directory).Should().Equal(before, "the stale journal never touches the workflow");

            var invalidCases = new[]
            {
                JsonSerializer.Serialize(new Model_WorkflowScreenshotDeletionJournal
                {
                    SchemaVersion = 2,
                    OperationId = "abc",
                    Action = "Delete",
                    WorkflowName = "Stale Flow",
                    OriginalFolderPath = directory,
                    HoldingPath = Path.Combine(root, ".mtm-staging", "abc"),
                    Phase = "Held",
                }, WorkflowScreenshotJson.Options),
                JsonSerializer.Serialize(new Model_WorkflowScreenshotDeletionJournal
                {
                    OperationId = "abc",
                    Action = "Delete",
                    WorkflowName = "bad/name",
                    OriginalFolderPath = directory,
                    HoldingPath = Path.Combine(root, ".mtm-staging", "abc"),
                    Phase = "Held",
                }, WorkflowScreenshotJson.Options),
                JsonSerializer.Serialize(new Model_WorkflowScreenshotDeletionJournal
                {
                    OperationId = "abc",
                    Action = "Delete",
                    WorkflowName = "Stale Flow",
                    OriginalFolderPath = Path.Combine(temp.Path, "outside"),
                    HoldingPath = Path.Combine(root, ".mtm-staging", "abc"),
                    Phase = "Held",
                }, WorkflowScreenshotJson.Options),
                JsonSerializer.Serialize(new Model_WorkflowScreenshotDeletionJournal
                {
                    OperationId = "abc",
                    Action = "Delete",
                    WorkflowName = "Stale Flow",
                    OriginalFolderPath = directory,
                    HoldingPath = Path.Combine(temp.Path, "elsewhere", "abc"),
                    Phase = "Held",
                }, WorkflowScreenshotJson.Options),
            };
            foreach (var invalid in invalidCases)
            {
                File.WriteAllText(journalPath, invalid);
                var refused = await commands.RecoverPendingDeleteAsync(temp.Path, null, () => false);

                refused.Success.Should().BeFalse();
                refused.ErrorCode.Should().Be("DeleteRecoveryRequired");
                File.Exists(journalPath).Should().BeTrue("an invalid journal is kept for inspection");
                HashInventory(directory).Should().Equal(before);
                File.Delete(journalPath);
            }
        }
    }

    [Fact]
    public async Task List_ShouldRecoverBestEffort_AndNeverBlockOnAHeldLock()
    {
        using var temp = new TempDirectory();
        var directory = CreateWorkflow(temp.Path, "List Recovery", steps: 2);
        var root = OutputRoot(temp.Path);
        var journalPath = Path.Combine(root, ".mtm-delete.journal.json");
        var commands = CreateCommands();
        var holdingPath = Path.Combine(root, ".mtm-staging", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.GetDirectoryName(holdingPath)!);
        Directory.Move(directory, holdingPath);
        var before = HashInventory(holdingPath);
        File.WriteAllText(journalPath, JsonSerializer.Serialize(
            new Model_WorkflowScreenshotDeletionJournal
            {
                OperationId = Path.GetFileName(holdingPath),
                Action = "StartOver",
                WorkflowName = "List Recovery",
                OriginalFolderPath = directory,
                HoldingPath = holdingPath,
                Phase = "Held",
            },
            WorkflowScreenshotJson.Options));

        var listed = commands.List(temp.Path);

        listed.Workflows.Select(item => item.Name).Should().Equal("List Recovery");
        Directory.Exists(directory).Should().BeTrue("the list recovers the held take first");
        HashInventory(directory).Should().Equal(before);
        File.Exists(journalPath).Should().BeFalse();
        Directory.EnumerateFileSystemEntries(root).Select(Path.GetFileName).Should().Equal("List Recovery");

        Directory.CreateDirectory(Path.GetDirectoryName(holdingPath)!);
        Directory.Move(directory, holdingPath);
        File.WriteAllText(journalPath, JsonSerializer.Serialize(
            new Model_WorkflowScreenshotDeletionJournal
            {
                OperationId = Path.GetFileName(holdingPath),
                Action = "StartOver",
                WorkflowName = "List Recovery",
                OriginalFolderPath = directory,
                HoldingPath = holdingPath,
                Phase = "Held",
            },
            WorkflowScreenshotJson.Options));
        var lockFilePath = Service_WorkflowScreenshotOutputLock.GetLockFilePath(temp.Path, null);
        Directory.CreateDirectory(Path.GetDirectoryName(lockFilePath)!);
        using (new FileStream(lockFilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var locked = commands.List(temp.Path);

            locked.Workflows.Should().BeEmpty("the list never blocks on a held lock");
            File.Exists(journalPath).Should().BeTrue("recovery waits for the next unlocked action");
        }

        Directory.Move(holdingPath, directory);
        File.Delete(journalPath);
    }
}
