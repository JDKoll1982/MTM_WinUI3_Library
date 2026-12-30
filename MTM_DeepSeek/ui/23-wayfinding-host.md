# 23 · Wayfinding test host

![Wayfinding test host](23-wayfinding-host.png)

**Owner** — Factory_Wayfinding.TestHost/MainPage.xaml. [Card H05](../tasks/H05.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Keep LocationCombo, Reload map, Reset edges, HostStatusText, EdgesPanel and PageHost. Keep production page independent of the harness. The mockup expands test controls for readability.
2. **Wire** — Replace the rigid horizontal controls with responsive rows when narrow. Retain the existing test automation names and projection runner. A Run checks action is optional and delegates to that runner.
3. **Verify** — Clearly label simulations. Test at 959 and 960 epx, move between monitors, reset closures and compare SVG and PNG projection.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
