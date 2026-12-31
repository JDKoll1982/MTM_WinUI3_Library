# Feature Specification: Versioned manifest and capture modes

## Overview
Extend the Workflow Screenshots manifest to schemaVersion 2 with explicit captureMode (screenshots default, video optional), optional notes, and video metadata, while preserving v1 compatibility and screenshot naming.

## Requirements (B01)
- **B01.01**: Add captureMode with screenshots default, optional notes and video metadata; write schemaVersion 2; provide controls and MP4 paths without disturbing screenshot names.
- **B01.02**: Read a v1 fixture with no mode as screenshots and preserve v1 steps, ancillary metadata and annotation compatibility; reject unsupported future versions clearly.
- **B01.03**: Assert exact JSON names and casing, UTC timestamps, duration units, empty video steps and no PNG folders for video; validate impossible mixed states.
- **B01.04**: Make opening existing files read-only; upgrade during an explicit write only; test round-trip and unsupported schema diagnostics.

## Success Criteria
- Manifest round-trips v2 screenshots and video metadata with exact camelCase names.
- v1 files load unchanged as screenshots and upgrade only when saved.
- Invalid mixed states and future schema versions throw clear WorkflowScreenshotManifestException diagnostics.
- Screenshots test suite passes with no regressions.
