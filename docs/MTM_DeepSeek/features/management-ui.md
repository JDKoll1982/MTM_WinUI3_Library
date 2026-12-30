# management-ui

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are B03 C03 C04 C05 C06. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [C07 · Wire the toolbar flyout](../tasks/C07.md)

- C07.01 Keep left-click initialization. Add MenuFlyout for right-click, context key and Shift+F10 without host glue. Make it idle-only in both modes.
- C07.02 Build Existing workflows with sorted nested entries and Manage workflows. Expose Resume capture, Open review, Rename, Edit steps, Edit details, Delete and Open folder with correct mode restrictions.
- C07.03 Connect each command to the shared service. Open Explorer for a verified folder only. Disable screenshot-only commands for video. Explain empty and unavailable folders.
- C07.04 Add keyboard names, arrow handling, Enter, Escape and focus restoration. Recheck active interlock immediately before action dispatch.

### [C08 · Build management window](../tasks/C08.md)

- C08.01 Register the window as internal before display and unregister on close. Exclude it from scanning and capture. Reuse one management command layer.
- C08.02 Display all required summary fields, detail paths, file names and notes. Provide inline step and notes editing plus every applicable flyout action.
- C08.03 Disable commands throughout active sessions. Re-enable immediately on Stop. Preserve draft and selection on locked file, invalid name and existing target. Use InfoBar.
- C08.04 Use theme resources, four-epx spacing, flexible text containers, keyboard access and narrow layout. Test active state changes while the window is already open.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

C07 design references · [03-toolbar-menu](../ui/03-toolbar-menu.md) · [04-manager](../ui/04-manager.md)

C08 design references · [04-manager](../ui/04-manager.md) · [09-rename](../ui/09-rename.md) · [10-details](../ui/10-details.md) · [05-steps](../ui/05-steps.md) · [11-delete](../ui/11-delete.md)
