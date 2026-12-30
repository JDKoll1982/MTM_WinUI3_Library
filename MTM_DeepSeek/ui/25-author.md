# 25 · Asset property editor

![Asset property editor](25-author.png)

**Owner** — Views/View_FactoryMapEditor.xaml (inspector). [Card W07](../tasks/W07.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Build a ScrollViewer with separate ID, type, name, code, zone, aisle, floor and approach controls. Add NumberBoxes for x and y and optional ERP, notes, keywords and polygon actions. The compact image groups related fields.
2. **Wire** — Validate unique ID, finite bounds, zone membership and approach. Bind to a copy. Apply changes to the draft undo stack. Separate draft updates from publishing.
3. **Verify** — Keyboard users can move a pin numerically. Test duplicate IDs and invalid coordinates. Preserve every unsaved field on an error.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
