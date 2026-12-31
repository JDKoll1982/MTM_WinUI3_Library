using System.Diagnostics;
using System.Text;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using Xunit;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Tests;

public sealed class MapStoreConcurrencyTests
{
    private const string HoldLockScript = """
        param([string]$LockPath, [string]$ReadyPath, [string]$ReleasePath)
        $handle = [System.IO.File]::Open($LockPath, [System.IO.FileMode]::OpenOrCreate, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
        try {
            [System.IO.File]::WriteAllText($ReadyPath, 'locked')
            while (-not (Test-Path -LiteralPath $ReleasePath)) { Start-Sleep -Milliseconds 20 }
        }
        finally {
            $handle.Dispose()
        }
        """;

    private const string CompetingSaveScript = """
        param([string]$CoreDll, [string]$Root, [string]$Site, [string]$CandidatePath, [string]$Expected, [string]$ReadyPath, [string]$GoPath)
        Add-Type -Path $CoreDll
        [System.IO.File]::WriteAllText($ReadyPath, 'ready')
        while (-not (Test-Path -LiteralPath $GoPath)) { Start-Sleep -Milliseconds 10 }
        $json = [System.IO.File]::ReadAllText($CandidatePath)
        $map = [MTM_WinUI3_Library.Factory_Wayfinding.Core.FactoryMapJson]::Deserialize($json)
        $store = [MTM_WinUI3_Library.Factory_Wayfinding.Core.Service_FactoryMapStore]::new($Root)
        try {
            $saved = $store.SaveAsync($map, [int]$Expected).GetAwaiter().GetResult()
            Write-Output "OK revision=$($saved.Revision)"
            exit 0
        }
        catch {
            $errorRecord = $_.Exception
            while ($null -ne $errorRecord.InnerException) { $errorRecord = $errorRecord.InnerException }
            Write-Output "FAIL $($errorRecord.GetType().FullName) :: $($errorRecord.Message)"
            exit 1
        }
        """;

