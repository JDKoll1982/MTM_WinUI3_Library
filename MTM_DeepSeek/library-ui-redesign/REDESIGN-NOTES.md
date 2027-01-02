# Library UI redesign package — notes

Prepared 2026-12-31 at John's request after he reviewed the current build of the
"Manage workflows" window and rejected its look. Source: `JDKoll1982/MTM_WinUI3_Library`
@ `74149768`, `MTM_DeepSeek/ui/` (28 mockups + specs), card state from
`MTM_DeepSeek/.run/*.json` and `MTM_DeepSeek/workflow.json` at the same commit.

Every redesign keeps the same function, controls and data as its spec
(`MTM_DeepSeek/ui/<name>.md`). Only the visual design changes.

## Design language (all redesigns)

- Clean WinUI 3 Fluent, light theme; deep navy title bar; very light blue-grey page
  background; content in white rounded cards with subtle borders/shadows.
- Teal is the single primary-action colour. One primary action per surface,
  right-aligned in a footer row separated by a divider line — never a scattered row
  of equal grey buttons.
- Status is a coloured pill badge (green Completed, amber Incomplete, red for
  errors/issues), never faint grey text alone.
- Generous spacing (24px page padding, 16/12/8 rhythm), page titles ~28pt semibold
  navy, body text 14–15px, small-caps teal section labels.
- List rows are tall, with an icon, bold name, legible secondary line; the selected
  row is pale teal with a teal left accent bar.
- Detail panes are organised into labelled sections with aligned label/value rows.
- Dialogs are centred over the dimmed owner window, one primary action, destructive
  actions filled dark red with Cancel as the safe default.
- Plain-English labels throughout.

## Which mockups were redesigned, and why (implemented vs remaining)

Evidence: checked-in `.run/<card>.json` status at `74149768` — 23 cards verified,
C08 open, 27 cards with no run file (open). Live flow status on John's PC
(2026-12-31) agreed: verified 23, open 28, C08 in progress. Mockup→card mapping is
from each spec's card link cross-checked against `workflow.json` `views`.

**Redesigned — 21 (in this package):**

| Mockup | Owning card(s) | State |
|---|---|---|
| 04-manager | C08 (also C06/C07 views) | C08 OPEN — in progress; this is the screen John rejected |
| 05-steps | C03 logic verified; surface is a C08 window detail state | Remaining as a surface |
| 06-review | S06, S08, S09 | All open |
| 07-transport | F04 | Open |
| 09-rename | C02 logic verified; dialog hosted in the C08 window | Remaining as a surface |
| 10-details | C05 logic verified; dialog hosted in the C08 window | Remaining as a surface |
| 11-delete | C04 logic verified; dialog hosted in the C08 window | Remaining as a surface |
| 13-unsaved | S06 | Open |
| 14-delete-step | C03 logic verified; dialog belongs to the C08 steps editor | Remaining as a surface |
| 15-error | F04 | Open |
| 16-armed | F01 verified (video state); F04 (transport/finalize) open | Remaining as a surface |
| 18-directory | W03 | Open |
| 19-details | W03 | Open |
| 20-checkpoint | W03 | Open |
| 21-route | W03 (also W10) | Open |
| 22-editor | W07 | Open |
| 23-wayfinding-host | H05 (also W06) | Open |
| 24-beacon | W02 (also W05, W06) | Open |
| 25-author | W07 | Open |
| 26-live-screenshots | E02 | Open |
| 27-paused | F04 | Open |

**Not redesigned — 7 (owning build card verified, surface already built):**
01-initialize (B02/B03 verified), 02-settings (B02/B03 verified),
03-toolbar-menu (C07 verified), 08-test-host (A03/D02 verified),
12-overwrite (C04 verified), 17-retry (B03 verified), 28-popup (E03 verified).

Confidence: high for the card states (two independent sources agree) and for the
04-manager/C08 assignment. Medium for the five "logic verified, surface remaining"
dialogs/editors (05, 09, 10, 11, 14) and 16-armed — their behaviour is verified, but
the visible surface is built/hosted by an open card, so they were redesigned anyway;
a redesign for an already-built surface still serves the fix prompt. H01/H02/H05
acceptance cards reference many views but build nothing themselves and were not
treated as owners.

## Per-mockup notes

