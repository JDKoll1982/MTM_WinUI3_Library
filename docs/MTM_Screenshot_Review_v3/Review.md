# Review findings • 30 December 2026

## Why this window

The pushed library contains the review service, editor, sidecar and retry controls. The most consequential remaining issues occur when an author opens existing evidence or edits several frames. The source references below point to the pre-patch library revision in README.md. No GitHub Actions runs were returned for either reviewed commit. Build status remains unverified.

| Receiving tutorial | Raw PNGs | Annotated PNGs |
|---|---:|---:|
| Add New Non-Inventoried Part | 7 | 7 |
| Create Non-Inventoried Labels by Item Search | 19 | 0 |
| Receiving By Receiver | 5 | 0 |
| Total | 31 | 7 |

The 24 raw captures without matching annotations make preview identity especially important. The example figure in the demo is a separate design proof. No additional Receiving images were committed or exported.

## Findings and changes

| Priority | Source and observed behavior | Proposed change |
|---|---|---|
| High | Core/Services/Service_WorkflowScreenshotReview.Load invokes ReconcileRawFilesInDirectory. Workspace lines 103–172 remove temporary files and move PNGs absent from the manifest. Without a manifest, the listed set is empty. | Remove cleanup from the review load path. Retain unlisted PNGs with a warning. Follow manifest step order, then file names for extras. Keep explicit recovery separate. |
| High | ViewModels/ViewModel_WorkflowScreenshots_Review.LoadPreview substitutes RawPath when RenderedPath is blank. The mode label still says Rendered. | Open in Annotated mode. Display an empty state if absent and require Original for raw pixels. Return to Annotated on frame changes. Show a decode error and disallow non-leaf output names. |
| High | Service_WorkflowScreenshotReview.Load uses the first saved choice with a matching hash. Identical PNGs can share one mutable decision. This is a regression scenario, not a claim of duplicate files in Receiving. | Consume each choice once. Prefer matching filename and hash, allow a single remaining candidate whose old name is gone. Keep separate decisions after save. |
| High | Window_WorkflowScreenshots_Review directly closes. No warning protects unsaved editorial work. | Track edits across frame navigation. Prompt on Close or native window close with save, discard and keep editing. A failed save keeps the editor open. |
| Medium | UpdateSummary reads issues calculated at load. The list uses one-time bindings for decision and visible state. | Evaluate checks in memory after edits. Notify row bindings, preserve global issues and refresh the selected image's accessibility name. Missing alt text and explicit flags block. Missing privacy notes, annotation files and decisions warn. |
| Medium | Narrow layout assigns the editor an Auto row and uses fixed horizontal button groups. | Split constrained space between preview and scrollable editor below 900 logical pixels. Stack footer groups below 510. Separate the preview source label from the scrollable toolbar. |

## Boundaries

Draft saving retains schema version 1 and the existing atomic sidecar writer. Warnings are editorial prompts. They do not certify a file is safe or enforce an export policy. Review still needs manual inspection for private information. A same-named annotated PNG may be outdated. Reopen after rendering externally because live evaluation uses the disk snapshot from opening. Review does not recover files already moved to raw/unmatched. Inspect any such files separately before restoration. Multiple editors saving the same sidecar still require coordination. For a future revision, prioritize render provenance and concurrent save detection.

## Acceptance on Windows

Use disposable copies of the three folders and a synthetic sample. Keep the original checkout data unchanged.

- [ ] Run Checks/Verify-Windows.ps1. Expect 13 review facts, including seven new regression tests. Inspect the full suite results.
- [ ] In Receiving, open an existing workflow using Open previous run. Verify all seven annotated frames in the part example. In By Receiver confirm the preview starts empty, Original shows the source warning, and Next returns to Annotated. Test a corrupt PNG separately.
- [ ] Compare raw folder names and SHA-256 values before and after opening a copy without a manifest. Repeat with one unlisted PNG and a temporary file. Nothing should move, disappear or appear in the raw tree.
- [ ] Duplicate pixels across two manifest entries. Save different choices and reopen. Confirm both persist. Change alt text, selection, privacy, flag and decision without saving. Check counts immediately. Confirm that missing completion still warns.
- [ ] Edit multiple frames. Exercise Close, Alt+F4 and the title-bar X. Check Keep editing, Discard and Save. Use a read-only test location to confirm save failure stays visible. Verify a saved draft reopens.
- [ ] Inspect at 480, 850 and 1200 logical pixels, 100%, 150% and 200% scaling, light and dark themes. Check keyboard reachability, actual-size scrolling, fit mode, long labels and Narrator output.

## Package verification performed

Checked fresh branch heads and the Receiving file inventory. Parsed XAML, checked 26 binding names and eight click handlers, applied and reversed the patch in a temporary tree and compared all six files. Checked that the optional v2 patch applies independently. The Node demo test uses a small simulated DOM and exercises state transitions. It does not validate browser layout. Windows, the .NET SDK and PowerShell were unavailable here. The C# tests, native compilation and UI checklist are pending.
