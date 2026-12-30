# popup-alpha

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are B01 E02. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [E03 · Correct popup compositing](../tasks/E03.md)

- E03.01 Reproduce a synthetic 1380 by 725 case with x=380 through 390 opaque black border, dark 54 surface and host 43. Include pure-black interior text.
- E03.02 Use measured bounds or shape to isolate outer margin from content. Restore fractional edge coverage and source-over blend in screen coordinates. Never chroma-key all black pixels. Leave base capture unchanged.
- E03.03 Test clipping, multi-monitor negative origins, DPI transforms, z-order and several simultaneous popups. Include ComboBox, Flyout, MenuFlyout and context menus in both themes.
- E03.04 Add pixel assertions for host visibility, rounded corners and intact near-black interiors. Compare on-screen appearance in the Windows pass.

### [S07 · Cut repeated frame decode](../tasks/S07.md)

- S07.01 Profile capture, encode, comparison and commit separately. Cache bounded samples per observed and saved window. Preserve the existing 24-channel threshold and stride unless evidence supports a change.
- S07.02 Do not reuse an approximate stride-based diff for the exact settling tolerance. Compare retained buffers under repeated popup creation.
- S07.03 Replay identical, changed, tiny indicator, resized, transparent-popup and corrupted frames. Compare save choices against baseline at three display scales.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

E03 design references · [28-popup](../ui/28-popup.md)
