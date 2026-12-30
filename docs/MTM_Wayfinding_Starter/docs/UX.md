# WinUI screen implementation

| Design view | Controls and behavior | Recovery |
|---|---|---|
| [Search](../mockups/search.png) | Page Grid with Auto toolbar, star map, side ListView. AutoSuggestBox searches all local fields. Display type, code, name, floor, location and same-floor straight-line distance. | Empty results offer Clear. Invalid map shows file and corrective issue without losing last good map. |
| [Details](../mockups/detail.png) | Selected feature gains high-contrast halo and raised layer. Fit pin within space excluding the panel. Show on map centers at readable zoom. Take me there keeps target. | Back restores query, selection and scroll. Clear ends route and clears target. |
| [Check-in](../mockups/check.png) | Change location opens a pane with automatic mode, available source choices, manual list and Scan code. Show individual GPS/BLE reasons even when manual is active. | Cancel returns to details. Invalid code leaves previous position intact. |
| [Directions](../mockups/route.png) | Thick contrasting route with under-stroke and step list. Mark origin with text. Show total along walkable graph and an explicit endpoint. | No start opens check-in. Unreachable offers another start. Cross-floor offers destination preview only. |
| [GPS](../mockups/gps.png) | Draw a world-scale accuracy ring, elapsed age and source text. | Remove immediately on invalidation. Avoid live re-routing when aisle is ambiguous. |
| [Beacon](../mockups/ble.png) | Use a zone highlight, approximate label and last-seen time. Keep precise radio values in a transient support view only. | Weak or expired signal clears marker and offers fallback. |
| [Editor](../mockups/editor.png) | CommandBar with import, scale, place, connect, bind, validate, save. Inspector and selectable drawing layer. | Errors focus offending fields. Closing a draft offers Save, Discard or Keep editing. |

## Build sequence

Start with a Grid and native controls before introducing the map. Model selection, camera, source and route separately. Use VisualStateManager with AdaptiveTrigger. At wide widths leave most space for the map. At narrow widths use a bottom pane or overlay with its own scroll and keyboard dismiss. Keep search, Back, Clear, location and active status reachable while details are visible. Use Auto and star sizing, 4-epx increments, wrapping text, theme typography and ThemeResource brushes. The PNG and HTML colors are concept values only. Sample text containers must expand under 200% text. Check high contrast, light and dark themes.

MapControl starts with an empty local map. Set a floor-local coordinate system and matching view bounds. First render a test rectangle and a raster from approved bytes using MRaster and the version-specific raster feature/style. Rasterize sanitized SVG locally when necessary. Add separate memory layers for footprints, route, assets, selection, accuracy and origin. Place labels above lines. Do not initialize any public tile provider. Confirm wheel, drag, touch, fit, zoom and hit test round-trip on the pinned build. Cache the static floor across dynamic updates.

## Keyboard and automation

Provide a complete textual route and list alternative to canvas manipulation. Proposed identifiers are stable across localization.

| AutomationId | Accessible name | Interaction |
|---|---|---|
| Wayfinding.Search | Search factory assets | Ctrl+F, typing, Down to results |
| Wayfinding.Results | Matching assets | Arrows and Enter, announce count after debounce |
| Wayfinding.Locate | Show asset on map | Enter or Space, retain selected record |
| Wayfinding.Route | Take me there | Enter, focus first step or check-in |
| Wayfinding.Source | Change location | Enter, focus current source, Escape restores invoker |
| Wayfinding.Status | Positioning source | Announce changes politely, avoid announcing every advertisement |
| Wayfinding.Steps | Walking directions | Navigate step text without pointer |
| Wayfinding.Editor.X / .Y | Horizontal / vertical metres | Numeric input alternative to dragging |

Use distinct glyphs and labels in addition to color. Tab from toolbar through results, details and relevant map controls. Escape unwinds pane before selection. Never trap focus. Test long translated names, 10,000 items, 100/125/150/200% DPI and moving windows between displays. Compare against the mockups by behavior and hierarchy. Native layout and accessibility take precedence over matching pixels.
