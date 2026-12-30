# Annotation spec (`{WorkflowName}.annotations.json`)

`workflow-shots render` reads a JSON spec and redraws each raw screenshot deterministically into
`annotated/`. All geometry is measured in **raw-image pixels** against the source PNG's top-left
corner. When a `titleBar` adds a band above the screenshot, the library offsets every annotation
automatically.

## Top level

```json
{
  "schemaVersion": 1,
  "workflow": "Receiving Guided",
  "images": [
    {
      "source": "Receiving Guided-001.png",
      "output": "Receiving Guided-001.png"
    }
  ]
}
```

| Field | Meaning |
| --- | --- |
| `source` | Raw file name inside `raw/` (required). |
| `output` | Output file name inside `annotated/` (defaults to `source`). |
| `crop` | Optional `[x, y, width, height]` crop of the raw image before annotating. |
| `titleBar` | Optional band drawn above the screenshot: `{ "text", "subtitle", "accent", "height" }`. |
| `redactions` | Mosaic / blur / solid boxes, applied first. |
| `highlights` | Rounded outline + translucent fill boxes. |
| `zooms` | Enlarged inset copied from a raw region, optional connector line and label. |
| `arrows` | Line with an arrowhead and optional label chip. |
| `callouts` | Box with a numbered badge (`number`). |
| `captions` | Text panel, anchored to a corner or placed explicitly. |

Any list may be omitted or `[]`.

## Geometry syntax

A **rect** is either `[x, y, width, height]` or `{ "x", "y", "width", "height" }`.
A **point** is either `[x, y]` or `{ "x", "y" }`.

## Annotation objects

### `titleBar`

```json
{ "text": "Step 1 - Enter the PO number", "subtitle": "Receiving Guided", "accent": "#4FA8FF", "height": 64 }
```

The band is added above the screenshot (it never covers app content). Default height is 64 px.

### `redactions[]`

```json
{ "box": [1100, 420, 320, 44], "mode": "pixelate", "blockSize": 12 }
```

`mode`: `pixelate` (default), `blur` (linear upsampled mosaic), or `solid`.
`box` is required. `blockSize` 2–64 overrides the automatic block size.

### `highlights[]`

```json
{ "box": [350, 180, 420, 48], "color": "#4FA8FF", "strokeWidth": 3, "fillOpacity": 0.14, "cornerRadius": 10 }
```

### `callouts[]`

```json
{ "box": [350, 180, 420, 48], "number": 1, "color": "#4FA8FF", "badge": [310, 190] }
```

The badge is a 30 px numbered circle. By default it sits on the left edge of the box (or inside the
top-left corner when there is less than 40 px to the left). `badge` sets the badge's top-left corner.

### `arrows[]`

```json
{ "from": [700, 260], "to": [540, 200], "label": "PO number field", "labelPosition": [650, 170] }
```

Optional fields: `color`, `strokeWidth` (4), `headLength` (16), `headWidth` (12), `label`,
`labelPosition` (label centre).

### `captions[]`

```json
{ "text": "Type the PO number, then select Lookup.", "anchor": "bottom-left" }
```

`anchor`: `bottom-left` (default), `bottom-right`, `top-left`, `top-right`.
Use `position: [x, y]` (raw pixels, top-left of the caption panel) to place it explicitly.
Optional: `color` (border/text accent), `background` (panel fill). `\n` creates multiple lines.

### `zooms[]`

```json
{ "source": [350, 180, 420, 48], "target": [1100, 260, 420, 48], "label": "PO number field", "connector": true }
```

Draws the `source` region enlarged into `target`. Optional `color`, `borderWidth` (3), `connector`
(default true), `label`. The zoom copies from an opaque, redacted intermediate image, and the
renderer rejects any zoom whose `source` or `target` overlaps a redaction mask. Move the zoom or
the mask so they do not overlap; putting a redaction over a zoom destination is not allowed because
the inset would expose masked pixels around the mask. A final mask pass is applied after every
annotation so nothing drawn over a mask can reveal it.

### `crop`

```json
"crop": [300, 120, 1500, 780]
```

Crops the output to the rectangle; all other annotations stay in raw-image coordinates and are
translated for you.

## Colours

Hex colours are `#RRGGBB`. Default palette:

| Name | Hex |
| --- | --- |
| Accent | `#4FA8FF` |
| Warning | `#FFB900` |
| Success | `#4CC38A` |
| Badge text | `#12161C` |
| Panel background | `#20252C` |
| Primary text | `#F5F7FA` |

Any omitted `color` falls back to the palette default for that annotation type.

## Rendering order

1. A sanitized intermediate is built from the raw image with all redactions applied.
2. The sanitized image (or crop) is placed under the reserved title band.
3. Highlights
4. Zooms (connector, inset sampled from the sanitized intermediate, border, label)
5. Arrows (with label chips)
6. Callouts (box, then numbered badge)
7. Captions
8. Redactions are applied a final time so annotations cannot reveal masked pixels
9. Title bar text and accent strips

Preflight validates every entry before any output is written, including decoded image bounds,
case-insensitive output uniqueness, positive rounded sizes, badge and caption extents, zoom
targets, redaction overlaps, and `schemaVersion` 1. Outputs render into temporary staging and are
promoted only after the whole batch succeeds, leaving existing files untouched on failure.

## CLI reference

```text
workflow-shots render --workflow-dir <dir> [--spec <file>] [--raw <dir>] [--annotated <dir>] [--image <source.png>]
workflow-shots validate --workflow-dir <dir> [--spec <file>] [--raw <dir>]
workflow-shots scaffold-spec --workflow-dir <dir> [--force]
workflow-shots list --workflow-dir <dir>
```

Defaults:

- `--spec`: `<workflow-dir>/<WorkflowName>.annotations.json`, then `<workflow-dir>/annotations.json`
- `--raw`: `<workflow-dir>/raw`
- `--annotated`: `<workflow-dir>/annotated`

Exit code `0` on success, `1` with a message on `stderr` when validation or rendering fails.
The workflow name is read from the folder's manifest (`<WorkflowName>.json`) when present,
otherwise from the folder name.