- **04-manager**: Wrong before: Flat, cramped list with status buried in text and detail actions scattered, so scanning workflows and file health was slow. / Redesign: Two white cards on light blue-grey — searchable list with icon rows and green/amber status pills left, detail, manifest/sidecar checklist and notes right, with Delete isolated left and Resume capture as the teal primary in a divided footer.
- **05-steps**: Wrong before: Steps read as a dense undifferentiated list, with no clear selection, column structure, or save reassurance. / Redesign: Proper STEP / FILE / NAME / TRIGGER / TIME table, selected step highlighted pale teal with accent bar, plain note that originals are never re-saved, focused step-name editor, and Cancel / Save changes pinned in the footer.
- **06-review**: Wrong before: Preview, frame navigation, and review fields competed in one cramped, hard-to-scan layout; issues were easy to miss. / Redesign: Large annotated preview with orange callout and frame chips on the left, dedicated REVIEW CHECKS card on the right with a red "1 issue" pill, labeled fields, and a clear Close / Save draft footer.
- **07-transport**: Wrong before: Recording state and controls were easy to miss and hard to read at a glance. / Redesign: Transport moves into the title bar as one navy pill with a pulsing red dot, bold elapsed time, and large labelled Play/Pause/Stop targets.
- **09-rename**: Wrong before: Rename was a bare inline field with no explanation of what else changes or that names must be unique. / Redesign: Focused centered modal over a dimmed Manage window, name pre-selected for instant typing, helper text explaining folder, screenshots and manifest rename together, and Cancel / teal Rename in a divided dialog footer.
- **10-details**: Wrong before: Name, notes and status were edited in separate places, and read-only mode/steps info looked editable. / Redesign: One centered Edit details modal grouping Display name, multiline Notes and Status dropdown, with Mode/steps shown as a clearly read-only info line, and Cancel / teal Save changes in a divided footer.
- **11-delete**: Wrong before: Destructive delete was easy to hit by accident, with the target and consequences unclear. / Redesign: Centered modal names "Broken flow" and its full path, states plainly that deletion is permanent and cannot be undone, and isolates the dark-red "Delete workflow" button behind a divider with Cancel as the safe default.
- **13-unsaved**: Wrong before: Closing with unsaved work risked silently losing review changes, with no clear save/discard choice. / Redesign: Three-way modal spells out the options in plain English — Keep editing, Discard changes, or teal "Save draft" as the primary action at the far right.
- **14-delete-step**: Wrong before: Removing a step gave no sense of what would happen to the other steps or to files on disk. / Redesign: Dialog identifies "Step 03 · Choose label format", explains renumbering and that nothing changes on disk until save, and pairs Cancel with a clearly destructive red "Remove step".
- **15-error**: Wrong before: A failed recording left users unsure what was saved or what to do next. / Redesign: A red InfoBar states plainly that no video was saved, an outcome card explains the encoder failure and Incomplete status, and Try again is the clear primary action.
- **16-armed**: Wrong before: "Armed" was jargon with no explanation of when recording actually starts. / Redesign: The card says in plain English that the first click or keypress starts the video, shows an amber waiting status, and lists what still works while armed beside Capture Now / Stop.
- **18-directory**: Wrong before: Search and results competed with the map, with no clear selection state. / Redesign: One prominent search bar up top, map and results as equal white cards side by side. First result is pre-selected in pale teal so the map pin and list stay in sync, with distance right-aligned for fast scanning.
- **19-details**: Wrong before: Asset details were scattered, with distance and next action easy to miss. / Redesign: A single detail pane with a teal RACK label and oversized D-01 heading, location and ERP item as neat lines, and walk distance/time in a highlighted callout. "Show on map" stays secondary and "Take me there" is the one filled teal action.
- **20-checkpoint**: Wrong before: Setting your position felt like a form, with no guidance on the three ways to do it. / Redesign: Plain-English "Where are you?" heading explains pick, scan, or type in one sentence. Checkpoint rows act as large radio choices with the selected one in pale teal, the code box mirrors the selection, and "Use this checkpoint" is the clear footer action.
- **21-route**: Wrong before: The route was just a line on the map, with no steps, totals, or way to end it. / Redesign: Bold teal route line plus layer chips (Route / Assets / Labels) on the map, and a steps card with total distance and time up top. Each step is numbered with its own distance, and "End route" sits alone, outlined, in the footer.
- **22-editor**: Wrong before: Editor tools, layers and validation competed in one cramped, flat workspace, with problems easy to miss. / Redesign: A clear command bar sits over a large canvas, while layers and colour-coded validation pills sit in a calm right inspector. Selected objects, routes and the unsaved-draft state are visible at a glance.
- **23-wayfinding-host**: Wrong before: The test host looked like part of the product and its edges, start point and status were scattered. / Redesign: An unmissable amber TEST HOST banner separates it from the shipped app, with start, reload and status in one controls row. Edges become a readable left list beside a realistic embedded wayfinding preview.
- **24-beacon**: Wrong before: Position-source choices gave no sense of accuracy, so an estimated beacon zone could be mistaken for a confirmed fix. / Redesign: A slide-over pane over the dimmed map shows Automatic vs Manual as clear radio choices, with an amber Estimated pill for Beacon zone B-2. A plain-English explainer separates an estimated zone from a confirmed checkpoint before Done.
- **25-author**: Wrong before: Asset fields read as a long, undifferentiated property list with no clear link to the object on the plan. / Redesign: The plan stays visible beside a spacious two-column form, grouped in plain English with the selected pin confirmed on the map. Cancel and the teal Apply to draft action are fixed in the form footer.
- **26-live-screenshots**: Wrong before: Live capture status, frame count, and last frame were cramped and easy to miss, with no clear sense the session was actively recording. / Redesign: A prominent live-session card with a green Capturing badge, huge teal frame count, settling status, and a framed last-frame preview, with Capture Now / Stop front and centre.
- **27-paused**: Wrong before: A paused recording looked much like a live one, so users could think capture was still running. / Redesign: Amber pause icon and frozen "Paused 04:37" replace the red recording state, with Resume prominent and Pause visibly disabled.

## Known image artifacts (mockups only — not design intent)

- A few title bars rendered with a stray "in Segoe UI Variable" suffix (image-model
  artifact). The intended title text is just the app name.
- In 05-steps the step file names render without their ".png" extension (image-tool
  text limitation). The real UI shows full file names.
- 22-editor has a few stray "px" annotations in the inspector. Ignore them.
- Sample paths/data in the mockups are illustrative; the real windows bind real data.
