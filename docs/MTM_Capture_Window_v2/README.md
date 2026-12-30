# Workflow Screenshots • Capture window refresh

Open index.html for five design previews. This is an incremental update to the already integrated toolkit. Use it in MTM_WinUI3_Library. The Receiving application already references the sibling project. Keep the installed skills and documentation.

Reviewed [library main](https://github.com/JDKoll1982/MTM_WinUI3_Library/tree/56510a6b3ad0fc71037fe6e202cfae6e4a1e68bd) and [Receiving Module_Receiving-MultiFix-Branch](https://github.com/JDKoll1982/MTM_Receiving_Application/tree/eb3840fa83374012b0ceb2c14f29a62c254de81a) on December 30, 2026.

## Apply once

Extract outside the repository. From the library root, set $kit to the extracted directory. Review local changes first. If the patch check fails, compare the three files in Library/ with the current versions and merge the changes manually. Never overwrite intervening edits. The patch and the replacement files implement the same changes.

```powershell
$kit = 'C:\Temp\MTM_Capture_Window_v2'
git status --short
git apply --check "$kit\capture-window.patch"
if ($LASTEXITCODE) { throw 'Review differences before applying' }
git apply "$kit\capture-window.patch"
if ($LASTEXITCODE) { throw 'Patch failed' }
git diff --check
git diff --stat
dotnet build .\MTM_WinUI3_Library.Workflow_Screenshots\MTM_WinUI3_Library.Workflow_Screenshots.csproj -p:Platform=x64
if ($LASTEXITCODE) { throw 'Fix build errors before launching the host' }
dotnet test .\MTM_WinUI3_Library.Workflow_Screenshots.Tests\MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj -p:Platform=x64
```

Use Windows, .NET 10 x64 and the existing Windows App SDK 2.7.0 project setup. Rebuild the sibling Receiving host in x64 and launch that build. To reverse only this patch, check git apply -R --check against the same patch before using git apply -R. Keep unrelated work intact.

## What changes

| File | Scope |
|---|---|
| Window_WorkflowScreenshots_Initialize.xaml | One workflow label, camera header, compact detection row, location card and expandable diagnostics. One scrolling body and fixed primary actions. Secondary actions sit with their context. Existing handlers remain in the unchanged code-behind. |
| ViewModel_WorkflowScreenshots_Initialize.cs | Suppress the initial blank-field error while retaining CanStart checks. Explain unavailable rules, manual mode and fallback suggestions. Show the configured relative output path. Keep full paths and rule evidence in Capture details. Avoid empty Detected text. |
| Service_WorkflowScreenshots.cs | Change the initial 600 × 480 physical pixel request to a 680 × 570 logical target using host scale and work area bounds. No change to capture timing or file operations. |

The prompt and footer use system theme resources. Windows controls the native title bar and accent. Examples illustrate typical colors, dimensions and data. The previous-run example uses extra height to show scrollable content. The review window, settings, trigger matching, persistence, deletion confirmation and Receiving project stay untouched.

## Why the attached screenshot shows missing rules

The checked branch tracks docs/Tutorial Screenshots/workflow-triggers.json with 13 workflow entries. A remote file cannot establish what the running process sees. Service_WorkflowScreenshotTriggerConfigStore combines the resolved repository root, configured output folder and file name. Its File.Exists check can report unavailable for a missing or inaccessible file. The previous UI rendered DescribeOriginLabel(null) as Detected in an otherwise empty card.

Run the read-only check under the same account as the app. Supply the local clone actually used for the build.

```powershell
& "$kit\Checks\Check-Rules.ps1" -ReceivingRoot 'C:\src\MTM_Receiving_Application'
```

Compare the reported location with Capture details. Check the current branch, uncommitted deletions, sparse checkout, settings override, MTM_WORKFLOW_SCREENSHOTS_REPO_ROOT and output folder. The check reads the selected clone and displays overrides. The application determines its actual root. A readable file in a different clone does not resolve this warning. Keep existing custom rules intact. Manual naming remains available. The visual patch does not repair local file availability.

## Acceptance checklist for the implementing agent

- [ ] Before applying, run python Checks/verify.py PATH_TO_LIBRARY from the kit. The optional checkout argument checks handler parity and applies the patch in a temporary folder. After applying, run without that argument for static checks.
- [ ] Build, run tests and record results. Verify both themes, high contrast, keyboard focus, readable toggle name, Windows scaling at 100%, 150% and 200%, small displays and long paths. Confirm the footer remains reachable and the body scrolls at 360 logical pixels wide.
- [ ] With a disposable test output, try absent rules, invalid JSON, unavailable root, automatic detection off, fallback and a valid exact match. A blank name disables Start without a red warning. Invalid nonempty names still show errors. Verify the read-only suggestion unlocks when detection is turned off.
- [ ] With test captures, verify previous run, wildcard selection, generated take name and folder preservation. Cancel the Start Over confirmation and verify the original files remain. Check actual save paths against details.
- [ ] During capture, reopen the panel. Verify Capture Now, Close without stopping, Stop Capture and pending completion recovery. Test retry and finish incomplete on separate runs. No live transactions are required.
- [ ] Compare screenshots with the previews at normal size. Confirm no truncation, overlapping buttons or misleading status labels. Return screenshots and build logs with remaining differences.

Static checks completed on the pinned source. The Windows build, PowerShell diagnostic and live UI checks remain unverified.
