# Fix prompt for Copilot — read this first (John)

Before pasting: put the `mockups/` folder from this package into the repo as
`MTM_DeepSeek/ui-redesign/` (so it contains `04-manager.png`, `05-steps.png`,
`09-rename.png`, `10-details.png`, `11-delete.png`, `14-delete-step.png`, and the
rest). The prompt tells the agent to STOP if those files are missing.
Then paste everything below the line into the VS Code Agents window (library
session), DeepSeek V4.1 Flash, High effort.

---

This prompt is from Claude (Muse) at John's request. John reviewed the current
build of the C08 management window and rejected its look. Fix what was built.

## Task

Rebuild the visual design of the C08 management window (Manage workflows) and its
own dialogs/detail states to match the approved redesigns in
`MTM_DeepSeek/ui-redesign/`, with no behaviour changes.

## Context — read these first, in this order

1. `MTM_DeepSeek/00-START-HERE.md` and `MTM_DeepSeek/MCP.md` (card rules apply;
   this is C08 work only).
2. `MTM_DeepSeek/ui/BUILD.md` and `MTM_DeepSeek/ui/04-manager.md` (existing
   construction recipe and spec — still authoritative for wiring and behaviour).
3. The redesign targets: `MTM_DeepSeek/ui-redesign/04-manager.png` (the window),
   `05-steps.png` (step editor detail state), `09-rename.png`, `10-details.png`,
   `11-delete.png`, `14-delete-step.png` (its dialogs).
4. The current implementation: `Window_WorkflowScreenshots_Manage.xaml` and its
   view model/commands in the WinUI adapter. Inspect before editing; cite the
   actual files you touch.

What John saw in the current build, and what is wrong with it:

- Everything is washed-out, low-contrast grey. The navy/teal identity from the
  approved concepts is missing entirely.
- The two panes sit flat on the background with large dead space; the workflow
  list is cramped while most of the window is empty.
- Eight equal-weight grey buttons are scattered in one bottom row (Resume
  capture, Open review, Rename…, Edit steps…, Edit details…, Delete…, Open
  folder, Manage workflows…). Nothing reads as the primary action.
