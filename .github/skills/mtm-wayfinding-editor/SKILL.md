---
name: mtm-wayfinding-editor
description: Author, validate and commission offline factory floor maps, checkpoints, graph edges and beacon bindings.
---

# mtm-wayfinding-editor

Read docs/factory-wayfinding/README.md and the applicable instructions under .github/instructions.
For historical requirements see docs/MTM_Wayfinding_Starter/docs. Treat current production projects,
the actual host and their tests as implementation evidence. Run commands from the repository root.
Preserve existing user work. Keep process-local position out of saved maps and capture evidence.

1. Work in a draft with a synthetic or authorized plan. Confirm physical dimensions, origin, orientation, reference points and floor identity before placement.
2. Use the Factory_Wayfinding.Cli import command on a disposable draft. Validate identity, bounds, walkable approaches and token uniqueness. Reject external resources. Keep existing published maps unchanged.
3. Test closures and approach connectivity from every checkpoint. Walk review candidates with authorized site personnel. Record ambiguous beacon assignments and unresolved errors.
4. Verify save conflict, interruption, cancel and reopen. Produce a revision diff with validation output, path review coverage and rollback plan. Keep publishing separate from draft work.

Return changed paths, acceptance IDs, commands with observed outcomes, remaining blockers and the next incomplete check. Do not publish, push or enable live tracking as part of this skill.
