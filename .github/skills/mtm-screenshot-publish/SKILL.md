---
name: mtm-screenshot-publish
description: Prepare, test and push versioned shared screenshot skills from the WinUI library to explicitly authorized consumer repositories.
---

## Release workflow

1. Work in the library. Treat payload/ as the shared source. Keep each skill directly beneath it with a lowercase folder matching its front matter. Include only distributable text files. Never copy host screenshots, manifests, user paths, credentials or Receiving rules. Keep tests next to each skill. Add new skills here when the renderer, capture API or review workflow changes.
2. Compare the latest CLI, models, renderer and tests with the payload. Record the minimum library revision, compatibility and migration notes in the release PR. Bump major for breaking instructions, minor for added skills, patch for fixes. Run each payload test with python -B, then python -B scripts/test_publish.py from this directory. This uses a temporary local bare remote.
3. Build a table of explicitly selected consumers with clone, expected origin, base branch and referenced library version. Search for ProjectReference or PackageReference in tracked projects. Check actual compatibility and audience manually. A matching string is only a first filter. Exclude unrelated repos and skip incompatible hosts. Use trusted checkouts only. Verify origin with git remote -v and fetch the approved base with git fetch origin before planning.
4. From this skill folder run the following with the actual values for each selected repo. Python 3.10+ and Git required. Keep credentials in Git's credential manager.

```powershell
python -B scripts/publish.py C:\src\Host https://github.com/OWNER/Host.git main 1.0.0
```

5. Inspect the diff and base SHA. The default makes a temporary detached worktree and removes it. Existing Skills casing is honored. An unmanaged folder or local edits stop the release. Compare manually and preserve host customizations in a companion skill. Never manufacture a lock to silence a conflict. Skills removed from payload remain installed until a separate retirement review.
6. Only with explicit distribution authorization, rerun the reviewed command with --push after verifying the same base and payload. This creates mtm/screenshot-skills-v1.0.0 on that origin. Check git ls-remote against the printed commit. Never force push or merge automatically. If authorized, open a PR against the selected base listing version, affected skills, checks and migration. Record each outcome and retry failures independently. For rollback close the unmerged PR or revert its merge via reviewed PR. Never delete the user's local work.
