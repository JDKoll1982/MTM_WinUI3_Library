# Feature verification: Map store concurrency — protect concurrent edits and backup (W04)

Feature directory `specs/011-map-store-concurrency`, branch `main`, Factory Wayfinding library. Companion context `specs/011-map-store-concurrency/.spec-context.json`; run form `MTM_DeepSeek/.run/W04.json`.

## Summary of the change

- `MTM_WinUI3_Library.Factory_Wayfinding.Core/Services/Service_FactoryMapStore.cs` (changed):
  - New private members: `LockFileName = ".map.lock"`, static `ConcurrentDictionary<string, SemaphoreSlim> SiteGates`, `AcquireSiteLockAsync`, `CanonicalSiteKey`, `WriteLockOwner`, `WriteOwnedTextAsync`, `PromoteRollback`, `DeleteOwnedFile` and the nested `SiteLock` lease.
  - `SaveAsync` now resolves the canonical site directory, conflicts `(expected, 0)` when the directory is missing and `expectedRevision != 0`, creates the directory, waits on the canonical-path gate and takes the exclusive `FileShare.None` handle on `<siteDirectory>/.map.lock` (10 ms doubling backoff capped at 200 ms, retried until acquired or the caller's token cancels), and only then re-reads the stored revision from `map.json` (`ReadStoredRevisionAsync` or 0 when absent) and throws the existing typed `FactoryMapRevisionConflictException(expectedRevision, actualRevision)` on mismatch.
  - Under the same ownership: `REVISION_SEQUENCE` check (`candidate.Revision == expectedRevision + 1`), `FactoryMapValidator.Validate(candidate, siteDirectory)`, `FactoryMapJson.Serialize`, the unique owned temp file `.map.<guid>.tmp` via `FileMode.CreateNew` + `FileOptions.WriteThrough` (`WriteOwnedTextAsync`) and the `ReadMapFileAsync` revalidation pass.
  - Replacement: existing map -> `File.Replace(tempPath, mapPath, .map.<guid>.rollback, ignoreMetadataErrors: true)` where the third argument is a unique rollback copy, followed by `PromoteRollback` (`File.Move(rollback, map.previous.json, overwrite: true)`) only after the replacement returned; absent map -> `File.Move(tempPath, mapPath)` with no backup. The canonical `map.previous.json` is no longer deleted before replacement.
  - `finally`: `DeleteOwnedFile(tempPath)` always (when it still exists) and `DeleteOwnedFile(rollbackPath)` only after a successful replacement and promotion; when the replacement fails the rollback copy is kept if it exists. Foreign `.map.*` files are never touched. `SiteLock.Dispose` closes the file handle and then releases the gate.
- `MTM_WinUI3_Library.Factory_Wayfinding.Tests/MapStoreConcurrencyTests.cs` (new): 7 tests in isolated `TempDirectory` roots.
  1. `SaveAsync_WaitsForSiteLockHeldByCompetingProcess_ThenSucceeds` - a real `pwsh` child opens `.map.lock` with `FileShare.None` and signals; the in-process save is still pending after 500 ms and succeeds at revision 2 after the child releases.
  2. `SaveAsync_LeavesForeignTempFilesAndCleansOnlyOwnedOnes` - `.map.foreign.tmp` and `.map.foreign.rollback` survive a save with their contents while the save's own temp/rollback are gone.
  3. `SaveAsync_DifferentlySpelledRootsOfSameSite_OneWinnerAndTypedConflict` - three stores built from the plain root, a trailing-separator root and an upper-case root race revision 1: 1 success, 2 `FactoryMapRevisionConflictException(1, 2)`.
  4. `SaveAsync_TwoCompetingProcessesOnSameRevision_OneSucceedsAndLoserGetsTypedConflict` - two `pwsh` children load the test output Core assembly, deserialize candidates from the isolated root and call the real `SaveAsync(Request 1)` behind a go-file barrier: exactly one prints `OK revision=2` (exit 0), the other `FAIL ...FactoryMapRevisionConflictException :: ... expected revision 1, actual revision 2.` (exit 1); final map revision 2, backup valid revision 1, no `.map.*.tmp`/`.map.*.rollback`, site directory holds only `.map.lock`, `floor.svg`, `map.json`, `map.previous.json`.
  5. `SaveAsync_TwoTasksInSameProcessOnSameRevision_OneSucceedsAndLoserGetsTypedConflict` - two stores/tasks, one winner, typed loser conflict(1, 2).
  6. `SaveAsync_SynchronizedWritersOnSameRevision_ExactlyOneSucceedsAndLoserGetsTypedConflict` - two writers released from a `ManualResetEventSlim` barrier, same outcome.
  7. `SaveAsync_ReplacementFailure_KeepsPriorMapAndValidBackup_AndReleasesLock` - holds `map.json` open with `FileAccess.Read` + `FileShare.Read` (delete sharing denied, which `ReplaceFileW` requires), save throws `IOException`, `map.json` bytes still revision 2, `map.previous.json` bytes unchanged and still deserializes as revision 1, no owned `.map.*.tmp` or `.map.*.rollback` remains; after release the retry saves revision 3 and promotes backup revision 2.

Unchanged: `IFactoryMapStore`, `FactoryMapRevisionConflictException` (`ExpectedRevision`, `ActualRevision`), the map schema, validator, serializer, `MapStoreTests.cs`, CLI, WinUI view model and TestHost.

## Check-to-test map

| Check | Tests |
| --- | --- |
| W04.01 | `SaveAsync_WaitsForSiteLockHeldByCompetingProcess_ThenSucceeds` (per-site cross-process ownership), `SaveAsync_DifferentlySpelledRootsOfSameSite_OneWinnerAndTypedConflict` (canonical key, commit-time revision re-read), `SaveAsync_LeavesForeignTempFilesAndCleansOnlyOwnedOnes` (owned-only cleanup), `SaveAsync_ReplacementFailure_KeepsPriorMapAndValidBackup_AndReleasesLock` (unique rollback kept until success). |
| W04.02 | `SaveAsync_TwoCompetingProcessesOnSameRevision_OneSucceedsAndLoserGetsTypedConflict` (two isolated `pwsh` processes), `SaveAsync_TwoTasksInSameProcessOnSameRevision_OneSucceedsAndLoserGetsTypedConflict` (two tasks in one process), both only in `TempDirectory` roots. |
| W04.03 | `SaveAsync_SynchronizedWritersOnSameRevision_ExactlyOneSucceedsAndLoserGetsTypedConflict` (barrier-synchronised writers), `SaveAsync_ReplacementFailure_KeepsPriorMapAndValidBackup_AndReleasesLock` (injected replacement failure). |

## TDD record

1. T001: the three W04.01 tests were written against the unmodified store and run red: `SaveAsync_WaitsForSiteLockHeldByCompetingProcess_ThenSucceeds` failed `Assert.False() Failure Expected: False Actual: True` (the save completed while the competing `pwsh` process held `.map.lock`, because the old store never took ownership), and `SaveAsync_DifferentlySpelledRootsOfSameSite_OneWinnerAndTypedConflict` failed `Assert.Equal() Failure: Values differ Expected: 1 Actual: 2` (both writers passed the early revision check and both succeeded - the original finding). `SaveAsync_LeavesForeignTempFilesAndCleansOnlyOwnedOnes` passed first run because the old cleanup only deleted its own temp path. Result: Failed 2, Passed 1, Total 3.
2. T002: after the store hardening the same three tests passed (Passed 3, Total 3).
3. T003/T004: the four additional tests (competing processes, two tasks, synchronized writers, injected replacement failure) passed first run against the T002 implementation and serve as pass-first-run regression witnesses; `dotnet test --filter FullyQualifiedName~MapStoreConcurrencyTests` -> Passed 7, Total 7; full Wayfinding project -> Passed 89, Total 89.
4. Independent DeepSeek review returned `approve` with no findings and three non-blocking risks listed below; no code change was requested.

## Verification gates (actually run)

| Gate | Outcome |
| --- | --- |
| `dotnet test ... --filter FullyQualifiedName~MapStoreConcurrencyTests` | exit 0 - 7 passed, 0 failed |
| `dotnet test ...` (full Wayfinding project, Debug) | exit 0 - 89 passed, 0 failed |
| `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Wayfinding` | exit 0 - Release builds of Core/Cli/Tests/TestHost (TestHost build 0 warnings, 0 errors), 89/89 tests passed, CLI `validate maps/demo/map.json F1 dock rack` -> `Valid map ... 100 m dock > bend > mid > rack`, `walk maps/demo/map.json a12` -> `100 m dock > bend > mid > rack` |
| `python -B eng/check-layout.py .` | exit 0 - `Layout checks passed` |
| `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Both` | exit 0 - `Local CI passed.` (the earlier `.github/prompts` verifier blocker was reconciled in `tools/spec-kit/verify-setup.ps1`) |

Companion verify-run receipts recorded with the real commands and exit codes: `Map store concurrency tests (W04)` exit 0 (3.4 s), `Full Wayfinding test project` exit 0 (3.1 s), `Repository layout contract` exit 0 (0.1 s), `Local CI gate both libraries` exit 0 (45.1 s).

## Ownership and file contract (T005)

- Ownership per canonical site = static `SemaphoreSlim` gate keyed by `Path.TrimEndingDirectorySeparator(Path.GetFullPath(siteDirectory))` (upper-cased on Windows) + exclusive `FileShare.None` handle on `<siteDirectory>/.map.lock`. The handle carries a diagnostic owner record `pid=<id>;at=<utc>`; the lock file stays on disk and its presence is not ownership. Waiters retry with 10, 20, 40, 80, 160, then 200 ms delays and observe the caller's `CancellationToken`.
- `map.json` is only replaced while the site lock is held. The stored revision is re-read under that ownership; a mismatch is the typed `FactoryMapRevisionConflictException`. `map.previous.json` is written only by promoting the unique `.map.<guid>.rollback` copy after `File.Replace` succeeded. Owned temp and rollback paths are deleted in `finally`; a failed replacement keeps its rollback copy, and foreign `.map.*` files are never swept.

## MCP usage

- Serena - unavailable: connected (session `ad1c2455`) but `lsp.find_symbol` for `Service_FactoryMapStore` returned 0 symbols and `lsp.find_referencing_symbols` for `SaveAsync` raised `No language servers available in the manager`; `s.fs.search_for_pattern` over `Service_FactoryMapStore.cs` worked and was used as the fallback with repository grep, targeted reads and dotnet test/build.
- Microsoft Learn - used: `microsoft_docs_search` then `microsoft_docs_fetch` of `File.Replace` (`https://learn.microsoft.com/en-us/dotnet/api/system.io.file.replace?view=net-10.0`) and `ReplaceFileW` (`https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-replacefilew`). Confirmed the backup is produced by the replacement itself, an existing backup is overwritten, and ReplaceFileW opens the replaced file with DELETE access and `FILE_SHARE_READ|WRITE|DELETE`; this drove the unique-rollback design and the `FileShare.Read` failure injection.
- Context7 - out-of-scope: no third-party library added or changed (base class library and existing xUnit/`pwsh` only).
- WinApp - out-of-scope: W04 is a Core storage card (gate `way`, not in the UI card set); no XAML, view model or visible UI behaviour changed and the TestHost UI was not exercised.
- SonarQube - unavailable: `search_my_sonarqube_projects` lists only `MTM_Waitlist`, `MTM_WIP_Application` and `MTM_Receiving_Application`; no MTM_WinUI3_Library project exists. Fallback: focused and full tests, `eng/verify-libraries.ps1`, `eng/check-layout.py`, `eng/verify-ci.ps1` and the independent DeepSeek review.

## Automated checks

verify-tasks: PASS closed tasks T001 to T004 map to real code and tests that ran: T001 red on the unmodified store then green after T002, T003 and T004 green with 7/7 concurrency and 89/89 Wayfinding tests; T005 report, T006 gates and T007 validation recorded in this report and mtm-mcp.json.
verify.run: PASS W04.01 to W04.03 each map to passing xUnit tests in MapStoreConcurrencyTests.cs (7 passed), full Wayfinding suite 89 passed; eng/verify-libraries.ps1 -Library Wayfinding exit 0; eng/check-layout.py exit 0; eng/verify-ci.ps1 -Library Both exit 0.
review.run: PASS independent DeepSeek review verdict approve with no findings and three recorded non-blocking risks; requirements check worker returned FOUND 0 with all ten functional requirements met.
tdd.verify: PASS red then green recorded for T001 against the unmodified store (save completed while a competing process held the lock; two differently spelled roots produced two successes), then 7 of 7 concurrency tests and 89 of 89 Wayfinding tests pass; the T003/T004 tests passed first run against the T002 implementation and are recorded as regression witnesses.

## Non-blocking risks (from independent review)

1. `File.Replace` success followed by a failed `PromoteRollback` leaves `map.json` at the new revision, `map.previous.json` at the older revision and the orphaned `.map.<guid>.rollback` kept; the caller sees an exception after the map already changed and the next successful save self-heals. Documented in `data-model.md` step 11; not tested.
2. `SiteGates` keeps one `SemaphoreSlim` per distinct canonical site path for the process lifetime; bounded by the number of sites in practice.
3. A first save that fails validation now creates the site directory and `.map.lock` before validation runs; no map is written and the previous behaviour created nothing.

## Blockers

None.
