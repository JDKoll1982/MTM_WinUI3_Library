# MTM Workflow Screenshots | Engineering review

30 December 2026 · Source inspection and image review

[Receiving · Module_Receiving-MultiFix-Branch](https://github.com/JDKoll1982/MTM_Receiving_Application/tree/3ff29138d4664035e253811b1527cdbd2820962a) · [Library · main](https://github.com/JDKoll1982/MTM_WinUI3_Library/tree/1eb8376260660cbe2e949257a429f0cd629fdafc)

Start with privacy and final-frame reliability. A visually polished guide can still expose data through an inset or imply a transaction finished when it did not. The actions below are proposed changes. The package leaves both products unchanged.

## What runs today

| Boundary | Evidence and behavior |
|---|---|
| Host setup | MTM_Receiving_Application.csproj:406 references the sibling WinUI project. Infrastructure/DependencyInjection/CoreServiceExtensions.cs:114 sets MTM Receiving Application. ServiceCollectionExtensions.cs registers shared capture, session, settings and observation services with transient settings and initialize views. |
| Shell | MainWindow.xaml:355 hosts the title button. MainWindow.xaml.cs:159–163 connects the optional service to the main window. Module_Settings.Core/Views/View_Settings_CoreNavigationHub.xaml.cs:261 opens the library settings view. View_Settings_CoreWindow.xaml.cs:434 supplies header text. |
| Context | MainWindow.Search.cs:1342,1368 reports documentation and route navigation. MainWindow.xaml.cs:563,1321,1340,1346,2037 handles Receiving, settings and PageNavigation dispatch. A navigation signal alone supplies context for naming. |
| Business steps | Module_Receiving/ViewModels/ViewModel_Receiving_Workflow.cs:756–800,828–834 and Module_Dunnage/ViewModels/ViewModel_Dunnage_WorkFlowViewModel.cs:429–458,470–476 submit CurrentStepTitle and a Complete flag without awaiting. Other page routes should not be assumed to provide named business steps. |
| Storage | Per-user %LOCALAPPDATA%/MTM_WinUI3_Library/Workflow_Screenshots/settings.json includes per-root detection preferences. Helper_WorkflowScreenshotRepoRoot checks override, MTM_WORKFLOW_SCREENSHOTS_REPO_ROOT, then .git ancestry from app base and working directory. Verify the displayed output, especially with multiple sibling projects. |
| Authoring | Raw PNGs are separate from CLI rendering. The net10.0 x64 CLI references Core with SkiaSharp 3.119.4. The host does not have to be running to annotate. |

### Suggestion logic

![Opening the initialize window](Design/detection.svg)

NotifyWorkflowStepAsync emits HostCall even when idle. TriggerSignalHistory keeps 32 page, title and host events. The initialize view model checks per-repo opt-in and loads workflow-triggers.json under the configured output folder. MatchRecent walks newest first. For each signal, Match scans rules in file order, ignoring invalid names and existing folders. Patterns support case-insensitive * and ?. Fallback is the first available configured workflow. If none is available or config is unreadable, use manual entry. A suggestion locks the name while enabled. The operator starts the run. Live context outranks hotkeys and UI activity. A later context signal can still change the proposal.

| Rule group in the 13-entry Receiving file | Context |
|---|---|
| Receiving By Receiver | Exact HostCall Receiving - By Receiver |
| Receiving Labels | ReceivingWorkflowView or Receiving - * |
| Non-Inventoried Labels Guided | DunnageLabelPage or six guided titles from Select Type through Complete |
| Non-Inventoried Labels Edit and Image Search | Separate exact Edit Mode and Search Parts by Image titles |
| Volvo Dunnage Requisition, Print Labels, Receiving Validator | VolvoShipmentEntry, OtherLabelsPage, ReconciliationLauncherPage |
| End of Day Reports, Extra Tools, Reprint Labels, Transaction Assistant | ReportingMainPage, ShipRecToolsPage, ReprintLabelsPage, ScannerMainPage |
| Settings | Core, Receiving, Dunnage, Reporting and Volvo settings hubs or Settings |

Reproduce with the checked-in folders and default output. Open the initialize window with detection enabled and the exact By Receiver host signal as newest matching context. Receiving By Receiver already exists. The detector skips that entry and can select Receiving Labels via the wildcard. With an empty output containing only the config, the exact rule wins. The two historical non-inventoried folder names differ from configured names. Folder presence therefore cannot establish actual tutorial coverage. The documentation route has no dedicated entry and can leave an older suggestion visible.

### Session and output

![Capture paths](Design/pipeline.svg)

Service_WorkflowScreenshots.cs:18–21,236–288,371–454,494–553,601–625 defines timing and gating. Start schedules a 600 ms initial capture. Ctrl+Shift+F9 requests a manual capture and Ctrl+Shift+F10 controls the session by default. Start and manual bypass the change threshold. Named steps cancel pending debounce, acquire the gate, settle for 350 ms and require significant change. Pointer, key, process show/name events and a 500 ms observation loop can initiate UI capture. The poll threshold of 0.2% schedules activity. The separate 700 ms debounce and 1.5% save threshold are defaults.

WindowCapture uses PrintWindow with full content then a flag-zero fallback on the host HWND. Check separate windows manually. ImageDiff samples every fourth pixel on both axes and counts a channel delta above 24. A size change scores 100%. On a 1936 × 1048 image, a changed 100 × 32 button covers about 0.16% even if every pixel changes. Manual capture is appropriate for a small checkbox or result.

Session.SaveCapture writes raw/{name}-NNN.png then appends the step and saves the manifest via a temporary JSON file and replacement. Stop records the end time. Start Over has an existing confirmation and recursively deletes the workflow directory. A CLI spec lives beside the manifest. CliApplication supports list, scaffold-spec, validate and render, with named spec then annotations.json fallback. Service_WorkflowScreenshotAnnotationRenderer applies crop and title offset, then masks, highlights, zooms, arrows, badges, captions and final title. The existing capture manifest includes a local path. Do not distribute it with public images.

## Evidence from docs/Tutorial Screenshots

| Folder | Observed captures | Editorial recommendation |
|---|---|---|
| Add New Non-Inventoried Part | 7 raw, 7 annotated, one existing spec. Start then six UI changes. | 001 opens setup. 002 has five callouts in the old spec. Split ID and location tasks. Check 003–004 as alternative Waitlist states, 005–006 as detail/review screens and 007 for the resulting selection. Reconcile “four short steps” with “Step 1 of 3” in the app before promising a count. |
| Create Non-Inventoried Labels by Item Search | 19 raw. The named steps include Search Parts by Image and Complete. | Keep the decision at 002. Curate 003–011 by visible search state, 012 for selection, 013–016 for load changes, 017–018 for details and review, 019 for save confirmation. Do not teach every keystroke or equate queued with printed. |
| Receiving By Receiver | 5 raw. Session start, load entry, screen change, weight and quantity, then load entry again. | 001 contains a list needing privacy review. 002 and 003 distinguish label count and optional location. 004 shows whole-number quantities. Mark 005 as a return. Capture the rest before claiming success. |

## Implementation order and completion tests

### 1 · Protect exported content

- [ ] Core renderer, lines 164–179 and 306–353. Zoom reads sourceImage after redactions have been painted. The spec guide's destination-mask advice is unsafe with this order. In the first patch reject source or destination overlap with any mask before drawing. Update docs and CLI diagnostics together. Then use an opaque sanitized intermediate for insets and retain a final solid-mask pass. Preserve raw files.
- [ ] Test with a distinctive synthetic checkerboard under a solid mask, a partially overlapping zoom, fractional boundaries and a cropped title offset. Require a hard error before output or prove the protected pixels cannot appear anywhere. Test a clean inset too.
- [ ] Share a preflight routine between CliApplication.Validate (107–200) and RenderImage (123–154). Check decoded bounds, case-insensitive output uniqueness, positive rounded size, badge and caption extents, zoom targets and unknown schema versions. Resolve all outputs before writing. Render to staging and promote only after the full batch succeeds. Test a bad last image and unchanged existing outputs.

### 2 · Preserve capture evidence

- [ ] In NotifyWorkflowStepAsync the final capture result is ignored before StopSessionAsync. Record saved, below threshold, unavailable and failed separately. Allow a final semantic step to bypass the threshold. Show Retry or Finish incomplete if it fails. Keep EndedAtUtc separate from workflow completion. Test identical frames, minimized host, disk failure and cancellation.
- [ ] Carry the session generation across the gate, settle, capture, write and stop. A delayed Complete from run A must never save to or close run B after a quick restart. Test with a controllable capture task and clock. Confirm the first step during the initial delay cannot silently reorder evidence.
- [ ] Save PNGs via temporary files and reconcile unmatched files on next open. Offer a new take with a fresh normalized name before destructive restart. Keep the current confirmation. Verify an interrupted write, a name collision and a canceled restart leave original bytes unchanged.

### 3 · Explain suggestions and review frames

- [ ] Return a match explanation from TriggerDetector with origin, pattern, skipped names and fallback reason. Keep existing matching by default. Offer a new take for an occupied exact match and label a wildcard alternative. Add optional stable workflow IDs and historical aliases separate from display names. Replay the folder scenarios above and test recent unrelated navigation. Cache config by root, output path and modification stamp with explicit refresh.
- [ ] Implement Design/01-capture.png in Window_WorkflowScreenshots_Initialize and its view model. Use a labeled TextBox, InfoBar and expandable match summary. Keep selection stable while the operator edits. Disable Start until a valid unused name and root exist.
- [ ] Implement Design/02-review.png and 03-selection.png as a separate review surface backed by Core. Use a Grid, ScrollViewer, Image and ListView with keyboard selection. Keep editorial choices in a sidecar keyed by source hash. Offer actual size, fit, original and rendered views. Never place private raw content in the export. Add alt text and blocking issues to the review sidecar. Expose missing completion as a warning for excerpts and block a full-workflow claim until resolved.
- [ ] At 100%, 125%, 150% and 200% scaling check focus order, high contrast, Narrator labels, resizable layouts and keyboard-only operation. Stack the detail pane below the preview at narrow widths. Verify the selected frame remains visible after resize.

### 4 · Release to consumers

![Proposed distribution](Design/release.svg)

- [ ] Run the library x64 test project on Windows with .NET 10, build the Receiving branch against that checkout, exercise a test-data session, validate and render all four sample specs to isolated directories. Compare at native and delivery sizes. Keep schema 1 fixtures in regression tests.
- [ ] Update only the generic payload, test the distribution script, review a dry run for each authorized clone and publish separate review branches. Retain Receiving-specific evidence only in its companion. Use the publisher's rollback procedure if a consumer fails acceptance.

## Verification boundary

Reviewed both pinned source trees and the three sets of raw images. Geometry and source hashes were checked against the repository. The figures use a separate canvas renderer for visual proofs. The WinUI application, .NET CLI and upstream test suite were not executed in this environment. The proposed runtime fixes require implementation and Windows validation.
