# Feature Specification: Map store concurrency — protect concurrent edits and backup

## What changes

`Service_FactoryMapStore.SaveAsync` currently checks the stored revision before any ownership is taken, deletes the existing `map.previous.json` backup before calling `File.Replace`, and lets two writers pass the same early check. The store now coordinates writers per canonical site directory across processes with an exclusive lock file plus an in-process gate, re-reads the stored revision under exclusive ownership at commit so a stale writer fails with the typed `FactoryMapRevisionConflictException`, replaces the map through a unique rollback copy that is kept until the replacement succeeds and only then promoted to `map.previous.json`, and cleans up only the temp and rollback files it created itself.

## User Scenarios & Testing

### User Story 1 - Writers for one canonical site take exclusive ownership before committing (Priority: P1)

A save for a site normalizes the site directory to its canonical full path and waits for exclusive ownership: an in-process gate keyed by that canonical path plus an exclusive operating-system lock on `<siteDirectory>/.map.lock`. Only while holding that ownership does it re-read the stored revision, compare it with `expectedRevision`, validate the candidate, write a uniquely named temporary file, revalidate it and replace the map. A writer that waits behind another process or task re-reads the revision after it obtains ownership, so a stale writer never reaches the replacement step and never returns success.

**Why this priority**: this is the original finding — the revision was checked before asynchronous temp-file work, so two writers could both pass the early check.

**Independent Test**: hold the site lock from a genuinely separate process and start `SaveAsync`; assert the save has not completed while the lock is held and completes once it is released. Race two tasks in the same process and two differently spelled roots of the same site directory on the same revision and assert exactly one success and one typed conflict.

**Acceptance Scenarios**:

1. **Given** an exclusive site lock held by a competing process, **When** `SaveAsync` is called for that site, **Then** it waits without writing `map.json` and succeeds after the lock is released.
2. **Given** two stores constructed with differently spelled but equivalent roots of the same site directory (trailing separator, letter case), **When** two tasks save the same revision concurrently, **Then** exactly one returns the saved map and the other throws `FactoryMapRevisionConflictException` naming the expected revision 1 and actual revision 2.
3. **Given** a stored map at revision 2 and a save that expects revision 1, **When** the save runs, **Then** it throws `FactoryMapRevisionConflictException(1, 2)` and `map.json` bytes are unchanged.
4. **Given** a site directory that does not exist yet and an expected revision other than 0, **When** the save runs, **Then** it throws `FactoryMapRevisionConflictException(expected, 0)` without creating a map.

### User Story 2 - The previous map survives replacement and the backup is never removed before success (Priority: P1)

Replacing an existing `map.json` passes a unique rollback path `.map.<guid>.rollback` to `File.Replace` instead of the canonical backup. On success the rollback copy holds the previous map and is promoted to `map.previous.json` with an overwrite move, so the earlier backup is only replaced after the new map is already in place. On a replacement failure the prior `map.json` and the valid `map.previous.json` both survive, and the rollback copy is not deleted when it exists.

**Why this priority**: the previous backup was removed before replacement, so a failed replace left no valid backup.

**Independent Test**: save revision 1, save revision 2 so `map.previous.json` holds revision 1, then hold `map.json` open so the replacement is rejected and assert `map.json` still holds revision 2 bytes, `map.previous.json` still parses as valid revision 1, no owned temp file remains and a later save succeeds.

**Acceptance Scenarios**:

1. **Given** a map at revision 1, **When** revision 2 is saved, **Then** `map.json` holds revision 2 and `map.previous.json` holds revision 1.
2. **Given** a map at revision 2 with backup revision 1, **When** the replacement fails because `map.json` cannot be replaced, **Then** `map.json` bytes still equal revision 2 and `map.previous.json` still deserializes as valid revision 1.
3. **Given** a failed replacement, **When** the blocking handle is released and the save is retried, **Then** the retry succeeds with revision 3 and `map.previous.json` holds revision 2, proving the site lock was released.
4. **Given** a first save with no existing map, **When** it succeeds, **Then** `map.json` is written and no backup exists.

### User Story 3 - Competing processes and same-process tasks each see exactly one winner, and only owned temp files are cleaned (Priority: P1)

