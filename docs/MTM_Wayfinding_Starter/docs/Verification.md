# Verification runbook

## Included checks

Run from the extracted starter folder with Python dependencies installed per README.

```powershell
python tests/check.py
python tests/beacons.py
python scripts/guard.py templates
node tests/states.cjs
```

The first suite checks valid and damaged maps, graph paths, staging in a disposable repository, project references, collision refusal and a deliberately forbidden source. The BLE replay uses synthetic samples. Node executes the embedded script with a small DOM substitute and checks state transitions. Only run it on trusted bundled code. For real browser rendering, install Playwright for Python and its Chromium binary in a development environment and run python tests/browser.py. The browser test writes new numbered screenshots and runs the page offline.

## Windows gates

1. Follow the root README. Save restore and build output including warnings, dependency versions and solution configuration. Confirm the WinUI and original test projects individually. Test a real host with no map key configured.
2. Test a VM or isolated device with networking unavailable from first launch. Load both plan formats, use search, check in, route, close and restart. Confirm no internet dependency during a full shift or overnight soak. Observe process traffic and resource growth using approved local diagnostics without collecting network names. Inspect source, transitive providers, logs and runtime layers. The regex guard is a tripwire only.
3. Feed fake native enum cases for Cellular, WiFi at both 1 m and 97 m, IPAddress, Unknown, Default, Obfuscated and an undefined numeric value. Expect zero location publication even after an earlier good fix. Test Satellite at 49.9, 50, 50.1 m, NaN, infinity, future timestamp, expiry, invalid lat/lon and absent controls. Test permission transitions and callbacks after Stop. A Boolean policy test cannot prove the Windows enum adapter.
4. On MTMFG-161 verify GPS remains disabled, BLE on/off works, and manual workflow survives. Use an approved receiver for real GPS evidence. Record only case ID and pass/fail. Confirm fallback after permission revocation. Verify BLE interference, unmapped frames, short packets, unknown vendor, duplicate ID detection and stale state.
5. Test two windows, changing floors, logout, map update while routing, repeated navigation and disposal. Check that one employee session cannot reveal another's position. Use synthetic maps for screenshots. Review generated logs and crash artifacts.
6. Test editor cancellation, denied folder, invalid SVG, concurrent revision and interruption before replacement. Reopen prior map and compare. Walk employee routes with authorized staff before operational use.

## Performance protocol

Use Release x64 without debugger on the baseline PC. Fix random seed 161. Record OS, power mode, processor, storage, memory, map byte count, plan resolution, asset count and graph size. Use the actual representative plant floor once approved. Report small demo timings separately. Measure file open through validation, indexing and first usable rendered frame, including cold starts. Record 20 launches with cache conditions.

Generate 10,000 stable assets with shared prefixes, exact ERP values and multi-token locations. Use 25 × 40 nodes with orthogonal links and closed-edge variants. Warm up 20 times then run 200 varied measured calls per operation. Include empty, rare and high-hit searches and start/end pairs at opposite corners. Record p50, p95, max, allocations and failures using Stopwatch. Proposed acceptance uses p95 under the stated targets. Report all overruns and agree the metric with the owner. Keep radio wait, debounce and rendering separate from algorithm costs.

| Case ID | Commit / map revision | Environment | Expected | Actual / measured | Result | Evidence |
|---|---|---|---|---|---|---|
| R1 | | | 100 m, left turn | | Pending | |
| N3 | | | <1 s / <100 ms / <50 ms | | Pending | |

## Starter verification status

The package author ran the Python checks, synthetic BLE replay, fixture import, source guard, JavaScript state tests and static mockup review. No .NET SDK, PowerShell, usable Chromium binary, Windows desktop or physical radios were available for native builds, live browser automation, device tests or performance measurements. Those checks remain open.
