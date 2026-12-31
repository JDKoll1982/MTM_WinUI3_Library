# Agent Environment Inventory

How agents working in `MTM_WinUI3_Library` use the installed MCP servers and VS Code extensions. This is an audit and routing guide only: no extension or MCP server code is modified.

Audited on Windows x64, 2026-12-31. Related routing rules: [`../AGENTS.md`](../AGENTS.md), [`.github/instructions/`](../.github/instructions), and [`../.mcp.json`](../.mcp.json).

## Registration snapshot

| Surface | Registration | Current state |
| --- | --- | --- |
| Workspace MCP | [`.mcp.json`](../.mcp.json) | `serena`, `microsoft-learn`, `context7`, `winapp` (four servers, no secrets, no machine paths). |
| User-level MCP | `~/.copilot/mcp-config.json` | `sonarqube` only (`sonar` command). Not repeated in the workspace file. |
| User VS Code MCP | `%APPDATA%\Code\User\mcp.json` | Empty `{}`; no duplicate registrations. There is no `.vscode/mcp.json`. |
| Serena project | [`.serena/project.yml`](../.serena/project.yml) | Project `MTM_WinUI3_Library`, `language_servers: ["csharp"]`. C# LSP activates on a fresh Serena MCP start (restart the MCP process after changing `language_servers`); `s.fs` and `s.mem` are always available. Project memories written: `architecture`, `conventions`, `verification-gate`, `tool-routing`. |
| VS Code extensions | `%USERPROFILE%\.vscode\extensions` | 25 installed; the workflow-relevant ones are inventoried below. |
| Local gate | [`../eng/verify-ci.ps1`](../eng/verify-ci.ps1) | `pwsh -NoProfile -File eng\verify-ci.ps1`; layout contract, Release x64 build/tests, format check, Spec Kit setup check. |

## MCP servers

### `serena`

- **Use when:** symbol navigation (`find_symbol`, `find_referencing_symbols`), safe renames/rename-impact analysis, and structural edits in C#/XAML source; read/write project memories with `s.mem` for durable architecture, convention and gate context.
- **Do not use when:** the task is a pure docs lookup, a third-party API question, native UI automation, or a SonarQube issue query. Do not use it as the only source of truth without a build/test result. Do not modify extension or MCP server files.
- **Fallback if unavailable:** targeted `rg`/`glob` and file reads; C# Dev Kit/C# language features; `mtm-local.csharp-xaml-graph` for dependency/binding checks; compiler and `dotnet test` results for ground truth. Record the reason and the fallback used.
- **Evidence to record:** queried symbol/name path and file, references found or why unavailable (the project now enables the `csharp` language server; if a running Serena process still reports no active language servers, restart the MCP process rather than reporting the gap as new), memory names read/written, and fallback command/output.

### `microsoft-learn`

- **Use when:** before guessing WinUI 3, Windows App SDK, Windows UI, `.NET`/BCL or platform behaviour; use `microsoft_docs_search` then `microsoft_docs_fetch` for authoritative Microsoft guidance, and `microsoft_code_sample_search` for official examples.
- **Do not use when:** researching third-party libraries (`context7` is preferred), or for questions answerable from the repository code/tests. Never present an MCP result as proof that repository code compiles or passes.
- **Fallback if unavailable:** check the repository README/docs and installed XML docs or IntelliSense, and compile/run a small verification; if a behaviour remains unverified, record it explicitly rather than guessing from memory.
- **Evidence to record:** query/target, returned article title/URL or snippet, and the API/behaviour it confirmed.

### `context7`

- **Use when:** version-accurate documentation for third-party libraries, especially pinned `Mapsui.WinUI`/`Mapsui.Nts` 5.2.0, `SkiaSharp` 3.119.4, `FluentAssertions` 8.10.0 and `xUnit` 2.9.3. Resolve the library id first, then query docs; include the package version.
- **Do not use when:** asking about Microsoft WinUI 3/Windows App SDK/.NET APIs (`microsoft-learn`), or when no third-party library/API is involved (record `out-of-scope` rather than forcing a call). Do not use when offline and the npm server cannot start.
- **Fallback if unavailable:** inspect the installed NuGet package XML docs/README/source under the global package cache, existing repository usage, or a focused test/probe; record that the answer was not docs-verified.
- **Evidence to record:** library id and version resolved, query/topic, and the API/behaviour confirmed or the reason the lookup was out of scope.

### `winapp`

- **Use when:** native Windows UI verification for `MTM_WinUI3_Library.Workflow_Screenshots.TestHost` and `MTM_WinUI3_Library.Factory_Wayfinding.TestHost` before claiming UI behaviour works: attach to the running process, inspect the UIA tree, invoke/select controls, read bounds, and capture screenshots. For an unpackaged TestHost where `launch_app` fails, start it with `Start-Process` and use `attach_to_pid` (as done for spec 008).
- **Do not use when:** the change is Core-only and has no visible UI effect (record `out-of-scope`); never use it against production data, real employee screens, or non-synthetic fixtures. Do not use screenshots or simulated positions as hardware evidence. Do not use it as a substitute for unit tests.
- **Fallback if unavailable:** run the TestHost, record the manual observation (window, control, action, result) or mark the UI check blocked. Never claim a WinUI surface works without native/manual evidence.
- **Evidence to record:** executable, PID/window title, automation id/control name, action taken, observed state, screenshot path/dimensions and theme/scale; or explicit blocked/out-of-scope reason.
- **Timing:** John's PC is fast. Avoid fixed multi-second pauses between winapp steps; poll with short bounded waits (roughly 100–250 ms) only while the UI state is settling, and continue immediately once the expected element or state is verified.

