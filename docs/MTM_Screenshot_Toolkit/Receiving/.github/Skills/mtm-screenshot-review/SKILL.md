---
name: mtm-screenshot-review
description: Independently audit a staged MTM screenshot tutorial before publication or after updating shared screenshot skills.
---

Work from the current consumer root. Read the local workflow instructions and confirm the referenced CLI supports the submitted schema. Use the shared mtm-screenshot-annotate checks and the real CLI validate and render against a new empty staging folder. Run python -B scripts/review.py WORKFLOW SPEC STAGE from this skill directory with absolute paths. It checks the exact deliverable set and output dimensions using PNG headers. It cannot evaluate content.

Review the actual rendered sequence in order with the manifest hidden. Write down the task you think each image teaches. Compare those notes to the intended action, alt text and observed next state. Flag any mismatch, skipped prerequisite, irreversible choice without warning, ambiguous numbering or false completion. Reconcile skipped frames against the manifest. Return to the original when a frame looks like a duplicate.

Inspect every output at full and delivery size. Reject exposed identifiers, visible values inside zooms, masks that miss edges, impossible instructions, clipped controls, text collisions and hidden confirmation choices. Verify each highlighted control is enabled when the instruction says to select it. Check keyboard users can follow the visible label. Keep raw captures and manifests out of public export. For any failure record source filename, problem, correction, owner and retest result. Re-render from JSON and repeat. Approve only after recording CLI version or library revision, image count, review scope and remaining limitations.
