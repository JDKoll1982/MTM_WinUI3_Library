# 28 · Popup edge acceptance

![Popup edge acceptance](28-popup.png)

**Owner** — Services/Service_WorkflowScreenshotWindowCapture.cs and Core popup composer. [Card E03](../tasks/E03.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Use a real WinUI ComboBox or MenuFlyout on the synthetic host. The inspection card is test guidance only. No custom replacement control is required.
2. **Wire** — Use owner-relative physical coordinates and actual surface bounds. Preserve dark pixels within content. Compare the composed output with the open control in the host.
3. **Verify** — Inspect rounded corners and margins over two backgrounds at mixed scales. Repeat with flyouts and context menus. Preserve base window rendering.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
