# Tasks: Repository maintenance foundation

- [x] T001 A02.01 Preview stage.py and check patches; compare existing .github items
- [x] T002 A02.02 Stage the 16 additive payload files and verify paths/casing
- [x] T003 A02.03 Apply patches 06 and 07; verify library skills describe installed API
- [x] T004 A02.04 Make eng/wayfinding/guard.py the active CI path and run eng/check-layout.py .
- [x] T005 Run build, both test projects and Spec Kit setup verification

## R02 - Independent screenshot CI

- [x] T006 R02.01 Stage the Workflow Screenshots workflow and verification script; add combined shared-infrastructure build job (depends on T002)
- [x] T007 R02.02 Add shared path CI coverage, verify setup on wiring changes and exclude scratch captures (depends on T006)
- [x] T008 R02.03 Validate both workflow definitions and local verification commands; record remote CI as pending with no push (depends on T007)

## R04 - Consolidate demo map

- [x] T009 R04.01 Apply patch 05, verify clean output demo.json matches maps/demo/map.json and remove the duplicate fixture (depends on T002)
- [x] T010 R04.02 Review patch 05 output name and both consuming projects resolving the canonical fixture (depends on T009)
- [x] T011 R04.03 Verify clean test build loads map and floor and a disposable mutation reaches both hosts; restore fixture (depends on T010)