### `sonarqube` (user-level MCP + SonarQube for IDE)

- **Use when:** before closeout, check changed C#/XAML/script files for issues, duplication, security hotspots and quality-gate status; use SonarQube for IDE connected mode for live changed-file feedback and the MCP server for project/issue queries. Current user settings contain a connected-mode entry for the local SonarQube server.
- **Do not use when:** the project is not bound/available; do not claim a clean SonarQube scan when no project or branch exists. Do not apply automatic fixes blindly or modify server/project settings without authorization.
- **Fallback if unavailable:** rely on the local gate (Roslyn analyzers enabled in `Directory.Build.props`, `dotnet format --verify-no-changes`, build/tests) plus a fresh diff review. Record unavailability and never substitute a "clean" claim.
- **Evidence to record:** project key/branch and quality-gate/issue result, or the exact reason unavailable. Prior specs 006-012 record only `MTM_Waitlist`, `MTM_WIP_Application` and `MTM_Receiving_Application` on the server; no `MTM_WinUI3_Library` project was available then, so re-check before claiming a scan.

## VS Code extensions

| Extension (installed id/version) | Use when | Do not use when / limitation | Fallback | Evidence to record |
| --- | --- | --- | --- | --- |
| C# Dev Kit `ms-dotnettools.csdevkit` 11.19.108 (pack includes C#) | Solution/project navigation, diagnostics, test discovery and debugging in C#/XAML work. | Not a replacement for the local gate or for semantic API facts. | `dotnet build`/`dotnet test` CLI and compiler diagnostics. | Extension diagnostics, test names/counts, command/exit code. |
| C# `ms-dotnettools.csharp` 11.10.7 | Language service, IntelliSense, diagnostics and refactorings; dependency of C# Dev Kit (`ms-dotnettools.vscode-dotnet-runtime` 3.2.0 installed). | Same limitations as C# Dev Kit; installed alongside Dev Kit, not a duplicate registration. | Roslyn compiler output and `dotnet` CLI. | File/line diagnostics, symbol or test result. |
| SpecKit Companion `alfredoperez.speckit-companion` 0.45.0 | Spec state/workflow (`specs/<NNN>-<slug>/.spec-context.json`), companion prompts/hooks, status/progress. | Does not replace specs/plans/tasks or the real verification evidence; do not hand-edit state when a companion command exists. | Read `spec.md`, `plan.md`, `tasks.md`, `.spec-context.json`; run `tools/spec-kit/verify-setup.ps1`. | Spec path, current step/status, command/result. |
| SonarQube for IDE `sonarsource.sonarlint-vscode` 6.6.0 | Live issue/security feedback on changed files while editing. | Not the same as the user-level `sonarqube` MCP project query; do not claim project/quality-gate data if unbound. | `sonarqube` MCP if bound; otherwise local analyzers + diff review. | Connection/project binding, finding rule/file/line/severity, or unbound reason. |
| Todo Tree `gruntfuggly.todo-tree` 0.0.226 | Scan touched areas for `TODO`, `FIXME`, `HACK`, `XXX` and similar markers before closeout. | Not a backlog management system and not permission to leave new markers; do not scan generated `bin`/`obj`/`artifacts`. | `rg -n "TODO|FIXME|HACK|XXX" <touched paths>` | Marker tag, file, line and whether it is new/unrelated, or "none found". |
| MSBuild Binlog Analyzer `ms-dotnettools.msbuild-binlog-analyzer` 2.0.0 | Investigate slow builds, unexplained rebuilds, incremental-build changes, BuildCheck findings or mysterious build failures. Load a `.binlog` and query errors/targets/properties/timelines. | Do not use for routine green builds or as the first step for a normal test failure. Package declares `github.copilot-chat` dependency. | Capture with `dotnet build ... -bl:artifacts\binlogs\build.binlog`; inspect with `-v:diag`/MSBuild CLI and record timing/errors. | Binlog path, build command, elapsed time, failing/slow targets, rebuild reason or BuildCheck code. |
| PowerShell `ms-vscode.powershell` 2026.1.2 | Editing/debugging `eng\*.ps1`, `tools\**\*.ps1`, and ScriptAnalyzer feedback. | Do not rely on editor state for gate outcomes; do not change execution policy or global profile. | `pwsh -NoProfile -File <script>` and `$LASTEXITCODE` checks. | Script path, command, exit code, key output. |
| Python `ms-python.python` 2026.14.0 (Pylance/debugpy/envs installed) | Maintaining/running `eng\*.py`, `tools\spec-kit\**\*.py` and helper checks/tests. | Not a substitute for C# compiler/tests; use `-B` for repo checks to avoid `__pycache__`. | `python -B <script>` from the repository root. | Script path, command, exit code/output. |
| `mtm-local.csharp-xaml-graph` 0.9.4 | Structural C#/XAML dependency graph, binding edges, convention/risk/workflow audits and impact checks; commands `csharpXamlGraph.show`, `showForFile`, `export`, `profile.initialize`, etc., plus `csharpXamlGraph_*` MCP tools if exposed. | Not authoritative until the finding is checked against source; no repo profile file is currently recorded, and generated graphs can be stale. Not for external docs. | C# Dev Kit/C# navigation, `rg`, and XAML inspection. | Tool/query, nodes/edges or finding, source verification result. |
| LM Studio provider `danlambiase.lmstudio-copilot-provider` 1.30.21 | Optional local/offline inference experiments or privacy-sensitive prompts when a local model is explicitly chosen. | Not an MCP server, not authoritative for WinUI/.NET/third-party APIs or repository facts, and not a replacement for tests/docs tools. No repo evidence of use. | Default Copilot model plus `microsoft-learn`/`context7`; report that local-provider path was not used. | Provider/model id if used, task, local/privacy note; otherwise "unused". |

