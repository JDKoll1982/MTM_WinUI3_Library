# Repository migration order

## Keep the current project paths

All nine projects are already registered in the shared solution. Retain sibling project folders and public namespaces for the first pass. Group them in Visual Studio using solution folders named Factory Wayfinding and Workflow Screenshots. Separate application adapters, CLI, tests and TestHost visually. A bulk move to src and tests would touch consumer project references, copied content, workflow paths, source scans and test root detection.

| Destination | Ownership and action |
|---|---|
| Root README.md | Merge README-fragment.md near the top after staging. Keep links and concise compatibility notes. Label the current generic Host integration heading as Workflow Screenshots. |
| docs/factory-wayfinding | Current host guide, map format, field verification, runtime status and editor instructions. Move Factory_Wayfinding_Spec.md only with link updates. |
| docs/workflow-screenshots | Current host guide, release checklist, capture lifecycle and activity schema. Link existing docs/annotation-spec.md and docs/examples until references can be migrated together. |
| eng/wayfinding | Maintain the active source tripwire. Patch 07 points CI here. Freeze the starter copy and remove it only after all references are migrated. |
| eng | Keep shared verification and layout checks here. Keep publisher scripts and their fixtures beside the publisher skill. |
| maps/demo | Canonical demonstration data. Patch 05 links the test output name to the canonical JSON. It deliberately leaves the older tracked copy for a reviewed removal. |
| .github/instructions | Apply scoped rules to both families and shared infrastructure. Do not concatenate instructions from historical kit copies. |
| .github/skills | Root development skills and existing host integration skills. Keep distributable consumer skills inside mtm-screenshot-publish/payload. Avoid duplicating publication sources. |
| docs/MTM_Screenshot_Toolkit/Receiving | Host-specific examples, including a second .github/Skills subtree. Preserve host customizations. Compare managed content with publisher payload before archival. Keep case consistent on any new copies. |
| docs/MTM_Capture_Window_v2, docs/MTM_Screenshot_Review_v3, docs/MTM_Wayfinding_Starter | Historical proposals and source snapshots. Label historical first. Move to a versioned archive or release only after locating every current dependency. Avoid active .cs copies in future documentation kits. |

## Safe sequence

1. Inventory tracked paths with git ls-files. Search for the existing solution name, starter scripts, docs paths and demo.json using git grep. Check consuming repositories separately where available. Use the current solution name throughout this delivery.
2. Stage the payload. Apply host and tool path patches together. Update the README, then run python -B eng/check-layout.py . and both verification suites. The check deliberately reports stale guidance until 06 and 07 land.
3. Verify the fixture output from a clean build. Check copied JSON against maps/demo/map.json. Remove the redundant Tests/demo.json only after confirming parity and no remaining direct readers. Preserve the output filename because TestSupport uses it.
4. Keep a history note in each old kit and point it to the new guides. Update CI, skill commands, TestHost docs and links before moving historical assets. Do not delete the only copies of examples.
5. Consider MTM_WinUI3_Library.slnx as a separate coordinated migration. Update SourceBoundaryTests.FindRepositoryRoot, scripts, CI filters, tasks, agents, developer shortcuts and this package's layout checker. Test all nine projects on a case-sensitive checkout and Windows. Keep a single authoritative solution.
6. Consider central package version management only after recording transitive dependency graphs for both adapters. Keep existing test frameworks stable. Document why assertion dependencies differ before any consolidation.

## Change control

One reversible commit per change. Never include the extracted staging folder, private captures or generated output in the implementation commit. For a failed change revert only its reviewed commit, then rerun the prior acceptance cases. Do not remove unrelated edits or migrate captures during rollback. A return to detailed activity recording requires explicit privacy review.
