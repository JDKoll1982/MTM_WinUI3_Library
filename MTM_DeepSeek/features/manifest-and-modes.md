# manifest-and-modes

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are A02. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [B01 · Version manifest and paths](../tasks/B01.md)

- B01.01 Add captureMode with screenshots default, optional notes and video metadata. Write schemaVersion 2. Provide controls and MP4 paths without disturbing screenshot names.
- B01.02 Read a v1 fixture with no mode as screenshots and preserve v1 steps, ancillary metadata and annotation compatibility. Reject unsupported future versions clearly.
- B01.03 Assert exact JSON names and casing, UTC timestamps, duration units, empty video steps and no PNG folders for video. Validate impossible mixed states.
- B01.04 Make opening existing files read-only. Upgrade during an explicit write only. Test round-trip and unsupported schema diagnostics.

### [B02 · Remove repo naming logic end to end](../tasks/B02.md)

- B02.01 Trace external callers and document breaking migration first. Remove the named trigger types, services, DI, signals and interface members in the spec as one buildable slice.
- B02.02 Remove per-repo dictionaries, helpers, clone and normalization code, toggle, wildcard, match explanations, Why this name, status copy and green toolbar state. Workflow name stays editable.
- B02.03 Keep .git root resolution, overrides, UI observer, input activity, polling, tracker, four capture causes, explicit steps and hotkeys. Existing trigger configuration must receive zero reads or writes.
- B02.04 Replace obsolete detector tests with negative source checks and a settings migration test. Legacy key is tolerated, ignored and omitted on save. Preserve custom hotkeys and numeric settings. Run tools/check-removal.py .

### [B03 · Persist mode and revise initializer](../tasks/B03.md)

- B03.01 Introduce Screenshots and Video mode controls with first-run Screenshots. Remember last used mode per user after a successful session start.
- B03.02 Keep explicit naming, collision checks, Start new take, Start Over and hotkeys in both modes. Cancel must not clobber saved preferences.
- B03.03 Retain automatic UI-change settings. Explain repeating until stable. Assert default 700 ms and clamps at 100 and 5000. Preserve minimum-change value.
- B03.04 Verify no false recording indicator when idle. Add automation names and tests for mode persistence after restart and invalid stored mode fallback.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

B02 design references · [01-initialize](../ui/01-initialize.md) · [02-settings](../ui/02-settings.md) · [03-toolbar-menu](../ui/03-toolbar-menu.md)

B03 design references · [01-initialize](../ui/01-initialize.md) · [02-settings](../ui/02-settings.md) · [17-retry](../ui/17-retry.md)
