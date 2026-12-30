---
name: mtm-screenshot-capture
description: Maintain MTM Windows screenshot capture, popup composition, hotkeys, recording privacy and generation boundaries.
---

# mtm-screenshot-capture

Work from the MTM_WinUI3_Library root. Read docs/workflow-screenshots/README.md and the applicable files in .github/instructions. Inspect branch, installed revision and local edits first. Honor a review-only request by reporting changes without editing. For implementation, isolate the smallest reproducible change.

1. Trace Attach, StartSession, capture gate, per-window polling, observer callbacks and Stop in the service. Identify which work runs on the UI thread. Check event unsubscription and generation at every awaited boundary.
2. Use a fictional host and disposable destination. Reproduce the reported failure with one primary window, one secondary window and a flyout. Add a Core test using fake time or the existing window tracker as appropriate.
3. Retain automatic UI-change capture separately from explicit naming. Validate five matching frames, timeout and cancellation. Keep semantic events, redacted fields, control IDs and sanitized host events. Exclude arbitrary typed content. Exercise input with a synthetic marker and inspect output locally for absence.
4. Delay a capture across Stop and a new Start. Verify no old frame, duplicate final step or stale status. Check manual capture, hotkey collision, settings persistence, popup border and internal-window exclusion.

## Verification

Run the staged script on Windows from the repository root.

```powershell
./eng/verify-libraries.ps1 -Library Screenshots
```

Return affected paths, regression case, command results, evidence that remains unavailable, public behavior change and rollback. Do not include private images, keys, logs, paths or coordinates. Keep publishing and remote changes separate.
