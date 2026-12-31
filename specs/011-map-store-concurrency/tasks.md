# Tasks: Map store concurrency — protect concurrent edits and backup

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads; wave headings and join lines give the dependency order.

## Phase 1: Setup

None: the Wayfinding Core, WinUI, Cli and Tests projects exist and the test project already references Core and copies `maps/demo/map.json` as `demo.json`; `pwsh` is available because the repository's local gates run under it.

## Phase 2: US1 (P1) — Per-canonical-site ownership, commit-time revision re-read, unique rollback copy and owned-only cleanup

- [x] T001 [US1] Add MapStoreConcurrencyTests for W04.01, written first and expected red: a pwsh child process holds `<site>\.map.lock` exclusively with `FileShare.None`, an in-process SaveAsync on the isolated site must still be waiting while the lock is held and must succeed after release; foreign `.map.foreign.tmp` and `.map.foreign.rollback` files placed in the site directory survive a save while the save's own temp and rollback files are gone; two stores built from differently spelled roots of the same isolated site (trailing separator, upper-case letters) racing the same revision give exactly one success and one typed FactoryMapRevisionConflictException (data-model.md Ownership state, Save state machine steps 3-5 and 12) · MTM_WinUI3_Library.Factory_Wayfinding.Tests/MapStoreConcurrencyTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T002 [US1] Harden Service_FactoryMapStore.SaveAsync: canonical site key (full path, trimmed trailing separator, upper-case on Windows) with a static SemaphoreSlim gate and AcquireSiteLockAsync taking the exclusive FileShare.None `.map.lock` handle with 10 ms doubling backoff capped at 200 ms; re-read the stored revision, check REVISION_SEQUENCE, validate, write a CreateNew write-through `.map.<guid>.tmp` and revalidate it all under that ownership; replace an existing map through the unique `.map.<guid>.rollback` backup argument and promote it to map.previous.json with an overwrite move only after success; keep the rollback on failure and delete only the temp and rollback paths this save owns (data-model.md Save state machine) · MTM_WinUI3_Library.Factory_Wayfinding.Core/Services/Service_FactoryMapStore.cs

**Checkpoint**: writers for one canonical site own it exclusively, the revision is re-read at commit, the rollback copy is kept until replacement succeeds and only owned temp files are cleaned (W04.01).

## Phase 3: US2 (P1) — Isolated temp roots, a competing process and two tasks in the same process

- [x] T003 [US2] Add isolated-root tests for W04.02 in MapStoreConcurrencyTests: two pwsh child processes each load the test output's MTM_WinUI3_Library.Factory_Wayfinding.Core.dll, deserialize their candidate JSON from the isolated TempDirectory root and call the real Service_FactoryMapStore.SaveAsync behind a go-file barrier on revision 1; exactly one prints `OK revision=2` and one reports FactoryMapRevisionConflictException, the final map is revision 2 with a valid revision 1 backup, no `.map.*.tmp` or `.map.*.rollback` file remains and the site directory holds only `map.json`, `map.previous.json`, `.map.lock` and `floor.svg`; two tasks in the same process saving the same revision give the same one-winner outcome (data-model.md Test fixtures) · MTM_WinUI3_Library.Factory_Wayfinding.Tests/MapStoreConcurrencyTests.cs

**Checkpoint**: only isolated temporary roots are used and both a competing operating-system process and two same-process tasks are proven (W04.02).

## Phase 4: US3 (P1) — Same-revision synchronisation and injected replacement failure

- [x] T004 [US3] Add tests for W04.03 in MapStoreConcurrencyTests: two synchronized writers on the same revision yield exactly one success and a FactoryMapRevisionConflictException for the loser carrying ExpectedRevision 1 and ActualRevision 2 with the stored map at revision 2; a replacement failure injected by holding `map.json` open with FileAccess.Read and FileShare.Read (delete sharing denied) makes the save throw while `map.json` bytes stay at revision 2 and `map.previous.json` still deserializes as valid revision 1, no owned temp remains, and releasing the handle lets the retry save revision 3 with backup revision 2 (data-model.md Save state machine steps 10-11) · MTM_WinUI3_Library.Factory_Wayfinding.Tests/MapStoreConcurrencyTests.cs

**Checkpoint**: synchronized writers produce one winner and a typed conflict, and an injected replacement failure preserves the prior map and a valid backup (W04.03).

## Phase 5: Polish

- [x] T005 Document the ownership protocol, the site files and their lifecycle, the conflict rules, the failure injection and what the tests prove in the feature report · specs/011-map-store-concurrency/mtm-verification.md

**⟶ Wait for Wave 1 to finish, then:**

- [x] T006 Run verify-tasks, verify.run, review.run and tdd.verify locally and record their PASS lines with observations in the report · specs/011-map-store-concurrency/mtm-verification.md

**⟶ Wait for Wave 2 to finish, then:**

- [x] T007 Validate against Success Criteria: focused map store concurrency tests, full Wayfinding test project, Release x64 solution build with zero warnings and `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Both`, then record counts and the five MCP dispositions in mtm-verification.md and mtm-mcp.json · specs/011-map-store-concurrency/mtm-verification.md, specs/011-map-store-concurrency/mtm-mcp.json

## Dependencies & Execution Order

- US1 (T001 tests then T002 store hardening) → US2 (T003 competing-process and two-task tests) → US3 (T004 synchronisation and injected failure tests) → Polish (T005 → T006 → T007).
- T001 is written against the unmodified store to capture the red failure; T003 and T004 exercise the behaviour delivered by T002 and are recorded as pass-first-run witnesses when they hold.
