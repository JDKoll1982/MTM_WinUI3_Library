# Data model: Map store concurrency — protect concurrent edits and backup

No map schema or model type changes. The change is the ownership protocol and the files the store creates beside `map.json`.

## Files in one site directory

| File | Owner | Lifecycle |
| --- | --- | --- |
| `map.json` | the site | replaced only while the site lock is held, through a unique owned temp file |
| `map.previous.json` | the site | the immediately replaced revision; overwritten only after a successful replacement promoted the rollback copy |
| `.map.lock` | the site | opens exclusively (`FileShare.None`) to own the site; stays on disk, presence is not ownership; the open handle is the lock |
| `.map.<guid>.tmp` | the saving call | created with `FileMode.CreateNew`, revalidated, moved or replaced into `map.json`, deleted by the same call when it still exists |
| `.map.<guid>.rollback` | the saving call during replacement | written by `File.Replace` as the backup of the replaced map; promoted to `map.previous.json` on success, kept on failure when it exists |

## Ownership state

- `SiteGates`: `ConcurrentDictionary<string, SemaphoreSlim>` keyed by `CanonicalSiteKey(siteDirectory)`.
- `CanonicalSiteKey`: `Path.GetFullPath`, `Path.TrimEndingDirectorySeparator`, and `ToUpperInvariant()` on Windows only.
- `AcquireSiteLockAsync`: awaits the gate with the caller's token, then retries `new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)` catching `IOException` and delaying 10 ms, 20 ms, 40 ms, 80 ms, 160 ms, then 200 ms until acquired. The owner record (`pid=<id>;at=<utc>`) is written into the handle for diagnosis only.
- `SiteLock.Dispose`: closes the handle first, then releases the gate, so a waiter never observes the gate free while the file handle is still held.

## Save state machine

| Order | Step | Failure exit |
| --- | --- | --- |
| 1 | validate the site name and resolve the site directory | `FactoryMapValidationException` (existing) |
| 2 | if the directory does not exist and `expectedRevision != 0` | `FactoryMapRevisionConflictException(expectedRevision, 0)` |
| 3 | create the directory if needed and acquire ownership | `OperationCanceledException` while waiting |
| 4 | re-read the stored revision from `map.json` (or 0 when absent) under ownership | `CURRENT_MAP_INVALID` when unreadable |
| 5 | compare the stored revision with `expectedRevision` | `FactoryMapRevisionConflictException(expectedRevision, actualRevision)` |
| 6 | require `candidate.Revision == expectedRevision + 1` | `REVISION_SEQUENCE` issue |
| 7 | `FactoryMapValidator.Validate(candidate, siteDirectory)` | `FactoryMapValidationException` |
| 8 | serialize and write `.map.<guid>.tmp` (`FileMode.CreateNew`, write-through) | exception; the temp path is deleted in `finally` |
| 9 | revalidate the temp file with `ReadMapFileAsync` and check cancellation | `FactoryMapValidationException` or `OperationCanceledException`; temp deleted |
| 10 | existing map: `File.Replace(temp, map, rollback, ignoreMetadataErrors: true)`; absent map: `File.Move(temp, map)` | on failure `map.json` stays as it was, the rollback copy is kept if it exists, temp deleted |
| 11 | after a successful replace: `File.Move(rollback, map.previous.json, overwrite: true)` | map already new; rollback kept if the promotion throws |
| 12 | release ownership; delete the temp path and, after a successful replacement and promotion, the rollback path | never touches foreign `.map.*` files |

## Test fixtures

- `TempDirectory` (isolated root under `%TEMP%/factory-wayfinding-tests-<guid>`), `TestMaps.CreateSite(root, "demo")`, `TestMaps.Demo()` (revision 1), revision 2 and 3 candidates as `map with { Revision = n }`.
- Candidate JSON files for child processes are written inside the same isolated root, outside the site directory.
- Child script arguments: `-CoreDll <test output Core.dll> -Root <isolated root> -Site demo -Candidate <json path> -Expected <n> -Go <signal path> -Ready <signal path>`.
