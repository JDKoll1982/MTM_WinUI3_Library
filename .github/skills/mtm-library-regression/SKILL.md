---
name: mtm-library-regression
description: Check cross-library solution, dependency, documentation, skill and build regressions after MTM repository restructuring.
---

# mtm-library-regression

Work from the MTM_WinUI3_Library root. Read docs/factory-wayfinding/README.md and the applicable files in .github/instructions. Inspect branch, installed revision and local edits first. Honor a review-only request by reporting changes without editing. For implementation, isolate the smallest reproducible change.

1. Inventory the existing combined solution, both host guides, paths in TestSupport, SourceBoundaryTests, workflows, project content links and external host ProjectReference consumers. Record baseline build results before moves.
2. Run python -B eng/check-layout.py . from repository root. Keep current folder paths stable unless dependent consumers are migrated. Reject changes that introduce cross-library coupling or force both UI minimums to match.
3. Compare root instructions with actual APIs and staged guides. Validate skill references and publisher payload separately. Execute dry runs in temporary clones without access to real consumers.
4. Run both library gates including CLI fixtures and the full x64 solution build. Inspect changes to package output and public signatures, and document compatibility and rollback.

## Verification

Run the staged script on Windows from the repository root.

```powershell
./eng/verify-libraries.ps1 -Library Both
```

Return affected paths, regression case, command results, evidence that remains unavailable, public behavior change and rollback. Do not include private images, keys, logs, paths or coordinates. Keep publishing and remote changes separate.
