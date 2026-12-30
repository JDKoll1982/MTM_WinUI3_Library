---
name: mtm-screenshot-workflow-management
description: Maintain atomic screenshot workflow management, sidecar references and screenshot resume.
---

Read docs/workflow-screenshots/README.md and the current change specification. Check the installed revision before editing. Work from repository root.

1. Build a synthetic three-frame run with two byte-identical images. Capture names and content hashes.
2. Preflight ownership, mode, active-session lock, name conflicts and path containment. Test rollback at each move.
3. Test both entry points, inline error recovery, screenshot resume and video restrictions. Never edit actual sessions.

Run ./eng/verify-libraries.ps1 -Library Screenshots. Report exact tests and remaining Windows gaps. Do not publish or collect real employee data.
