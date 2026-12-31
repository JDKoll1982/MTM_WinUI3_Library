# Implementation Plan: Map store concurrency — protect concurrent edits and backup

## Summary

`Service_FactoryMapStore.SaveAsync` takes exclusive ownership of one canonical site before it reads anything it commits against: a static per-canonical-path `SemaphoreSlim` gate serializes tasks in one process and an exclusive `FileShare.None` handle on `<siteDirectory>/.map.lock`, retried with 10 ms doubling backoff capped at 200 ms, serializes processes. Under that ownership the stored revision is re-read from `map.json` and compared with `expectedRevision` (the existing typed `FactoryMapRevisionConflictException`), the `REVISION_SEQUENCE` rule and `FactoryMapValidator.Validate` run, a unique `.map.<guid>.tmp` is created with `FileMode.CreateNew`, written through and revalidated with `ReadMapFileAsync`, and an existing map is replaced by `File.Replace(temp, map, .map.<guid>.rollback, ignoreMetadataErrors: true)` so the canonical `map.previous.json` is never deleted before the replacement commits. After a successful replace the rollback copy is promoted with `File.Move(rollback, map.previous.json, overwrite: true)`; a failed replace keeps the prior map and the valid backup and leaves the rollback copy in place if it exists. `finally` deletes only this save's own temp and rollback paths.

## Project Structure

```text
MTM_WinUI3_Library.Factory_Wayfinding.Core/
  Services/Service_FactoryMapStore.cs                               # changed: ownership, commit-time revision re-read, unique rollback, owned cleanup
MTM_WinUI3_Library.Factory_Wayfinding.Tests/
  MapStoreConcurrencyTests.cs                                      # new: cross-process lock hold, competing-process save, two-task race, injected replace failure
specs/011-map-store-concurrency/
  spec.md plan.md research.md data-model.md tasks.md mtm-verification.md mtm-mcp.json
```

**Structure Decision**: one existing Core service is hardened in place and one new test class is added to the Wayfinding Tests project, which already references Core and copies `maps/demo/map.json` as `demo.json`; the competing process uses `pwsh` to load the test output's Core assembly, so no new project or package is needed.

## Call paths

```calls save a candidate map under exclusive ownership of one canonical site
  SaveAsync() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Services/Service_FactoryMapStore.cs:142
+   AcquireSiteLockAsync() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Services/Service_FactoryMapStore.cs
+     CanonicalSiteKey() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Services/Service_FactoryMapStore.cs
+   PromoteRollback() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Services/Service_FactoryMapStore.cs
    ReadStoredRevisionAsync() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Services/Service_FactoryMapStore.cs:281
    ReadMapFileAsync() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Services/Service_FactoryMapStore.cs:242
```
note: `SaveAsync` acquires the site lock before re-reading the stored revision and holds it through validation, temp write and replacement until the rollback copy is promoted or the failure path starts cleanup.

```calls reuse the existing conflict type, validator and serialization
  SaveAsync() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Services/Service_FactoryMapStore.cs:142
    FactoryMapRevisionConflictException() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Models/Model_FactoryMap.cs:201
    FactoryMapValidator.Validate() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Validation/FactoryMapValidator.cs:24
    FactoryMapJson.Serialize() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Serialization/FactoryMapJson.cs:43
```
note: the typed conflict keeps `ExpectedRevision` and `ActualRevision`; the validator and serializer are called under the lock rather than before it.

## Code pins

```csharp MTM_WinUI3_Library.Factory_Wayfinding.Core/Services/Service_FactoryMapStore.cs:158-169 hl=160
        if (File.Exists(mapPath))
        {
            var actualRevision = await ReadStoredRevisionAsync(mapPath, cancellationToken).ConfigureAwait(false);
            if (actualRevision != expectedRevision)
            {
                throw new FactoryMapRevisionConflictException(expectedRevision, actualRevision);
            }
        }
        else if (expectedRevision != 0)
        {
            throw new FactoryMapRevisionConflictException(expectedRevision, 0);
        }
```
pin 160 `ReadStoredRevisionAsync`: the stored revision is read before any ownership exists, so two writers can both pass this check; the new code re-reads it only after acquiring the site lock.

```csharp MTM_WinUI3_Library.Factory_Wayfinding.Core/Services/Service_FactoryMapStore.cs:207-216 hl=210
            if (File.Exists(mapPath))
            {
                var backupPath = Path.Combine(siteDirectory, BackupFileName);
                if (File.Exists(backupPath))
                {
                    File.Delete(backupPath);
                }

                File.Replace(tempPath, mapPath, backupPath, ignoreMetadataErrors: true);
            }
```
pin 210 `backupPath`: the existing backup is deleted before `File.Replace`; the new code passes a unique rollback copy instead and promotes it to `map.previous.json` only after the replacement succeeds.

```csharp sketch MTM_WinUI3_Library.Factory_Wayfinding.Core/Services/Service_FactoryMapStore.cs hl=1
using var siteLock = await AcquireSiteLockAsync(siteDirectory, cancellationToken);
var actualRevision = File.Exists(mapPath)
    ? await ReadStoredRevisionAsync(mapPath, cancellationToken)
    : 0;
if (actualRevision != expectedRevision)
{
    throw new FactoryMapRevisionConflictException(expectedRevision, actualRevision);
}
File.Replace(tempPath, mapPath, rollbackPath, ignoreMetadataErrors: true);
File.Move(rollbackPath, backupPath, overwrite: true);
```
pin 1 `siteLock`: ownership is taken before the stored revision is re-read; the unique rollback copy receives the replaced map and is promoted to `map.previous.json` only after `File.Replace` returns.

## States

This change adds no public state or lifecycle to the map model. The store gains internal ownership handles and two owned file paths per save; the state machine of one save (steps 1-12) is recorded in [data-model.md](data-model.md), and no screen or UI state exists because this is a Core storage card.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS — the change stays in Wayfinding Core `Service_FactoryMapStore` and uses only the base class library (`FileStream`, `File.Replace`, `File.Move`, `SemaphoreSlim`); no WinUI, CLI or sensor type is referenced. |
| II. Naming and Namespace Discipline | PASS — existing `Service_FactoryMapStore` keeps its name and namespace; new private helpers follow the file's existing private-method naming; the new test class `MapStoreConcurrencyTests` matches `MapStoreTests`. |
| III. WinUI 3 View Purity | PASS — no XAML, view model or TestHost change. |
| IV. Offline, Local-Only and Privacy Safe | PASS — coordination is a local lock file and local process gate; no network, no service, no employee data. |
| V. Test-Backed Behaviour | PASS — isolated-root tests pin the cross-process lock hold, competing-process save, two-task race, foreign-file preservation and injected replacement failure; existing store tests stay unchanged and green. |
| VI. Small, Complete, Documented Surfaces | PASS — no public signature change; the lock file name and file lifecycle are documented in the report and data model; research records the platform evidence. |
| VII. Build and Platform Constraints | PASS — Core stays net10.0 with x64 mappings, no new package, zero new warnings, CI stays local through `eng/verify-ci.ps1`. |

MTM-CONSTITUTION: PASS
