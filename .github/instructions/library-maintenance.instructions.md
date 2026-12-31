---
applyTo: "*.slnx,Directory.Build.*,**/*.csproj,eng/*.ps1,README.md"
---
# Shared library maintenance

Inspect the combined solution and current project references before changing paths. Keep the two libraries independent. Preserve x64, nullable and inherited build settings. Do not raise the screenshot minimum OS simply to match the map adapter. Validate CLI content paths and TestHost fixtures from a clean output directory. Check host ProjectReference consumers before moving project folders.

Keep production dependencies outside docs. Document the tested revision and separate supported APIs from future features. Maintain existing shared attach, verify and publish skills. Test changed skill scripts against disposable fixtures. CI runs locally only: run eng/verify-ci.ps1 (layout contract, Spec Kit setup check when the specify CLI is installed, then eng/verify-libraries.ps1 -Library Both) on Windows. Report commands and any incomplete checks. Never copy employee captures into repository examples or commit generated bin, obj and scratch results.

## Tool routing

- Try `serena` first for symbol navigation, references and rename-impact analysis before grep; if LSP is unavailable (current `.serena/project.yml` has `language_servers: []`), use `mtm-local.csharp-xaml-graph`, C# Dev Kit and targeted `rg`, and record the fallback.
- Query `microsoft-learn` before guessing WinUI 3, Windows App SDK or .NET API behaviour.
- Query `context7` before guessing third-party APIs; use version-accurate docs for Mapsui, SkiaSharp, FluentAssertions or other in-scope packages and record the version.
- For WinUI/TestHost follow-up checks use `winapp` for native UI evidence; never claim UI behaviour from a build or test alone, and record skipped/blocked UI checks explicitly.
- Check changed files with SonarQube for IDE / the user-level `sonarqube` MCP server before closeout; if no project is bound or the server is unavailable, record that and rely on local analyzers/tests. Never claim a clean scan.
- Scan touched areas for `TODO`/`FIXME`/`HACK`/`XXX` with Todo Tree before closeout (fallback `rg`); list findings or state none found.
- When a build is slow or fails mysteriously, capture a binlog with `dotnet build ... -bl:artifacts\binlogs\build.binlog` and inspect it with MSBuild Binlog Analyzer; fallback `-v:diag`.
- Follow `docs/agent-environment.md` and `AGENTS.md`; `eng\verify-ci.ps1` is the local-only gate. Do not create hosted CI workflows.