- Workflow status is tiny faint grey text ("Screenshots · Completed · 4 ·
  2026-12-30 08:20") instead of a readable badge.
- Detail-pane label/value rows (Manifest, Activity, Controls, Review,
  Annotation, Video) are plain text with weak alignment; "Present"/"Not present"
  carries no visual signal.
- The notes editor looks like a bare textbox with Save/Cancel floating under it.
- The selected list row is nearly indistinguishable from the others.

## Scope

MAY EDIT: the Manage window XAML and its code-behind/view-model presentation
code; the Rename, Edit details, Delete workflow and Remove step ContentDialogs
hosted by that window; the step editor detail state of that window; theme
resource usage inside those files.

DO NOT EDIT: core services, DTOs, capture/wayfinding code, any other window or
control, `MTM_DeepSeek` card/workflow files, test projects (except adding view
tests if the card already requires them), `.github/` anything.

NON-GOALS: no new features, no behaviour or command changes, no other cards, no
redesign of other surfaces in this run. Same commands, same CanExecute rules,
same AutomationIds (`Workflow.Manager.*` and existing dialog IDs), same data.

## Design requirements (from 04-manager.png — match it)

- Page background uses the existing light card-background theme resource;
  list and detail sit in white cards with the existing card border/shadow
  resources. 16 epx outer padding, 12 between groups, 8 between related
  controls (per BUILD.md).
- List rows: minimum ~56 epx tall, mode icon, name in semibold body text,
  secondary line (mode · count · last activity) in legible secondary text, and
  status as a pill badge at the right — green-tinted "Completed", amber-tinted
  "Incomplete", each with a glyph plus text (never colour alone; honour high
  contrast). Selected row: pale accent background plus a 3 epx accent left bar.
- Detail pane: small-caps accent breadcrumb (e.g. "SCREENSHOTS / COMPLETED"),
  workflow name at 24–28 pt semibold, folder path in secondary text with
  middle-elision, then labelled sections in small caps. Manifest/sidecar rows
  use an aligned two-column grid (label column fixed width, value column star,
  status column right-aligned); "Present" gets a green check glyph + text,
  "Not present" stays muted with a dash glyph.
- Workflow notes: saved notes render as readable text with a clear "Edit notes"
  command; the editing state is a bordered text box with Save (accent) and
  Cancel in a right-aligned row inside the notes section — not floating buttons.
- Footer command row for the window, separated by a top divider, exactly this
  grouping: LEFT — "Delete…" in destructive (critical) styling, never the
  default button. RIGHT — "Open review", "Edit steps…", a "More actions"
  MenuFlyout button containing "Rename…", "Edit details…", "Open folder",
  "Manage workflows…", and ONE primary action "Resume capture" using the
  existing accent button style, right-most. Disabled states follow the existing
  CanExecute rules (e.g. Resume/Open review/Edit steps disabled for video).
- No status or secondary text below 12 epx effective; body text 14. Nothing in
  the window may rely on colour alone to convey state.
- Dialogs (09/10/11/14 redesigns): centred ContentDialog on the owner window,
  divider above the footer, primary action right-most; destructive dialogs use
  the critical style for the destructive button with Cancel as the default;
  Rename pre-selects the current name and shows the "renamed together /
  must be unique" helper text; Edit details shows Mode as a read-only info
  line, visually distinct from editable fields.
- Step editor (05-steps.png): real column headers (Step / File / Name /
  Trigger / Time), the same selected-row treatment, the note "Changes apply
  when you save. Original image files are never re-saved.", step-name editor
  below the list, and a divider footer with Cancel / Save changes (accent).
- Record the design decisions (resources, pill pattern, footer grouping, row
  metrics) in the C08 feature report so later cards reuse them: the full
  redesign set for the remaining surfaces (06-review, 07-transport, 15-error,
  16-armed, 18–25 wayfinding/editor, 26-live-screenshots, 27-paused) is in
  `MTM_DeepSeek/ui-redesign/` and is applied when those cards run — not now.

## Constraints

- .NET 10, Windows App SDK 2.7.0, x64. Use existing theme resources and
  controls; no new packages or dependencies.
- x:Bind with the modes BUILD.md specifies; code-behind stays view plumbing
  only. Preserve every existing AutomationId and accessible name.
- English only in code, comments, UI text and your report.
- Local CI only via `eng/verify-ci.ps1`. Never create or trigger GitHub
  Actions.
- Do not commit or push. Leave the working tree for John's review.
- Never guess a path, type or API: inspect the repo and verify against the
  installed SDK. If something named here does not exist, stop and report the
  exact discrepancy instead of inventing it.

## Process

1. Reply first with a brief plan: files you will touch and the order (max 10
   lines). Then work.
2. Make minimal, targeted XAML/presentation edits. No unrelated refactoring,
   no formatting churn outside the files in scope.
3. Bounded persistence: keep going until the acceptance criteria pass or a
   stopping condition hits. If the same fix fails 3 times, stop and report the
   exact errors. Never retry an identical tool call more than twice.

## Acceptance criteria (all required, with evidence)

1. `pwsh -File eng/verify-ci.ps1` exits 0. Report the exit code and the build
   line (0 warnings / 0 errors) and each test project's pass counts.
2. `python -B MTM_DeepSeek/tools/flow.py lint` exits 0.
3. `python -B MTM_DeepSeek/tools/flow.py status` output included; report
   C08's state honestly — do not mark it verified unless every C08 check has
   evidence.
4. Visual check: run the TestHost, open Manage workflows with the four sample
   workflows (Add container, Broken flow, Print Single Rack Label, Receive
   material), and compare against `MTM_DeepSeek/ui-redesign/04-manager.png`
   at 100% and 150% display scale. Confirm each design requirement above,
   point by point, including: pill badges, selected-row treatment, footer
   grouping with exactly one accent primary, aligned manifest grid, notes
   section states, and the four dialogs against their redesigns. Record
   observed differences and fixes in the C08 feature report. The library
   excludes its own windows from capture — use the authorised local harness
   or manual inspection; never weaken those exclusions for evidence.

## Stopping conditions — stop and report instead of improvising

- `MTM_DeepSeek/ui-redesign/` or any redesign PNG named above is missing.
- A required type, resource or file named in the repo docs does not exist.
- A fix would change behaviour, commands, data or files outside the scope.
- The same fix fails 3 times, or a tool/schema error occurs (report the exact
  error text).

## Final report format (max ~40 lines)

Changed: <files + one line each>
Verified: <command → exit status → key output lines, including the visual
check results per requirement>
Not verified: <anything not checked, and why>
Risks: <assumptions or residual differences from the redesigns>

Non-negotiables, repeated: work only from the redesigns in
`MTM_DeepSeek/ui-redesign/` — if they are absent, stop and report, do not
improvise a design. C08 surfaces only; no behaviour changes; local CI only,
never GitHub Actions; evidence means commands with exit codes and observed
visual comparisons, not "looks good"; no commit or push.
