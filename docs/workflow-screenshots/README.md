# Workflow Screenshots • host and operator guide

Use the x64 WinUI adapter with the host's compatible Windows SDK. Its declared minimum is 17763. Reference the adapter project and register once at the composition root.

```csharp
using MTM_WinUI3_Library.Workflow_Screenshots.Infrastructure;
services.AddWorkflowScreenshots(options => options.AppName = "Training host");
```

Resolve IService_WorkflowScreenshotService. Assign it to WorkflowScreenshotTitleBarButton.Service and call Attach(this) on the UI thread after the host window content exists. Resolve View_WorkflowScreenshots_Settings through DI. Check the registration status of all hotkeys and keep an on-screen alternative available. Use static, non-sensitive names in host notifications.

## Capture a training workflow

1. Use a synthetic account and fictional entries. Close unrelated dialogs. Verify the title-bar status and destination in the initialize window. Choose a fresh name. Start over can delete the existing workflow folder.
2. Start the session. Trigger a normal step, popup and secondary window. Use Capture Now for a manual frame. The default hotkeys are Ctrl+Shift+F9 for manual capture and Ctrl+Shift+F10 for start or stop. Check settings for overrides.
3. In a guided workflow have the host await NotifyWorkflowStepAsync for meaningful actions. Mark the last step complete only when the result is visible. Stop without final completion leaves an incomplete run. If the last capture fails, retry or keep it incomplete.
4. Open previous run. Inspect annotated images first. Original can contain private information. Resolve missing frames, alt text, privacy disposition and blocking issues. Save the review separately. Verify that reopening preserves choices and that editing raw pixels invalidates the affected choice.
5. Use the [annotation contract](../annotation-spec.md) and the approved renderer for output. Review every rendered frame at final scale. Share only individually approved outputs. Keep raw PNGs, activity, review metadata and manifests private.

## Version 2 rollout checklist

Confirm availability against the installed build. Until implementation and Windows checks pass, the following are target behaviors.

- Name each workflow explicitly. Automatic capture on UI changes remains independent. The default delay is 700 ms. Wait for five matching frames, bounded by ten seconds or twenty attempts.
- When idle, right-click the title-bar button or press Shift+F10. Select an existing workflow or Manage workflows, which opens the library-owned management window with every workflow, its detail pane and the management commands (Delete… isolated at the left and Resume capture as the primary action). Editing steps changes filenames and metadata while preserving image bytes. Resume appends only to screenshot workflows. Confirm the exact folder before deletion.
- Choose Screenshots or Video. Video arms first. Use Capture Now, then perform a host action to begin. Pause excludes elapsed time. Stop finalizes one silent MP4. To record again start a new take. Video does not use image review.
- Manifest v2 retains legacy screenshot reads. Activity v2 references local controls.json descriptors. Reviewers resolve short IDs and distinguish redaction from missing evidence. Keep both sidecars private. Host events remain available after sanitization. Never assume screen pixels are safe to share.

Run `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots` (all gates locally; CI is not hosted remotely) and exercise the interactive Windows host separately. Record actual supported features before publishing this guide.

## Synthetic capture test host

The disposable x64 capture lab is `MTM_WinUI3_Library.Workflow_Screenshots.TestHost`. Build and launch it from the repository root:

```powershell
dotnet build MTM_WinUI3_Library.Workflow_Screenshots.TestHost/MTM_WinUI3_Library.Workflow_Screenshots.TestHost.csproj -c Release -p:Platform=x64
dotnet run --project MTM_WinUI3_Library.Workflow_Screenshots.TestHost/MTM_WinUI3_Library.Workflow_Screenshots.TestHost.csproj -c Release -p:Platform=x64
```

The host mounts the real `WorkflowScreenshotTitleBarButton`, resolves `IService_WorkflowScreenshotService` through `AddWorkflowScreenshots`, and routes every write to a unique per-launch temporary root under `%TEMP%\MTM_WinUI3_Library\Workflow_Screenshots_TestHost\{guid}\captures`. The root is deleted when the host closes. Use static fictional values only.

The page provides a fictional rack field, a protected test field whose value is never displayed or logged, a dropdown, a flyout, a secondary preview window, manual and final workflow-step reporting, and a simulated write-failure switch. Core tests use the deterministic `TestTimeProvider`, `TestFrameSource`, `TestMediaSink` and `TempDirectory` fixtures under `MTM_WinUI3_Library.Workflow_Screenshots.Tests/TestSupport`.
