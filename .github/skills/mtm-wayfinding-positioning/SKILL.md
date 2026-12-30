---
name: mtm-wayfinding-positioning
description: Implement or audit satellite-only location, Bluetooth LE beacons, QR check-in and source fallback in MTM Wayfinding.
---

# mtm-wayfinding-positioning

Locate MTM_Wayfinding_Starter at repository root, or use docs/factory-wayfinding after migration. Read Positioning.md, Verification.md in the guide directory and applicable repository instructions. Paths below are relative to the starter unless noted. Inspect the current branch and existing changes. Preserve unrelated files.

1. Start with synthetic inputs and TimeProvider. Run tests/beacons.py. Port its thresholds into configurable policy with explicit tests for stale samples and competing zones.
2. Skip Windows location entirely on unverified or absent hardware. Verify actual PositionSource.Satellite before reading coordinates. Reject every other source. Never infer receiver absence from a failed fix.
3. Validate BLE frames against configured identities before retaining RSSI. Exercise radio removal, late callbacks, foreground consent, pinned-source loss and restart. Keep manual check-in independent.
4. Run scripts/guard.py against repository root. Review active layers, manifest, logging and SDK behavior separately. Report simulator evidence and hardware evidence under distinct headings.

Return changed paths, acceptance IDs, commands with observed outcomes, remaining blockers and the next incomplete check. Do not publish, push or enable live tracking as part of this skill.
