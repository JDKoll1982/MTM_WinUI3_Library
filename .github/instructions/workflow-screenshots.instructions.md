---
applyTo: "MTM_WinUI3_Library.Workflow_Screenshots*/**,.github/skills/mtm-screenshot-*/**,docs/workflow-screenshots/**,docs/annotation-spec.md"
---
# Workflow Screenshots

Read docs/workflow-screenshots/README.md and the public service interface. Trace any change through session, manifest, activity, review and consumer payload. Migrate removed repo-detection APIs explicitly. Preserve other host signatures, configurable hotkeys, synthetic fixtures, explicit completion and compatibility with older runs. Keep Windows interop in the adapter and portable image or manifest logic in Core.

Never use production captures for tests. Preserve raw images and existing decisions. Do not infer completion from Stop. Reviewing a run must not clean, rename or reconcile it. Reject stale callbacks after Stop or start-over. Never promote raw material to the annotated view on failure. Keep key identities, window titles, application messages, real paths and employee location out of shared evidence. Treat changes to persisted metadata as host-visible migrations.

Keep UI events short and update observable state on the owning dispatcher. Cancel stale preview loads and release native resources. Verify popup ownership, multiwindow capture, review focus, scaling and both capture modes. Run eng/verify-libraries.ps1 -Library Screenshots and update the publisher payload when its consumer instructions change. Publishing to another repository is a separate authorized action.

Use the current Workflow Screenshots change specification. Separate workflow naming from UI-change capture. Keep root resolution. Keep review and annotation screenshot-only. Never expose partial workflow mutations. Test rollback and v1 readers. Media Foundation video stays silent and local. Use operator-visible, host-scoped semantic events, approved static labels and redacted secrets. Do not accumulate typing history.

## Tool routing

- Try `serena` first for symbol navigation, references and rename-impact analysis in Screenshots C# before grep; if LSP is unavailable (current `.serena/project.yml` has `language_servers: []`), use `mtm-local.csharp-xaml-graph`, C# Dev Kit and targeted `rg`, and record the fallback.
- Query `microsoft-learn` before guessing WinUI 3, Windows App SDK or .NET API behaviour.
- Query `context7` before guessing third-party APIs; use version-accurate docs for Mapsui, SkiaSharp, FluentAssertions or other in-scope packages and record the version (pinned here: SkiaSharp 3.119.4, FluentAssertions 8.10.0, xUnit 2.9.3).
- Use `winapp` against the synthetic `MTM_WinUI3_Library.Workflow_Screenshots.TestHost` to verify native UI (UIA controls, popup/dropdown, bounds, screenshots) before claiming UI works; use `Start-Process` + `attach_to_pid` if `launch_app` fails for the unpackaged exe. Never use production captures or claim UI success without evidence; if unavailable, record a manual check or blocked status.
- Check changed files with SonarQube for IDE / the user-level `sonarqube` MCP server before closeout; if no project is bound or the server is unavailable, record that and rely on local analyzers/tests. Never claim a clean scan.
- Scan touched areas for `TODO`/`FIXME`/`HACK`/`XXX` with Todo Tree before closeout (fallback `rg`); list findings or state none found.
- When a build is slow or fails mysteriously, capture a binlog with `dotnet build ... -bl:artifacts\binlogs\build.binlog` and inspect it with MSBuild Binlog Analyzer; fallback `-v:diag`.
- Prefer `eng\verify-ci.ps1` (local-only gate) and follow `docs/agent-environment.md`; do not create hosted CI workflows.
