# MTM Workflow Screenshots • Review window v3

Open index.html after extraction. The offline design study uses sample decisions and one masked figure from the earlier Receiving toolkit. Try clearing the alt text, selecting another frame, and closing with unsaved changes. Demo saves last only until page reload. The native patch contains additional controls. See Review.md for findings, tradeoffs and acceptance checks.

## Scope and version

The target is [MTM_WinUI3_Library main](https://github.com/JDKoll1982/MTM_WinUI3_Library/tree/56510a6b3ad0fc71037fe6e202cfae6e4a1e68bd). The [Receiving integration](https://github.com/JDKoll1982/MTM_Receiving_Application/tree/eb3840fa83374012b0ceb2c14f29a62c254de81a) references that sibling project. Both heads were unchanged from the v2 review. The v3 review patch is independent of the v2 capture setup. Optional-v2 contains the prior capture patch for teams that have not applied it. Skip it when already installed. The current package leaves Receiving, trigger configuration, database behavior and installed skills alone.

## Apply from the library checkout

Extract the package outside the solution. Review the diff and any local changes first. In PowerShell, set $kit to the folder containing this README. Python 3.10+ and Git support the optional preflight. Use .NET 10 x64 on Windows for the build and tests.

```powershell
$kit = 'C:\Temp\MTM_Screenshot_Review_v3'
git status --short
git rev-parse HEAD
python "$kit\Checks\verify.py" (Get-Location).Path
if ($LASTEXITCODE) { throw 'Compare changes with the pinned base before continuing' }
git apply --check "$kit\review.patch"
if ($LASTEXITCODE) { throw 'Resolve patch differences before continuing' }
git apply "$kit\review.patch"
if ($LASTEXITCODE) { throw 'Patch failed' }
git diff --check
git diff --stat
& "$kit\Checks\Verify-Windows.ps1" -LibraryRoot (Get-Location).Path
```

Library/ contains the six resulting source files at repository-relative paths for manual comparison. Choose the patch or a reviewed manual merge. Applying both can overwrite your changes. Rebuild the sibling Receiving application in x64 and launch that build. If rollback is needed, run git apply -R --check "$kit\review.patch" and only after a clean check run git apply -R "$kit\review.patch". Keep separate changes intact.

## Prompt for the library agent

Review the pinned changes in review.patch against the current branch. Preserve any newer work. Apply only the v3 review changes, build the WinUI project, run the review tests and full suite, then rebuild the sibling Receiving application. Use disposable copies of documentation folders for the acceptance checklist in Review.md. Record the exact commands and outcomes. Verify raw file hashes before and after opening Review. Capture both themes and a narrow layout with synthetic data. Correct any build or UI issues and report unresolved issues. Do not publish, push, or run live transactions.
