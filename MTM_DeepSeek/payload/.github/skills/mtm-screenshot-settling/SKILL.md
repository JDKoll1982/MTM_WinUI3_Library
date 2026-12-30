---
name: mtm-screenshot-settling
description: Test automatic screenshot stabilization and popup edge fidelity.
---

Read docs/workflow-screenshots/README.md and the current change specification. Check the installed revision before editing. Work from repository root.

1. Drive per-window sequences with a fake clock. Verify equality at 0.05 percent and both bounds.
2. Check last-frame-only promotion, existing minimum change logic and cancellation before save.
3. Inspect synthetic corner and interior colors in light and dark themes with negative screen origins and mixed DPI.

Run ./eng/verify-libraries.ps1 -Library Screenshots. Report exact tests and remaining Windows gaps. Do not publish or collect real employee data.
