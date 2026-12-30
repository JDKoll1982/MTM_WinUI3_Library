# Evidence and recovery

Run from the solution root. These commands use the kit directory and its parent. Each next creates or reopens one form under MTM_DeepSeek/.run. Do not edit the runner, manifest, expected keys or tests to bypass a failure.

## First card

1. Run `python -B MTM_DeepSeek/tools/flow.py next`. A01 inspects the installation and baseline without implementing changes.
2. Edit only the printed form, initially MTM_DeepSeek/.run/A01.json. Under results enter a distinct factual observation for every ID. Include a path or symbol, expected behavior and actual evidence. Each observation and verification summary needs at least 18 characters. Keep sensitive details out.
3. Set evidence_files to a JSON array of real repository-relative files, for example ["SpecKit_Setup.md","Directory.Build.props"]. Set verification to the exact checks, observed counts, failures or concrete baseline limitations. Leave feature_dir empty for A01 only. Do not edit status or passed_at.
4. Run `python -B MTM_DeepSeek/tools/flow.py finish A01`. This reruns the setup check. Then run next.

## Implementation card

Example for A02. Substitute the actual repository-assigned directory and current ID. Only after the real spec, plan and tasks exist, run the following.

```powershell
python -B MTM_DeepSeek/tools/flow.py bind A02 specs/NNN-repo-maintenance
```

NNN is a placeholder for the generated number. Binding verifies the Constitution Check marker and a distinct Spec Kit task line for every local check. Bind before implementing. Keep original T numbers in the feature. Do not paste the same command result into several fields.

For A02, preview and check the additive files using these commands from repository root.

```powershell
python -B MTM_DeepSeek/tools/stage.py .
python -B MTM_DeepSeek/tools/stage.py . --check-patches
```

After comparing the additions use `python -B MTM_DeepSeek/tools/stage.py . --apply` to add new files. It refuses conflicting files. If a target differs, preserve current work and manually merge only required additions. Review each patch with git apply --check before applying it individually. A02 uses 06 and 07. No script applies patches. Treat drift as a manual port with tests. Keep the generated Spec Kit tree separate.

For all cards update the active form as work proceeds. Include focused test names, edge cases, actual outputs and affected paths. Add an observation in views for every linked PNG. On Windows or hardware cards supply device_result with real device configuration, outcome and limitations. On H03 include the words AC11 partial in verification.

Check off each real tasks.md line only after its proof passes. Run `python -B MTM_DeepSeek/tools/flow.py finish A02` then next. The runner repeats selected local gates. The final checkbox of any real feature also requires a verification report. For earlier cards in a shared feature, leave the remaining tasks unchecked.

## Feature report

Write specs/<actual-feature>/mtm-verification.md. Begin each of the four lines below with the exact label. Use PASS only after the corresponding installed check passed. Replace the description with the real report location and result. Never copy examples as evidence.

```text
verify-tasks: PASS <observed task count and phantom completion report>
verify.run: PASS <acceptance coverage result and report path>
review.run: PASS <reviewed diff and disposition of findings>
tdd.verify: PASS <test list evidence and result>
```

A failed or unavailable review stays open. For documentation changes record the verifier's actual applicable outcome. Add screenshots or manual observations by view ID using synthetic data only. Record all exceptions and any non-applicable requirements with their justification. No fake evidence.

## Recovery commands

- `python -B MTM_DeepSeek/tools/flow.py status` lists verified, open and blocked cards.
- `python -B MTM_DeepSeek/tools/flow.py block H04 "Approved receiver unavailable. Repeat on the field device."` preserves the form and allows unrelated cards.
- `python -B MTM_DeepSeek/tools/flow.py reopen H04` invalidates dependent receipts too. Existing observations remain for rechecking. Replace stale evidence before re-verifying.
- `python -B MTM_DeepSeek/tools/flow.py audit` checks every card, dependency, evidence file, checkbox and report. Missing downstream work intentionally returns nonzero. Integrate approved local feature changes before the final audit so all referenced files exist together.

The kit is a coverage tracker, not a trust boundary. It cannot independently judge a manual observation, an approval or the quality of a report. Do not use copied receipts after reverting code. Repeat acceptance on the integrated tree.
