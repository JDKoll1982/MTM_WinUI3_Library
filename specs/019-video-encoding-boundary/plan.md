# Implementation Plan: Windows video encoding boundary

## Summary

Give the verified Core video session a real encoder: one adapter in the WinUI library implements the existing `IService_WorkflowScreenshotVideoEncoder` with the Media Foundation sink writer and the built-in H.264 encoder, writing one silent MP4 at 30 frames per second. A frame is copied into a pooled buffer and offered to a queue four frames deep without waiting, and a dedicated worker thread drains it, so a slow encoder drops frames and counts them instead of stalling the interface. The worker fixes one even canvas on the first frame, fits every later frame into it with padding, stamps each sample from its own active-time clock, and writes to a private staged name that is moved onto the take's final path only after a successful finalize. No package is added: the Media Foundation calls and COM declarations are local interop in the adapter, and the sink sits behind an internal seam that a test replaces with a fake.

## Project Structure

```text
MTM_WinUI3_Library.Workflow_Screenshots/
  Services/
    Service_WorkflowScreenshotVideoEncoder.cs          # new: encoder adapter, bounded queue, worker, clock, staging
    IService_WorkflowScreenshotVideoSink.cs            # new: replaceable sink seam
    Service_WorkflowScreenshotVideoMfSink.cs           # new: sink writer, media types, samples on Windows
  Helpers/
    Helper_WorkflowScreenshotMediaFoundation.cs        # new: MFStartup lifetime, P/Invokes and MF constants
    Helper_WorkflowScreenshotMediaFoundationInterop.cs # new: COM interface declarations
    Helper_WorkflowScreenshotVideoCanvas.cs            # new: even canvas, aspect fit and padding
  Infrastructure/
    ServiceCollectionExtensions.cs                     # changed: register the encoder
MTM_WinUI3_Library.Workflow_Screenshots.Core/
  Models/
    Model_WorkflowScreenshotVideoSession.cs            # changed: additive dropped and duplicated counts
MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/
  Unit/
    Service_WorkflowScreenshotVideoEncoderTests.cs     # new: fake sink, pipeline, timestamps, failures, disposal
    Helper_WorkflowScreenshotVideoCanvasTests.cs       # new: even canvas, fit, padding, translucent source
```

**Structure Decision**: the adapter, its sink seam and three small helpers sit in the WinUI library beside the other Windows services; the only Core change is two `init` properties on the existing encode result; the tests go in `Workflow_Screenshots.WinUI.Tests`, which already references the library and already has `InternalsVisibleTo` access to it, so the fake sink needs no public surface. The session, the manifest, the take naming and the capture path are not touched.

## Call paths

```calls one take opens and finalizes the Windows encoder
  NotifyHostActionAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs:375
    InitializeAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/IService_WorkflowScreenshotVideoEncoder.cs:12
+     Service_WorkflowScreenshotVideoEncoder **new** @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoEncoder.cs
+       Service_WorkflowScreenshotVideoMfSink **new** @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoMfSink.cs
+       Helper_WorkflowScreenshotMediaFoundation **new** @ MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotMediaFoundation.cs
```
note: the session already calls initialize, append, complete and abort; the adapter plugs in behind that contract and nothing in the session changes.

```calls one frame crosses the bounded hand-off
  AppendFrameAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs:487
    AppendFrameAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/IService_WorkflowScreenshotVideoEncoder.cs:17
+     IService_WorkflowScreenshotVideoSink **new** @ MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotVideoSink.cs
+       Helper_WorkflowScreenshotVideoCanvas **new** @ MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotVideoCanvas.cs
      Decode() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Helpers/Helper_WorkflowScreenshotBitmap.cs:7
```
note: the caller's array is copied before it is queued and is never read again after the call returns; the worker owns the copy.

```calls the library hands out the adapter through one registration
  AddWorkflowScreenshots() @ MTM_WinUI3_Library.Workflow_Screenshots/Infrastructure/ServiceCollectionExtensions.cs:17
+   Service_WorkflowScreenshotVideoEncoder **new** @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoEncoder.cs
~   Model_WorkflowScreenshotVideoEncodeResult @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotVideoSession.cs:103
```
note: the dropped and duplicated counts are additive init properties, so the positional constructor and the existing test fake stay as they are.

