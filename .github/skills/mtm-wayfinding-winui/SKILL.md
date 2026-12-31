---
name: mtm-wayfinding-winui
description: Create and verify WinUI 3 employee search, Mapsui floor layers, responsive directions and accessible check-in.
---

# mtm-wayfinding-winui

Read docs/factory-wayfinding/README.md and the applicable instructions under .github/instructions.
For historical requirements see docs/MTM_Wayfinding_Starter/docs. Treat current production projects,
the actual host and their tests as implementation evidence. Run commands from the repository root.
Preserve existing user work. Keep process-local position out of saved maps and capture evidence.

1. Open docs/MTM_Wayfinding_Starter/mockups/index.html. Follow Receiving dock to A-12. Capture the desired states and map them to existing ViewModel and DI patterns.
2. Prove the local-only raster path and world-coordinate conversion in a minimal host. Add selection, route, accuracy and origin overlays incrementally. No public tile or geocoder setup.
3. Implement native list and keyboard equivalents, adaptive panes, meaningful automation names and scoped session cleanup. Test source loss without clearing the target.
4. Build x64, test keyboard-only and 200% text, inspect light/dark/high contrast, host close/reopen and full offline workflow. Record screenshots with synthetic data only.

Return changed paths, acceptance IDs, commands with observed outcomes, remaining blockers and the next incomplete check. Do not publish, push or enable live tracking as part of this skill.
