---
applyTo: "*.slnx,Directory.Build.*,**/*.csproj,eng/*.ps1,README.md"
---
# Shared library maintenance

Inspect the combined solution and current project references before changing paths. Keep the two libraries independent. Preserve x64, nullable and inherited build settings. Do not raise the screenshot minimum OS simply to match the map adapter. Validate CLI content paths and TestHost fixtures from a clean output directory. Check host ProjectReference consumers before moving project folders.

Keep production dependencies outside docs. Document the tested revision and separate supported APIs from future features. Maintain existing shared attach, verify and publish skills. Test changed skill scripts against disposable fixtures. CI runs locally only: run eng/verify-ci.ps1 (layout contract, Spec Kit setup check when the specify CLI is installed, then eng/verify-libraries.ps1 -Library Both) on Windows. Report commands and any incomplete checks. Never copy employee captures into repository examples or commit generated bin, obj and scratch results.