Tests exercise the real store from a competing operating-system process (PowerShell loading the test's Core assembly and calling `SaveAsync`) as well as two tasks in the same process, using only isolated temporary roots. Each writer cleans only its own uniquely named temp and rollback files; foreign `.map.*` files that another writer might own are never deleted.

**Why this priority**: the defect was only observable under real contention, and cleanup must never remove another writer's in-flight file.

**Independent Test**: place foreign `.map.foreign.tmp` and `.map.foreign.rollback` files in the isolated site directory, run successful and failing saves, and assert the foreign files remain while no `.map.*.tmp` or `.map.*.rollback` file owned by the save remains. Start two child processes that each call `SaveAsync` on revision 1 and assert one prints `OK revision=2` and the other a `FactoryMapRevisionConflictException`.

**Acceptance Scenarios**:

1. **Given** two separate processes each saving revision 1 of the same isolated site concurrently, **When** both finish, **Then** exactly one reports success at revision 2, the other reports `FactoryMapRevisionConflictException`, the stored map is revision 2 and the backup is valid revision 1.
2. **Given** two tasks in the same process each saving revision 1 of the same site, **When** both finish, **Then** exactly one succeeds and the loser gets `FactoryMapRevisionConflictException`.
3. **Given** foreign `.map.foreign.tmp` and `.map.foreign.rollback` files in the site directory, **When** a save completes, **Then** both foreign files still exist and the save's own temp and rollback files are gone.
4. **Given** the isolated temporary root, **When** the competing-process save finishes, **Then** the site directory contains only `map.json`, `map.previous.json`, `.map.lock` and the plan file.

## Edge Cases

- The same site spelled with a trailing separator or different letter case on Windows is one canonical site: normalization trims the trailing separator and case-folds on Windows only.
- Cancellation observed before ownership is granted throws `OperationCanceledException` without touching the map or creating temp files.
- A writer waiting on a lock held by a process that exits releases the lock through the operating system; no lock file content is trusted.
- A stale `.map.lock` file on disk is harmless: ownership is the operating system's exclusive open handle, not the presence of the file.
- `File.Replace` throwing leaves the replacement and replaced files under their original names; the rollback path is kept if it exists rather than deleted.
- The candidate revision must still equal `expectedRevision + 1`; a mismatch is reported as the existing `REVISION_SEQUENCE` validation issue after the stored revision has matched.
- Existing maps with a missing or unreadable revision still raise `CURRENT_MAP_INVALID` under the lock.
- `map.previous.json` promotion overwrites the previous backup only after `File.Replace` returned successfully.

## Requirements › Functional Requirements

- **FR-001**: `SaveAsync` MUST serialize writers per canonical site: canonicalize the site directory (full path, trailing separator trimmed, case-folded on Windows), wait on an in-process gate keyed by that canonical path, and take an exclusive `FileShare.None` handle on `<siteDirectory>/.map.lock` with bounded-backoff retry until acquired or cancellation.
- **FR-002**: The stored revision MUST be re-read from `map.json` under exclusive ownership at commit; a mismatch with `expectedRevision` MUST throw `FactoryMapRevisionConflictException(expectedRevision, actualRevision)`, and a missing map with `expectedRevision != 0` MUST conflict with actual revision 0.
- **FR-003**: After the stored revision matches, the candidate revision MUST equal `expectedRevision + 1` (`REVISION_SEQUENCE`), the candidate MUST pass `FactoryMapValidator.Validate` against the site directory, and the serialized JSON MUST be written to a unique owned temp file `.map.<guid>.tmp` created with `FileMode.CreateNew` under the lock and revalidated before replacement.
- **FR-004**: Replacing an existing map MUST pass a unique rollback path `.map.<guid>.rollback` to `File.Replace(temp, map, rollback, ignoreMetadataErrors: true)` so the existing `map.previous.json` is not deleted beforehand; after a successful replacement the rollback copy MUST be promoted to `map.previous.json` by an overwrite move.
- **FR-005**: On a replacement failure the prior `map.json` MUST remain byte-identical and a valid `map.previous.json` MUST survive; the rollback copy MUST NOT be deleted in that case.
- **FR-006**: A first save with no existing map MUST move the unique temp file to `map.json` without creating a backup.
- **FR-007**: Cleanup MUST delete only the temp path and rollback path this save created; a foreign `.map.*` file in the site directory MUST never be deleted, and the site lock MUST be released on every exit including exceptions and cancellation.
- **FR-008**: Tests MUST use only isolated `TempDirectory` roots and MUST exercise a genuinely separate competing process (PowerShell loading the test's Core assembly and invoking `Service_FactoryMapStore.SaveAsync`) and two tasks in the same process.
- **FR-009**: Two writers synchronized on the same revision MUST result in exactly one success and a typed `FactoryMapRevisionConflictException` for the loser, and an injected replacement failure MUST preserve the prior map and a valid backup.
- **FR-010**: Public contracts MUST NOT change: `IFactoryMapStore` signatures, `FactoryMapRevisionConflictException` members, the map schema, the JSON output, the backup name `map.previous.json`; the scope stays in Wayfinding Core `Service_FactoryMapStore` and the Wayfinding tests.

## Key Entities

- **Service_FactoryMapStore** (existing, Core): `SaveAsync(candidate, expectedRevision, cancellationToken)` gains per-canonical-site ownership, commit-time revision re-read, unique rollback replacement and owned-file cleanup.
- **Site lock** (new, file): `<siteDirectory>/.map.lock`, opened exclusively with `FileShare.None`; presence on disk is not ownership.
- **Owned temp file** (existing pattern, hardened): `.map.<guid>.tmp`, created with `FileMode.CreateNew`, revalidated, deleted when this save still holds it.
- **Owned rollback copy** (new): `.map.<guid>.rollback`, written by `File.Replace` as the backup of the replaced map, promoted to `map.previous.json` after success.
- **FactoryMapRevisionConflictException** (existing): typed conflict carrying `ExpectedRevision` and `ActualRevision`.

## Success Criteria › Measurable Outcomes

- **SC-001**: Two writers on the same revision — two tasks in one process or two separate processes — always produce exactly one success and one `FactoryMapRevisionConflictException`.
- **SC-002**: An injected replacement failure leaves `map.json` byte-identical to the prior revision and `map.previous.json` parseable as the previous valid revision, with the lock released for a successful retry.
- **SC-003**: No save deletes a foreign `.map.*` file and every exiting save leaves no owned `.map.*.tmp` or `.map.*.rollback` file behind.
- **SC-004**: The full Wayfinding test project passes with the new concurrency tests and the solution builds with zero warnings.

## Non-goals

- Changing the map schema, `FactoryMapValidator`, `FactoryMapJson`, `Service_Route`, `Service_AssetSearch` or calibration.
- Changing the CLI commands, the WinUI view model, the TestHost or any UI behaviour.
- Adding a cross-process transaction across several sites or a distributed lock service.
- Adding a new package or external dependency.

## Rules for this change

- Core stays net10.0 and platform-neutral; the store uses only the base class library (`FileStream`, `File.Replace`, `File.Move`, `SemaphoreSlim`).
- Preserve existing public contracts and x64 mappings; no new public type or member is required.
- Keep only owned temporary and rollback files cleaned; never sweep a site directory.
- CI stays local through the repository verification script; no commit or push.

## Verification plan

1. Run the new map store concurrency tests in isolated temp roots, including the competing-process and two-task cases.
2. Run the full Wayfinding test project and the solution build.
3. Run the local verification script through the card closeout.
4. Record the evidence form results (no UI views for this card).

## Assumptions

- The store already defines the canonical backup name `map.previous.json` and the sibling temp pattern `.map.<guid>.tmp`, and the existing tests expect the backup to hold the immediately replaced revision.
- A separate process can load the test output's `MTM_WinUI3_Library.Factory_Wayfinding.Core.dll` in PowerShell 7 (`pwsh`) because the repository's local gates already run under `pwsh`; if `pwsh` is absent the concurrency test reports that prerequisite rather than passing silently.
- `File.Replace` on Windows opens the destination with delete sharing required, so holding `map.json` open without delete sharing is a deterministic replacement-failure injection.
- `File.Move(source, destination, overwrite: true)` replaces `map.previous.json` atomically within the site volume.

## Exact values to keep

- Backup file name `map.previous.json`; map file name `map.json`; temp pattern `.map.<guid>.tmp`; lock file name `.map.lock`; rollback pattern `.map.<guid>.rollback`
- Lock retry backoff starts at 10 ms and is capped at 200 ms
- Demo site `demo` from `maps/demo/map.json` (copied as `demo.json`); revisions 1, 2 and 3 in the tests
- Conflict type `FactoryMapRevisionConflictException` with `ExpectedRevision` and `ActualRevision`
- Check IDs `W04.01`, `W04.02`, `W04.03`
- Gate line `MTM-CONSTITUTION: PASS`
