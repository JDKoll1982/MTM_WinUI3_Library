# Feature Specification: Isolated capture testing laboratory

## Overview
Provide a disposable synthetic x64 Workflow Screenshots test host separate from production projects, registered in the combined solution, and deterministic Core test fixtures for capture, settling and video work.

## User Scenarios & Testing
1. A developer launches the capture lab and exercises the real title-bar button, synthetic form, protected field, dropdown, flyout, secondary preview, manual/final step reporting and simulated write failure.
2. All files produced by the lab land in a unique private temporary root and are cleaned up when the host closes.
3. Core tests use controllable clock, frame source, media sink and temporary directory fixtures.

## Requirements
- **A03.01**: Create a disposable synthetic x64 host separate from production projects, register it in the solution and keep original projects reachable.
- **A03.02**: Provide main window, secondary preview, popup, dummy non-sensitive form, protected control, manual step and simulated write failure; route all files into a private temporary root.
- **A03.03**: Use reference/gitignore.fragment selectively; verify fictional output is ignored with git check-ignore; never remove tracked user files.
- **A03.04**: Build the host and provide reproducible launch instructions; include controllable fake clock, frame source, media sink and temporary filesystem fixtures for Core tests.

## Success Criteria
- The TestHost project builds in Release x64 with zero warnings/errors and launches without a startup error.
- Solution still contains all nine original projects plus the new TestHost.
- Screenshots tests pass with new fixture tests; layout check passes.
