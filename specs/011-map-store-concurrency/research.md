# Research: Map store concurrency — protect concurrent edits and backup

## Current implementation located

`MTM_WinUI3_Library.Factory_Wayfinding.Core/Services/Service_FactoryMapStore.cs`:

- `SaveAsync` (line 142) validates the site name, resolves the site directory and at lines 158-169 reads the stored revision through `ReadStoredRevisionAsync` (line 281). Nothing owns the site at that moment: no lock file, no gate, no in-process serialization. Two writers can both read revision `N` and both pass the check.
- Lines 171-183 check `candidate.Revision == expectedRevision + 1` (`REVISION_SEQUENCE`); lines 185-189 run `FactoryMapValidator.Validate`; line 191 creates the site directory.
- Lines 193-203 write a unique temp file `.map.<guid>.tmp` with `File.WriteAllTextAsync` and revalidate it with `ReadMapFileAsync`.
- Lines 207-216 replace an existing map: the canonical backup `map.previous.json` is deleted at lines 210-213 **before** `File.Replace(tempPath, mapPath, backupPath, ignoreMetadataErrors: true)` at line 215. If the replace throws, the previous backup is already gone.
- Lines 222-236 clean the temp file in `finally`; only the save's own path is deleted, so no foreign file is removed, but there is no rollback copy and no ownership concept.
- `FactoryMapRevisionConflictException` (`Models/Model_FactoryMap.cs` line 199) already carries `ExpectedRevision` and `ActualRevision`; the CLI already catches it.

## What the platform provides (Microsoft Learn)

- `File.Replace(source, destination, backup, ignoreMetadataErrors)` replaces the destination with the source and creates a backup of the file that was replaced; the backup file is only produced as part of the replacement. If the destination backup already exists it is overwritten, so a caller must not rely on it surviving until the replacement commits.
- `ReplaceFileW` opens the replaced file with `GENERIC_READ | DELETE | SYNCHRONIZE` and sharing mode `FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE`. A destination held open without delete sharing therefore makes the replacement fail, which is a deterministic failure injection without a production test hook.
- For generic replacement failures the replaced and replacement files retain their original names and no backup file exists; `ERROR_UNABLE_TO_MOVE_REPLACEMENT_2` can leave the old file under the backup name, so a unique rollback path must be kept rather than deleted after a failed replace.
- `new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)` takes an exclusive handle that a second open from another process (or another handle) cannot share; the operating system releases it when the handle closes or the process exits. This is the cross-process lock; the lock file's presence on disk means nothing.

## What the existing tests already pin

- `MapStoreTests.SaveAsync_RoundTripsAllSupportedFieldsAndRetainsPreviousRevision` (line 361): first save leaves no backup; second save leaves backup revision 1; third save leaves backup revision 2.
- `M4_FailedSave_LeavesPreviousRevisionReadableAndUnchanged` (line 411): invalid candidate throws `UNKNOWN_FLOOR`, map bytes unchanged, no `.map.*.tmp` files.
- `M4_StaleRevision_ThrowsConflictBeforeReplacingFile` (line 437): expected 1 against stored 2 throws `FactoryMapRevisionConflictException(1, 2)` with the map unchanged.
- `SaveAsync_RevisionSequenceMismatch_RejectedWithoutWriting` (line 457): candidate revision 5 with expected 1 reports `REVISION_SEQUENCE`.
- `SaveAsync_Cancelled_LeavesPreviousRevisionUnchanged` (line 474): an already-cancelled token throws `OperationCanceledException` and leaves no temp files.

## Decisions

- Ownership is two-layered: a static `ConcurrentDictionary<string, SemaphoreSlim>` gate keyed on the canonical site path (full path, trailing separator trimmed, upper-cased on Windows) serializes tasks in one process; an exclusive `FileShare.None` handle on `<siteDirectory>/.map.lock` with 10 ms doubling backoff capped at 200 ms serializes processes. The gate is released after the handle closes.
- The stored revision is re-read under ownership; the missing-directory case with a non-zero expected revision conflicts with actual 0 before anything is created.
- The rollback copy is `.map.<guid>.rollback`, passed to `File.Replace` as its backup argument; after success it is moved over `map.previous.json` with `File.Move(rollback, backup, overwrite: true)`. On failure the rollback is left in place if it exists.
- Cleanup deletes only the temp path (always, when it still exists) and the rollback path (only after a successful replacement and promotion).
- Tests live in a new `MapStoreConcurrencyTests.cs`; the competing process is a `pwsh` child that loads the test output's `MTM_WinUI3_Library.Factory_Wayfinding.Core.dll` with `Add-Type` and calls the real `SaveAsync` from an isolated `TempDirectory` root.