Other installed extensions are not part of this repo workflow: MySQL/DB clients (`cweijan.*`), `mechatroner.rainbow-csv`, `metrosoft-application.file-explorer-expand-recursively`, `ms-azuretools.vscode-containers`, `ms-vscode-remote.remote-containers`, `ms-dotnettools.vscode-dotnet-runtime`, `stephanvs.dot`, `tomoki1207.pdf`, `vizards.deepseek-v4-for-copilot`, `wakatime.vscode-wakatime`, and `zovo.zovo-graphviz-preview`.

## Usage audit

- **Well used in recorded work:** `microsoft-learn` was used in all recorded specs 006-012 for WinUI/.NET/Windows API facts; `context7` in 006/007/008/012 for xUnit, SkiaSharp and related version docs; `winapp` in 008 against the real TestHost ComboBox (with `Start-Process` + `attach_to_pid` after `launch_app` failed for an unpackaged exe). C# Dev Kit/C# and the CLI gate are used implicitly for build/test diagnostics; PowerShell and Python run the verification scripts.
- **Serena C# language server (standing outcome):** `.serena/project.yml` now sets `language_servers: ["csharp"]`. After restarting the Serena MCP process, Serena reports `Active language servers: csharp` and `s.lsp.find_symbol("Service_WorkflowScreenshotSession")` returns the class and methods. Earlier C05/C06 "unavailable" reports came from the previous empty list; do not report that as a new finding. If a stale process still reports no server, restart it.
- **SonarQube MCP (standing outcome):** user-level `sonar` CLI 1.4.5.0 is installed, but `sonar run mcp` currently exits 1 because Docker Desktop is installed yet its daemon is not running (`npipe:////./pipe/dockerDesktopLinuxEngine` missing), `http://localhost:9000/mcp/health` is unreachable, and no project key is configured. This is not fixable in repository config without a running daemon/server MCP and a real project key; record `unavailable` and use local analyzers/tests/diff review. Do not present either as a clean/success result.
- **Underused:** `mtm-local.csharp-xaml-graph` (installed but no repo profile/evidence recorded), `Todo Tree` (no touched-area scan recorded), and `MSBuild Binlog Analyzer` (installed but no binlog analysis recorded; useful now that `eng\verify-ci.ps1` is timed). Use SonarQube for IDE on changed files even when the MCP project is unbound, and record the unbound result.
- **Unused:** LM Studio provider (optional local inference only; no evidence of use), plus the unrelated DB/container/PDF/CSV/graphviz extensions listed above.
- **Duplicate registrations:** none found for MCP. `.mcp.json` has the four workspace servers; user-level `~/.copilot/mcp-config.json` has only `sonarqube`; `%APPDATA%\Code\User\mcp.json` is empty and there is no `.vscode/mcp.json`. C# Dev Kit includes C# as an extension pack member (and C# depends on .NET Runtime), which is complementary, not duplicate registration. SonarQube for IDE and the `sonarqube` MCP are two surfaces of the same product, not duplicate server definitions. `.serena/project.yml` is tracked while `project.local.yml` is ignored and currently contains no override.

## Evidence rules

- Record the tool/server name, exact query or command, result/exit code, and either the outcome observed or the explicit unavailable/out-of-scope reason.
- Prefer MCP/extension evidence for external facts and native UI; prefer the local gate for build/test truth. A green build alone does not prove UI behaviour; a screenshot/MCP query alone does not prove tests pass.
- Never put secrets, credentials, real employee/site data, production captures, real paths or private window content in shared evidence. Use the synthetic TestHosts and demo map only.
- No commits or pushes are implied by producing evidence; follow John's explicit approval and the acceptance rule in [`../AGENTS.md`](../AGENTS.md).
