# stable-captures

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are B02 D01. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [E01 · Define settled-frame policy in Core](../tasks/E01.md)

- E01.01 Write deterministic tests using fake time and frames before changing capture. Compare consecutive frames using changed pixels divided by all pixels. Equality at 0.05 percent passes. Separate stability from existing saved-frame threshold.
- E01.02 Count first frame as one. Four matching comparisons make five frames. Reset to one on difference or resize. Keep only needed state. Never serialize candidates.
- E01.03 Stop on first of five matching frames, 10 seconds or 20 attempts. Use last valid candidate on timeout. Handle zero valid candidates explicitly. Test delay 100, 700 and 5000 ms.
- E01.04 Run tools/check-vectors.py and port its boundary vectors to xUnit. Add independent windows, cancellation, late callbacks and simultaneous limits.

### [E02 · Integrate automatic capture only](../tasks/E02.md)

- E02.01 Wait the configured delay before every sample. Maintain per-window generation and cancellation. New genuine UI activity restarts that window only. Poll observations of the settling animation must not continually reset the deadline.
- E02.02 Apply existing minimum-change comparison to the final candidate only. Keep the interactive exception for checkbox, toggle, selection and popup changes. Maintain duplicate suppression.
- E02.03 On timeout log a warning and submit the last candidate to the same filter. Never publish intermediate frames or save after Stop. Avoid holding the global capture gate during delays.
- E02.04 Prove SessionStart, WorkflowStep and Manual still take one sample. Verify filter suppression, interactive exception, timeout warning, generation race and other-window independence.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

E02 design references · [26-live-screenshots](../ui/26-live-screenshots.md)
