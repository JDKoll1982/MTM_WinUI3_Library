# Map authoring and data rules

## Storage and coordinate convention

Use maps/<site>/map.json plus local images in the same directory. The example schema in maps/schema.json uses JSON Schema 2020-12. All IDs are stable and case-sensitive. Treat asset IDs as site-global and graph IDs as floor-local. One file contains buildings, floors, zones, aisles, assets, checkpoints and beacons. Join by IDs. Aisle membership is optional for docks and equipment. Zone assets are selectable markers for logical zones. Do not duplicate personal location in the map.

The plan origin is its northwest drawing corner. X increases right, Y increases down. Dimensions are metres. With a 1000 × 600 plan and 100 × 60 m floor, (650,60) maps to (65,6). Use (x,height−y) for a Y-up renderer and the same inverse for pointer events. Never apply a screen DPI factor twice. Image bounds stay (0,0) through (width,height). Verify all four corners under zoom. clockwiseDegrees is the heading of drawing up clockwise from true north. Keep the drawing upright by default.

Two **image scale** points determine metres per pixel from measured distance divided by drawing distance. Reject coincident points or an inconsistent aspect ratio. Scale does not establish GPS registration. Two **survey controls** each pair a local point with WGS84 latitude/longitude. Use widely separated anchors. Convert longitude deltas to approximate east metres using cos(latitude of first anchor), latitude deltas to north metres, then solve a similarity transform against (x,−y). The starter Calibration class implements this for a small site. Its fitted rotation already includes plan orientation. Check recorded orientation against it without rotating twice. Verify at independent third and fourth controls, record residuals in metres and reject a fit whose error makes aisle selection ambiguous. No controls are supplied for the imaginary floor. Keep GPS projection disabled there outside simulations.

## Editor sequence

1. **Create draft.** Choose site/building/floor, revision and a local PNG, JPEG or SVG. Copy to controlled storage with a simple filename. Verify type by decoding, bound image size, reject URLs, absolute paths, traversal, links and unexpected external references. Render untrusted SVG only with a reviewed parser configured to disallow scripts, external content, DTD and entity resolution. The Python precheck alone is insufficient.
2. **Scale.** Pick two marks or enter real dimensions. Display a scale bar, orientation and validation messages. Lock geometry after placement until a rescale preview shows effects on pins and nodes. Enter survey controls only when available.
3. **Organize.** Add zones and aisles. Place assets by drag or coordinate form. Require unique ID, type, name, code, readable location, floor, valid point and walkable approach before publish. Provide keywords, optional ERP ID, polygon and notes. Reject self-intersecting footprints. Duplicate codes need disambiguating floor and location.
4. **Connect.** Draw nodes at turns, entries and approach points. Connect only permitted pedestrian segments. The starter graph is bidirectional. Split crossings only where a person may actually turn. Check positive lengths, no self edges, no duplicate pairs, no closed-edge traversal, no shortcuts through machinery. Flag disconnected approaches from every public entrance. Review access restrictions with site staff before enabling routes.
5. **Bind.** Select a checkpoint and unique local token. Associate a beacon asset with a verified advertisement identity, zone and approved node. Preview exact token matches and reject ambiguous identities before saving. Store only map bindings.
6. **Validate and publish.** Show actionable issue rows that focus the offending object. Support undo/redo, cancel and unsaved-change confirmation. Re-read current revision before writing. Save a sibling temporary file, close and revalidate, replace atomically and retain last known good revision. Never promote a partial import. Reopen and compare the result. Invalidate live routes and session position on revision change.
7. **Commission.** Walk every published path and confirm signage, endpoints and closures. Keep the employee page read-only. Restrict editing through host permissions. The library provides navigation assistance only. Follow posted plant controls and use established emergency procedures.

## Run the reference CLI from the starter directory

```powershell
python scripts/validate.py maps/demo/map.json F1 dock rack
python scripts/import_assets.py maps/demo/map.json maps/demo/import.csv maps/demo/draft.json
python scripts/validate.py maps/demo/draft.json
```

The import appends rack, press or equipment rows to a new draft beside the plan. Use UTF-8 CSV, dot decimals, quoted commas and pipe-separated keywords. Duplicate IDs fail. Existing output files are protected. The draft adds a14 and increments revision. Copy work into a scratch directory for repeated imports. The Python utility checks shape and selected references, bounds, length and identity constraints. Production work additionally needs strict finite-number handling, file size limits, SVG hardening, full geometry checks, graph connectivity, calibration quality, case policy, revision handling and contextual error messages.
