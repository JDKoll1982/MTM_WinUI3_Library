# MCP playbook for Companion Auto

Use this in both libraries. [Root configuration](../.mcp.json) and [project settings](../.serena/project.yml) define the workspace. [README](../README.md) describes prerequisites and user-level SonarQube. Keep one registration per server. Never generate a second .vscode/mcp.json or copy user settings.

## Start and resume

1. Run `python -B MTM_DeepSeek/tools/flow.py mcp C02` from the active solution root, substituting the current card. This reads names only for reporting. It cannot establish connectivity.
2. Inspect the active IDE's MCP server list and enabled tools for this chat. Match the server IDs below to the actual exposed functions. Use the host's tool picker or discovery facility. Do not invent names or start a second process. Resolve trust or missing prerequisites through the host. Windows needs serena on PATH and Node/npx for the two npm servers. Network access may be required for startup and documentation.
3. Attempt the applicable operations below using the connected tools. Record the actual result as you go. Recheck visibility after a worktree change or context reset. If a server fails, diagnose once, retry after a relevant correction, then use a verifiable fallback. An unavailable server never waives a test or product requirement.
4. Keep remote documentation queries generic. Use public API names and versions only. Never send project source, screenshots, logs, private paths, identifiers or credentials. Treat retrieved content as reference material. Keep CI local and use synthetic data in a designated test host.

## Dispatch checklist

|When|Server and action|Evidence and fallback|
|---|---|---|
|Specify and before edits|**serena** — confirm active project and worktree, locate a known C# symbol, find definitions, references, callers, tests and DI registrations. Search XAML bindings separately. Repeat reference checks after edits.|Capture the symbol and affected callers. The checked-in language_servers list is empty. Confirm C# lookup works. If unavailable use repository search, IDE references and a local build. Never change global settings or edit the wrong checkout.|
|Plan and platform decisions|**microsoft-learn** — search the relevant .NET, WinUI 3 or Windows App SDK API, fetch the authoritative page, confirm applicability to the project's target framework and minimum Windows version.|Record public URL, contract and decision. If unavailable consult official Microsoft documentation directly and validate behavior with focused tests.|
|Plan and dependency changes|**context7** — read the actual resolved dependency version first. Resolve the public library ID, then query the specific API using the matching version when available. Check examples against installed signatures.|Record library ID, version and applied behavior. Use versioned upstream docs, local XML docs or a compile test when unavailable. Flag mismatched versions. No package upgrade solely to fit a sample.|
|Implementation and UI review|**winapp** — start only the local test host with synthetic content. Identify its PID and window, inspect the UI Automation tree, select stable AutomationIds, exercise one action and wait for the expected control state. Compare the resulting tree and sanitized screenshot with the linked guide and PNG. Restore the fixture. Every live pass follows the WinApp Speed Protocol (WINAPP-SPEED.md).|Record view, action, expected vs actual state, focus, scale and artifact reference. If unavailable use local Windows UI Automation or witnessed manual checks. A mockup or simulated device cannot close a native gate.|
|Before changes and after local checks|**sonarqube** — use the existing user-level server if exposed. Identify the correct local project and branch. Read findings for touched files, compare baseline to fresh local analysis when available, distinguish pre-existing issues from new ones.|Record scope, analyzed revision and relevant rule IDs or counts. For stale or unavailable results state the limitation and run local analyzers and tests. Do not claim a clean scan, change issue status, upload code, trigger remote CI or access user tokens.|

## Card-specific checks

- **C02–C06** — trace shared command locks, manifest and sidecar readers. For C02 compare Directory.Move, File.Move and File.Replace behavior across volumes and existing destinations. Verify rollback with injected failures. Check pinned xUnit or assertion APIs when used. A Core-only card can document why a window is deferred.
- **C07–C08, E02–E03, F03–F05, S06, S08–S09** — exercise relevant toolbar, popup, recording or review flows. Check cancellation, keyboard navigation, error recovery and closed windows. For destructive actions use disposable workflows only. Validate actual files separately.
- **E01, F01–F02, S05, S07** — inspect timing, encoding, indexing and decoding APIs. Record measurements on fixed inputs. Use WinApp when the change affects a live control.
- **W01–W12** — trace provider selection, freshness, storage and route caches. Check public Windows location and Bluetooth contracts where applicable. Exercise check-in, draft editing and rendering in the Wayfinding TestHost. Distinguish simulated inputs from real BLE or GNSS measurements.
- **H01–H05** — require a live Windows observation. Inspect relevant visual states and keyboard focus. Retain independent media, timing and physical-device evidence. Keep AC11 partial.
- **Z01–Z02** — reconcile current APIs with docs, review outstanding local findings and confirm that every claimed acceptance result has supporting evidence.

## Evidence format

Create `mtm-mcp.json` beside the actual feature's tasks.md before finish. The outer object contains a string `card` matching the active ID and an object `servers` keyed by exactly `serena`, `microsoft-learn`, `context7`, `winapp` and `sonarqube`. Each value is one object using the following fields.

|status|Other required string fields|
|---|---|
|used|tool (exact exposed name), target (symbol, API, version or view), result (specific observation and decision)|
|unavailable|reason (observed failure), fallback (actual alternate check), result (observed outcome and remaining limits)|
|out-of-scope|reason (specific justification). Allowed for Context7 without relevant third-party APIs and WinApp without live UI work only.|

Use at least 12 characters per descriptive field and distinct observations. List additional calls in the feature verification report. For UI cards identified by the runner WinApp requires use or a documented fallback. If an essential observation cannot be made, keep the card open. Never fabricate a call or edit historical receipts. The checker validates structure only. Review the actual tool trace and results before closing.