    [Fact]
    public async Task SaveAsync_TwoCompetingProcessesOnSameRevision_OneSucceedsAndLoserGetsTypedConflict()
    {
        using var temp = new TempDirectory();
        TestMaps.CreateSite(temp.Path, "demo");
        var store = new Service_FactoryMapStore(temp.Path);
        await store.SaveAsync(TestMaps.Demo(), expectedRevision: 0);

        var script = Path.Combine(temp.Path, "competing-save.ps1");
        File.WriteAllText(script, CompetingSaveScript, new UTF8Encoding(false));
        var candidateA = Path.Combine(temp.Path, "candidate-a.json");
        var candidateB = Path.Combine(temp.Path, "candidate-b.json");
        File.WriteAllText(candidateA, FactoryMapJson.Serialize(TestMaps.Demo() with { Revision = 2 }), new UTF8Encoding(false));
        File.WriteAllText(candidateB, FactoryMapJson.Serialize(TestMaps.Demo() with { Revision = 2 }), new UTF8Encoding(false));
        var coreDll = typeof(Service_FactoryMapStore).Assembly.Location;
        var readyA = Path.Combine(temp.Path, "ready-a");
        var readyB = Path.Combine(temp.Path, "ready-b");
        var go = Path.Combine(temp.Path, "go");

        using var processA = StartPwsh(script, coreDll, temp.Path, "demo", candidateA, "1", readyA, go);
        using var processB = StartPwsh(script, coreDll, temp.Path, "demo", candidateB, "1", readyB, go);
        var outputA = processA.StandardOutput.ReadToEndAsync();
        var errorA = processA.StandardError.ReadToEndAsync();
        var outputB = processB.StandardOutput.ReadToEndAsync();
        var errorB = processB.StandardError.ReadToEndAsync();
        try
        {
            await WaitForFileAsync(readyA, TimeSpan.FromSeconds(30));
            await WaitForFileAsync(readyB, TimeSpan.FromSeconds(30));
            File.WriteAllText(go, "go");

            using var exitTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            await Task.WhenAll(processA.WaitForExitAsync(exitTimeout.Token), processB.WaitForExitAsync(exitTimeout.Token));

            var results = new[]
            {
                (Exit: processA.ExitCode, Output: (await outputA).Trim(), Error: (await errorA).Trim()),
                (Exit: processB.ExitCode, Output: (await outputB).Trim(), Error: (await errorB).Trim()),
            };
            var winner = Assert.Single(results, result => result.Output == "OK revision=2");
            Assert.Equal(0, winner.Exit);
            var loser = Assert.Single(results, result => result.Output != "OK revision=2");
            Assert.NotEqual(0, loser.Exit);
            Assert.StartsWith("FAIL MTM_WinUI3_Library.Factory_Wayfinding.Core.FactoryMapRevisionConflictException", loser.Output, StringComparison.Ordinal);
            Assert.Contains("expected revision 1, actual revision 2", loser.Output, StringComparison.Ordinal);
            Assert.True(string.IsNullOrEmpty(winner.Error) && string.IsNullOrEmpty(loser.Error), $"Unexpected stderr: {winner.Error} {loser.Error}");
        }
        finally
        {
            File.WriteAllText(go, "go");
        }

        var site = Path.Combine(temp.Path, "demo");
        Assert.Equal(2, (await store.LoadAsync("demo")).Revision);
        var backup = FactoryMapJson.Deserialize(File.ReadAllText(Path.Combine(site, "map.previous.json")));
        Assert.Equal(1, backup.Revision);
        Assert.Empty(Directory.GetFiles(site, ".map.*.tmp"));
        Assert.Empty(Directory.GetFiles(site, ".map.*.rollback"));
        Assert.Equal(
            [".map.lock", "floor.svg", "map.json", "map.previous.json"],
            Directory.GetFiles(site).Select(path => Path.GetFileName(path)!).OrderBy(name => name, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public async Task SaveAsync_TwoTasksInSameProcessOnSameRevision_OneSucceedsAndLoserGetsTypedConflict()
    {
        using var temp = new TempDirectory();
        TestMaps.CreateSite(temp.Path, "demo");
        var first = new Service_FactoryMapStore(temp.Path);
        var second = new Service_FactoryMapStore(temp.Path);
        await first.SaveAsync(TestMaps.Demo(), expectedRevision: 0);

        var (successes, failures) = await RaceAsync(
            () => first.SaveAsync(TestMaps.Demo() with { Revision = 2 }, expectedRevision: 1),
            () => second.SaveAsync(TestMaps.Demo() with { Revision = 2 }, expectedRevision: 1));

        Assert.Equal(1, successes);
        var conflict = Assert.IsType<FactoryMapRevisionConflictException>(Assert.Single(failures));
        Assert.Equal(1, conflict.ExpectedRevision);
        Assert.Equal(2, conflict.ActualRevision);
        Assert.Equal(2, (await first.LoadAsync("demo")).Revision);
        var backup = FactoryMapJson.Deserialize(File.ReadAllText(Path.Combine(temp.Path, "demo", "map.previous.json")));
        Assert.Equal(1, backup.Revision);
        Assert.Empty(Directory.GetFiles(Path.Combine(temp.Path, "demo"), ".map.*.tmp"));
        Assert.Empty(Directory.GetFiles(Path.Combine(temp.Path, "demo"), ".map.*.rollback"));
    }

    [Fact]
    public async Task SaveAsync_SynchronizedWritersOnSameRevision_ExactlyOneSucceedsAndLoserGetsTypedConflict()
    {
        using var temp = new TempDirectory();
        TestMaps.CreateSite(temp.Path, "demo");
        var store = new Service_FactoryMapStore(temp.Path);
        await store.SaveAsync(TestMaps.Demo(), expectedRevision: 0);

        using var start = new ManualResetEventSlim(false);
        var writers = Enumerable.Range(0, 2)
            .Select(_ => Task.Run(async () =>
            {
                start.Wait();
                try
                {
                    await store.SaveAsync(TestMaps.Demo() with { Revision = 2 }, expectedRevision: 1);
                    return (Exception?)null;
                }
                catch (Exception ex)
                {
                    return ex;
                }
            }))
            .ToArray();
        start.Set();
        var outcomes = await Task.WhenAll(writers).WaitAsync(TimeSpan.FromSeconds(60));

        Assert.Equal(1, outcomes.Count(outcome => outcome is null));
        var failures = outcomes.Where(outcome => outcome is not null).Select(outcome => outcome!).ToList();
        var conflict = Assert.IsType<FactoryMapRevisionConflictException>(Assert.Single(failures));
        Assert.Equal(1, conflict.ExpectedRevision);
        Assert.Equal(2, conflict.ActualRevision);
        Assert.Equal(2, (await store.LoadAsync("demo")).Revision);
        var backup = FactoryMapJson.Deserialize(File.ReadAllText(Path.Combine(temp.Path, "demo", "map.previous.json")));
        Assert.Equal(1, backup.Revision);
        Assert.Empty(Directory.GetFiles(Path.Combine(temp.Path, "demo"), ".map.*.tmp"));
        Assert.Empty(Directory.GetFiles(Path.Combine(temp.Path, "demo"), ".map.*.rollback"));
    }

    [Fact]
    public async Task SaveAsync_ReplacementFailure_KeepsPriorMapAndValidBackup_AndReleasesLock()
    {
        using var temp = new TempDirectory();
        TestMaps.CreateSite(temp.Path, "demo");
        var site = Path.Combine(temp.Path, "demo");
        var store = new Service_FactoryMapStore(temp.Path);
        await store.SaveAsync(TestMaps.Demo(), expectedRevision: 0);
        await store.SaveAsync(TestMaps.Demo() with { Revision = 2 }, expectedRevision: 1);

        var mapPath = Path.Combine(site, "map.json");
        var backupPath = Path.Combine(site, "map.previous.json");
        var revisionTwo = File.ReadAllBytes(mapPath);
        var backupBefore = File.ReadAllBytes(backupPath);

        using (var blocker = new FileStream(mapPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var failure = await Record.ExceptionAsync(
                () => store.SaveAsync(TestMaps.Demo() with { Revision = 3 }, expectedRevision: 2));

            Assert.IsAssignableFrom<IOException>(failure);
            Assert.Equal(revisionTwo, File.ReadAllBytes(mapPath));
            Assert.Equal(backupBefore, File.ReadAllBytes(backupPath));
            var backup = FactoryMapJson.Deserialize(File.ReadAllText(backupPath));
            Assert.Equal(1, backup.Revision);
            Assert.Empty(Directory.GetFiles(site, ".map.*.tmp"));
            Assert.Empty(Directory.GetFiles(site, ".map.*.rollback"));
        }

        var retried = await store.SaveAsync(TestMaps.Demo() with { Revision = 3 }, expectedRevision: 2);
        Assert.Equal(3, retried.Revision);
        Assert.Equal(3, (await store.LoadAsync("demo")).Revision);
        var promotedBackup = FactoryMapJson.Deserialize(File.ReadAllText(backupPath));
        Assert.Equal(2, promotedBackup.Revision);
        Assert.Empty(Directory.GetFiles(site, ".map.*.tmp"));
        Assert.Empty(Directory.GetFiles(site, ".map.*.rollback"));
    }

    [Fact]
    public async Task SaveAsync_WaitsForSiteLockHeldByCompetingProcess_ThenSucceeds()
    {
        using var temp = new TempDirectory();
        TestMaps.CreateSite(temp.Path, "demo");
        var store = new Service_FactoryMapStore(temp.Path);
        await store.SaveAsync(TestMaps.Demo(), expectedRevision: 0);

        var site = Path.Combine(temp.Path, "demo");
        var script = Path.Combine(temp.Path, "hold-lock.ps1");
        File.WriteAllText(script, HoldLockScript, new UTF8Encoding(false));
        var ready = Path.Combine(temp.Path, "lock-ready");
        var release = Path.Combine(temp.Path, "lock-release");

        using var holder = StartPwsh(script, Path.Combine(site, ".map.lock"), ready, release);
        await WaitForFileAsync(ready, TimeSpan.FromSeconds(30));
        try
        {
            var save = Task.Run(() => store.SaveAsync(TestMaps.Demo() with { Revision = 2 }, expectedRevision: 1));
            await Task.Delay(500);
            Assert.False(save.IsCompleted);

            File.WriteAllText(release, "go");
            var saved = await save.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Equal(2, saved.Revision);
            Assert.Equal(2, (await store.LoadAsync("demo")).Revision);
        }
        finally
        {
            File.WriteAllText(release, "go");
            using var exitTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await holder.WaitForExitAsync(exitTimeout.Token);
        }
    }

    [Fact]
    public async Task SaveAsync_LeavesForeignTempFilesAndCleansOnlyOwnedOnes()
    {
        using var temp = new TempDirectory();
        TestMaps.CreateSite(temp.Path, "demo");
        var site = Path.Combine(temp.Path, "demo");
        var store = new Service_FactoryMapStore(temp.Path);
        await store.SaveAsync(TestMaps.Demo(), expectedRevision: 0);

        var foreignTemp = Path.Combine(site, ".map.foreign.tmp");
        var foreignRollback = Path.Combine(site, ".map.foreign.rollback");
        File.WriteAllText(foreignTemp, "other writer temp");
        File.WriteAllText(foreignRollback, "other writer rollback");

        await store.SaveAsync(TestMaps.Demo() with { Revision = 2 }, expectedRevision: 1);

        Assert.True(File.Exists(foreignTemp));
        Assert.True(File.Exists(foreignRollback));
        Assert.Equal("other writer temp", File.ReadAllText(foreignTemp));
        Assert.Equal("other writer rollback", File.ReadAllText(foreignRollback));
        Assert.Equal([foreignTemp], Directory.GetFiles(site, ".map.*.tmp"));
        Assert.Equal([foreignRollback], Directory.GetFiles(site, ".map.*.rollback"));
    }

    [Fact]
    public async Task SaveAsync_DifferentlySpelledRootsOfSameSite_OneWinnerAndTypedConflict()
    {
        using var temp = new TempDirectory();
        TestMaps.CreateSite(temp.Path, "demo");
        var plain = new Service_FactoryMapStore(temp.Path);
        await plain.SaveAsync(TestMaps.Demo(), expectedRevision: 0);
        var trailingSeparator = new Service_FactoryMapStore(temp.Path + Path.DirectorySeparatorChar);
        var upperCase = new Service_FactoryMapStore(temp.Path.ToUpperInvariant());

        var (successes, failures) = await RaceAsync(
            () => plain.SaveAsync(TestMaps.Demo() with { Revision = 2 }, expectedRevision: 1),
            () => trailingSeparator.SaveAsync(TestMaps.Demo() with { Revision = 2 }, expectedRevision: 1),
            () => upperCase.SaveAsync(TestMaps.Demo() with { Revision = 2 }, expectedRevision: 1));

        Assert.Equal(1, successes);
        Assert.Equal(2, failures.Count);
        Assert.All(failures, failure =>
        {
            var conflict = Assert.IsType<FactoryMapRevisionConflictException>(failure);
            Assert.Equal(1, conflict.ExpectedRevision);
            Assert.Equal(2, conflict.ActualRevision);
        });
        Assert.Equal(2, (await plain.LoadAsync("demo")).Revision);
        var backup = FactoryMapJson.Deserialize(File.ReadAllText(Path.Combine(temp.Path, "demo", "map.previous.json")));
        Assert.Equal(1, backup.Revision);
        Assert.Empty(Directory.GetFiles(Path.Combine(temp.Path, "demo"), ".map.*.tmp"));
        Assert.Empty(Directory.GetFiles(Path.Combine(temp.Path, "demo"), ".map.*.rollback"));
    }

    private static async Task<(int Successes, List<Exception> Failures)> RaceAsync(params Func<Task<FactoryMap>>[] writers)
    {
        var tasks = writers
            .Select(writer => Task.Run(async () =>
            {
                try
                {
                    await writer();
                    return (Exception?)null;
                }
                catch (Exception ex)
                {
                    return ex;
                }
            }))
            .ToArray();

        var outcomes = await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(60));
        return (
            outcomes.Count(outcome => outcome is null),
            outcomes.Where(outcome => outcome is not null).Select(outcome => outcome!).ToList());
    }

    private static Process StartPwsh(string script, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("pwsh")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-File");
        startInfo.ArgumentList.Add(script);
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return Process.Start(startInfo)
            ?? throw new InvalidOperationException("pwsh could not be started; the repository's local gates run under pwsh, so it must be on PATH.");
    }

    private static async Task WaitForFileAsync(string path, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (!File.Exists(path))
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException($"Timed out waiting for the signal file '{path}'.");
            }

            await Task.Delay(25);
        }
    }
}
