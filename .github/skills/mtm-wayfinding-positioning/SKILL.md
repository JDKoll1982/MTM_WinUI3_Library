---
name: mtm-wayfinding-positioning
description: Implement or audit satellite-only location, Bluetooth LE beacons, QR check-in and source fallback in MTM Wayfinding.
---

# mtm-wayfinding-positioning

Read docs/factory-wayfinding/README.md and the applicable instructions under .github/instructions.
For historical requirements see docs/MTM_Wayfinding_Starter/docs. Treat current production projects,
the actual host and their tests as implementation evidence. Run commands from the repository root.
Preserve existing user work. Keep process-local position out of saved maps and capture evidence.

1. Start with synthetic inputs and TimeProvider. Run docs/MTM_Wayfinding_Starter/tests/beacons.py. Port its thresholds into configurable policy with explicit tests for stale samples and competing zones.
2. Skip Windows location entirely on unverified or absent hardware. Verify actual PositionSource.Satellite before reading coordinates. Reject every other source. Never infer receiver absence from a failed fix.
3. Validate BLE frames against configured identities before retaining RSSI. Exercise radio removal, late callbacks, foreground consent, pinned-source loss and restart. Keep manual check-in independent.
4. Run eng/wayfinding/guard.py against repository root. Review active layers, manifest, logging and SDK behavior separately. Report simulator evidence and hardware evidence under distinct headings.

Return changed paths, acceptance IDs, commands with observed outcomes, remaining blockers and the next incomplete check. Do not publish, push or enable live tracking as part of this skill.
