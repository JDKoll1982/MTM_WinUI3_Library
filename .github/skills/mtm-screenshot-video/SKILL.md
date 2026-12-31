---
name: mtm-screenshot-video
description: Implement and verify silent Windows Media Foundation tutorial video for the MTM host.
---

Read docs/workflow-screenshots/README.md and the current change specification. Check the installed revision before editing. Work from repository root.

1. Use synthetic host windows only. Test armed, waiting for first host action, recording, paused and finalizing states.
2. Verify owner and popup selection, track active elapsed time, use bounded queues and handle finalization exactly once.
3. Inspect actual MP4 stream metadata and timestamps. Test failure, no audio, no frame folders and screenshot-only review gates.

Run ./eng/verify-libraries.ps1 -Library Screenshots. Report exact tests and remaining Windows gaps. Do not publish or collect real employee data.
