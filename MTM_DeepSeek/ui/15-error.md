# 15 · Recording failure

![Recording failure](15-error.png)

**Owner** — Initialize window recording outcome (new state). [Card F04](../tasks/F04.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Render a persistent InfoBar and outcome card in the initialize window, with workflow, reason, incomplete state and recovery buttons. The illustration isolates this card.
2. **Wire** — Bind finalizer result and actual recovered path. Offer Open folder only for a valid location. If no file survived, say so explicitly.
3. **Verify** — Announce failure once. Restore normal toolbar and avoid auto-restart. Test missing encoder, no target and unwritable output.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
