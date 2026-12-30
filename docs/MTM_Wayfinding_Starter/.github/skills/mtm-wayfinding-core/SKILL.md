---
name: mtm-wayfinding-core
description: Build or review offline map storage, search, calibration, graph routing and CLI tools in MTM Factory Wayfinding.
---

# mtm-wayfinding-core

Locate MTM_Wayfinding_Starter at repository root, or use docs/factory-wayfinding after migration. Read Architecture.md, Maps.md, Delivery.md in the guide directory and applicable repository instructions. Paths below are relative to the starter unless noted. Inspect the current branch and existing changes. Preserve unrelated files.

1. Validate the sample with scripts/validate.py and compare the JSON projection against every schema property. Add failing round-trip and invalid-map tests before replacing ReadDemo.
2. Enforce a single immutable revision for all queries. Add typed errors and cancellation. Keep the Core project independent of WinUI and platform location APIs.
3. Test exact/prefix/substring order, approach points, a closed aisle, two disconnected components, same-node arrival and rotated calibration. Require 100 m and 140 m fixture paths.
4. Run dotnet test on Factory_Wayfinding.Tests with Platform=x64. Record schema changes, backwards compatibility, benchmark data and unresolved cases.

Return changed paths, acceptance IDs, commands with observed outcomes, remaining blockers and the next incomplete check. Do not publish, push or enable live tracking as part of this skill.
