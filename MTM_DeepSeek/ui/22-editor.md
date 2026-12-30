# 22 · Floor editor

![Floor editor](22-editor.png)

**Owner** — Views/View_FactoryMapEditor.xaml (new). [Card W07](../tasks/W07.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Compose a CommandBar, floor map, draft overlays, a layer inspector and a validation list. Include import, scale, place, connect, bind, undo, redo, validate and save. Use overflow for secondary commands.
2. **Wire** — Use ViewModel_FactoryMapEditor with isolated revision, selection ID, undo stack, validation issues and commands. Draw only on the draft. Keep saving in the map store.
3. **Verify** — Use a keyboard equivalent for every pointer operation. Selecting an error focuses the object. On conflict preserve draft and offer reload or comparison.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
