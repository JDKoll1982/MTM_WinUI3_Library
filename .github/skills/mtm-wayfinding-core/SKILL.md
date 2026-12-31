---
name: mtm-wayfinding-core
description: Build or review offline map storage, search, calibration, graph routing and CLI tools in MTM Factory Wayfinding.
---

# mtm-wayfinding-core

Read docs/factory-wayfinding/README.md and the applicable instructions under .github/instructions.
For historical requirements see docs/MTM_Wayfinding_Starter/docs. Treat current production projects,
the actual host and their tests as implementation evidence. Run commands from the repository root.
Preserve existing user work. Keep process-local position out of saved maps and capture evidence.

1. Validate the sample with the Factory_Wayfinding.Cli validate command and compare the JSON projection against every schema property. Add failing round-trip and invalid-map tests before changing the current store.
2. Enforce a single immutable revision for all queries. Add typed errors and cancellation. Keep the Core project independent of WinUI and platform location APIs.
3. Test exact/prefix/substring order, approach points, a closed aisle, two disconnected components, same-node arrival and rotated calibration. Require 100 m and 140 m fixture paths.
4. Run dotnet test on MTM_WinUI3_Library.Factory_Wayfinding.Tests with Platform=x64. Record schema changes, backwards compatibility, benchmark data and unresolved cases.

Return changed paths, acceptance IDs, commands with observed outcomes, remaining blockers and the next incomplete check. Do not publish, push or enable live tracking as part of this skill.
