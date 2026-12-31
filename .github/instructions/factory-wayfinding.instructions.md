---
applyTo: "MTM_WinUI3_Library.Factory_Wayfinding*/**,maps/**,eng/wayfinding/**,docs/factory-wayfinding/**"
---
# Factory Wayfinding

Read docs/factory-wayfinding/README.md, current map schema, map provider, position policy, TestHost and related tests. Use the live solution as the build contract. Treat old starter templates under docs as historical. Change the smallest owning project. Keep Core on net10.0, platform adapters in WinUI and simulations in TestHost. Preserve public contracts and x64 mappings.

Maintain a single validated revision across search, displayed layers and route. Cancel stale work and check generation at publish. Validate map membership, floor bounds, source, age and calibration before showing a sample. Keep manual check-in usable without sensors. No Wi-Fi, network-derived positions, remote assets, geocoders, location logs or persistent employee state. Respect the host's receiver inventory. Never display a rejected fix.

Use theme resources and adaptive layouts. Preserve AutomationIds, keyboard focus, named zoom controls and a textual route. Include a regression test, update only affected guides and run eng/verify-libraries.ps1 -Library Wayfinding. Record skipped hardware, packaging and DPI checks explicitly. Never call a simulated position hardware evidence.

## Tool routing

- Try `serena` first for symbol navigation, references and rename-impact analysis in Wayfinding C# before grep; if LSP is unavailable (current `.serena/project.yml` has `language_servers: []`), use `mtm-local.csharp-xaml-graph`, C# Dev Kit and targeted `rg`, and record the fallback.
- Query `microsoft-learn` before guessing WinUI 3, Windows App SDK, Windows UI or .NET API behaviour.
- Query `context7` before guessing third-party APIs; use version-accurate docs for Mapsui, SkiaSharp, FluentAssertions or other in-scope packages and record the version.
- Use `winapp` against the synthetic `MTM_WinUI3_Library.Factory_Wayfinding.TestHost` for native UI checks before claiming map/control behaviour works; if unavailable, run the TestHost and record a manual observation or blocked check, never claim UI success. Simulated positions are never hardware evidence.
- Check changed files with SonarQube for IDE / the user-level `sonarqube` MCP server before closeout; if no project is bound or the server is unavailable, record that and rely on local analyzers/tests. Never claim a clean scan.
- Scan touched areas for `TODO`/`FIXME`/`HACK`/`XXX` with Todo Tree before closeout (fallback `rg`); list findings or state none found.
- When a build is slow or fails mysteriously, capture a binlog with `dotnet build ... -bl:artifacts\binlogs\build.binlog` and inspect it with MSBuild Binlog Analyzer; fallback `-v:diag`.
- Prefer `eng\verify-ci.ps1` (local-only gate) and follow `docs/agent-environment.md`; do not create hosted CI workflows.
