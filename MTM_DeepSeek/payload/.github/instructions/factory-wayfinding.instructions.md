---
applyTo: "MTM_WinUI3_Library.Factory_Wayfinding*/**,maps/**,eng/wayfinding/**,docs/factory-wayfinding/**"
---
# Factory Wayfinding

Read docs/factory-wayfinding/README.md, current map schema, map provider, position policy, TestHost and related tests. Use the live solution as the build contract. Treat old starter templates under docs as historical. Change the smallest owning project. Keep Core on net10.0, platform adapters in WinUI and simulations in TestHost. Preserve public contracts and x64 mappings.

Maintain a single validated revision across search, displayed layers and route. Cancel stale work and check generation at publish. Validate map membership, floor bounds, source, age and calibration before showing a sample. Keep manual check-in usable without sensors. No Wi-Fi, network-derived positions, remote assets, geocoders, location logs or persistent employee state. Respect the host's receiver inventory. Never display a rejected fix.

Use theme resources and adaptive layouts. Preserve AutomationIds, keyboard focus, named zoom controls and a textual route. Include a regression test, update only affected guides and run eng/verify-libraries.ps1 -Library Wayfinding. Record skipped hardware, packaging and DPI checks explicitly. Never call a simulated position hardware evidence.
