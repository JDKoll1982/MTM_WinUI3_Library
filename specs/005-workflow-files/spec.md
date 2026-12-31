# Feature Specification: Safe workflow discovery and management operations

## Overview
Expose a single shared command layer for workflow management operations (list, resume, rename, delete, step edit, details, review) through the service, with safe discovery under the resolved output root and writer locking by output root.

## Requirements (C01)
- **C01.01**: Expose list, resume, rename, delete, step edit, details and review operations through `IService_WorkflowScreenshotService`. Use one shared command layer (`Service_WorkflowScreenshotWorkflowCommands`) for menu, manager and programmatic callers.
- **C01.02**: List folders from the resolved output root sorted by name; include mode, status, step/video count, last activity, notes, path and sidecar file names. Handle missing or malformed data as visible diagnostics.
- **C01.03**: Reject path escape, unexpected linked folders and unowned destructive targets. Lock by output root across writers. Recheck busy state at execution, including armed, paused and finalizing session states.
- **C01.04**: Test two callers racing Start and Rename, an inaccessible output directory, empty list and a legacy run. No management writes while a session is active.

## Success Criteria
- Service list returns sorted summaries and visible diagnostics for legacy, malformed, linked or inaccessible data.
- Management commands are serialized per output root by an in-process semaphore plus a cross-process lock file.
- Destructive operations refuse unowned folders, path escapes and active sessions without touching files.
- Full Screenshots suite passes and build is warning-free.