## Code pins

```csharp sketch MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoEncoder.cs hl=1-3
slot = (long)(activeMs / framePeriodMs);
if (slot <= lastSlot) slot = lastSlot + 1;
duplicates = slot - lastSlot - 1;
```
pin 1 `activeMs / framePeriodMs`: the sample time is a slot index on the adapter's own active clock, and a silence between frames is credited at most two frame periods, so a pause adds no time.
pin 2 `lastSlot + 1`: a stalled or backwards clock still moves the sample one slot forward, so no timestamp repeats or steps back.

```csharp sketch MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoEncoder.cs hl=1-3
var buffer = ArrayPool<byte>.Shared.Rent(framePng.Length);
Buffer.BlockCopy(framePng, 0, buffer, 0, framePng.Length);
if (!queue.Writer.TryWrite(new QueuedFrame(arrival, buffer))) { Interlocked.Increment(ref dropped); ArrayPool<byte>.Shared.Return(buffer); }
```
pin 2 `Buffer.BlockCopy`: the caller's array is copied once on the calling thread, so the copy alone passes into the queue.
pin 3 `TryWrite`: a full queue never waits; the copy is dropped, counted and returned, and the call returns at once.

## States

```states the encoder take
Idle: No take is open; nothing native is allocated. (start)
Ready: InitializeAsync has started the worker; the sink is not open and no canvas is fixed.
Writing: The first frame fixed the canvas, the sink is open on the staged file and the queue is draining.
Failed: A sink call or a decode failed; the error waits to be reported by CompleteAsync.
Disposed: The adapter was disposed; no further take can open. (final)
Idle -> Ready: InitializeAsync
Ready -> Writing: the first frame fixes the canvas and opens the sink
Writing -> Failed: the sink throws on write or finalize
Ready -> Failed: the first frame cannot be decoded or the sink refuses to open
Writing -> Idle: CompleteAsync finalizes the staged file and moves it to the final path
Failed -> Idle: CompleteAsync reports the error and releases everything
Ready -> Idle: CompleteAsync with no frame, or AbortAsync
Idle -> Disposed: DisposeAsync, from any state, once
grid:
Idle | Ready | Writing | Failed
Disposed | . | . | .
```
note: AbortAsync from any open state returns to Idle with the staged file deleted and nothing at the final path.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS — the adapter and its sink live in the WinUI library and are registered in `AddWorkflowScreenshots`; the only Core change is two `init` properties on an existing record, carrying no COM, WinUI or Media Foundation type. |
| II. Naming and Namespace Discipline | PASS — `Service_WorkflowScreenshotVideoEncoder`, `IService_WorkflowScreenshotVideoSink`, `Service_WorkflowScreenshotVideoMfSink`, `Helper_WorkflowScreenshotMediaFoundation`, `Helper_WorkflowScreenshotVideoCanvas`; file-scoped namespaces match the folder; both test classes are named after the type they pin. |
| III. WinUI 3 View Purity | PASS — no XAML, code-behind, view or view model change; encoding runs on its own worker thread with no interface-thread hand-off. |
| IV. Offline, Local-Only and Privacy Safe | PASS — frames stay in memory, the staged file sits in the take's own folder, nothing goes off the machine, and raw captures and manifests are untouched. |
| V. Test-Backed Behaviour | PASS — xUnit with FluentAssertions in `Workflow_Screenshots.WinUI.Tests` drives the adapter through a fake sink and a fake clock with no encoder present; the session's existing tests keep passing unchanged. |
| VI. Small, Complete, Documented Surfaces | PASS — new public members carry XML docs, the encoder contract keeps its name and members, the result only gains two `init` properties, no package is added, and the narrative spec already describes this output so it stays as it is. |
| VII. Build and Platform Constraints | PASS — .NET 10, x64 only, no new package, zero new warnings, verified locally with `pwsh -NoProfile -File eng/verify-ci.ps1`. |

MTM-CONSTITUTION: PASS
