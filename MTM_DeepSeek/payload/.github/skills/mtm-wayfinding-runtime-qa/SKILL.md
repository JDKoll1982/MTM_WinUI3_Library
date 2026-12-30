---
name: mtm-wayfinding-runtime-qa
description: Exercise the current MTM Factory Wayfinding TestHost, map display, positioning boundaries, offline routing and keyboard behavior.
---

# mtm-wayfinding-runtime-qa

Work from the MTM_WinUI3_Library root. Read docs/factory-wayfinding/README.md and the applicable files in .github/instructions. Inspect branch, installed revision and local edits first. Honor a review-only request by reporting changes without editing. For implementation, isolate the smallest reproducible change.

1. Read the production page and TestHost verification runner. Distinguish programmatic node injection from a real employee check-in. Confirm the current map revision and local plan files.
2. Use only maps/demo in a scratch copy. Verify unknown start, D-01 to a12 at 100 m, closed bend–mid at 140 m, disconnected path and wrong-floor prompt. Never modify the source fixture in place.
3. Run the interactive verification separately on Windows using -InteractiveHost. Manually test 959 and 960 epx adaptive behavior, 200% text, keyboard-only navigation, high contrast, lost position and repeated navigation.
4. Use fake time for timestamp rejection and expiry. Record zero location API calls on the known absent-GNSS baseline. Keep hardware, simulated, projection and real page checks separate.

## Verification

Run the staged script on Windows from the repository root.

```powershell
./eng/verify-libraries.ps1 -Library Wayfinding
```

Return affected paths, regression case, command results, evidence that remains unavailable, public behavior change and rollback. Do not include private images, keys, logs, paths or coordinates. Keep publishing and remote changes separate.
