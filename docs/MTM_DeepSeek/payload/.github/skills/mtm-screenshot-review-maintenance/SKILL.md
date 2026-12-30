---
name: mtm-screenshot-review-maintenance
description: Modify MTM screenshot annotation, review, manifest and CLI implementation while preserving raw evidence and compatibility.
---

# mtm-screenshot-review-maintenance

Work from the MTM_WinUI3_Library root. Read docs/workflow-screenshots/README.md and the applicable files in .github/instructions. Inspect branch, installed revision and local edits first. Honor a review-only request by reporting changes without editing. For implementation, isolate the smallest reproducible change.

1. Read docs/annotation-spec.md, the review service, review view model, CLI application and publisher payload. Identify which schema versions and host consumers are affected.
2. Construct a temporary run with duplicate pixel content, renamed source, one changed source, missing rendered output and incomplete final step. Snapshot raw file hashes before review.
3. Test the specific behavior before changing it. Preserve one-use decision matching, annotations-first preview and a separate explicit recovery path. Keep draft warnings separate from release blockers.
4. Compare raw hashes and paths after save, cancel, failed image decode and reopen. Verify annotation fixtures. Reconcile both consumer skills under the publisher payload. Do not publish as part of library maintenance.

## Verification

Run the staged script on Windows from the repository root.

```powershell
./eng/verify-libraries.ps1 -Library Screenshots
```

Return affected paths, regression case, command results, evidence that remains unavailable, public behavior change and rollback. Do not include private images, keys, logs, paths or coordinates. Keep publishing and remote changes separate.
