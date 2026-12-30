## Choose a library

| Library | Start here | Desktop target | Run from repository root |
|---|---|---|---|
| Factory Wayfinding | [Map, host and operator guide](docs/factory-wayfinding/README.md) | x64, declared minimum 19041 | ./eng/verify-libraries.ps1 -Library Wayfinding |
| Workflow Screenshots | [Capture, review and privacy guide](docs/workflow-screenshots/README.md) | x64, declared minimum 17763 | ./eng/verify-libraries.ps1 -Library Screenshots |

The combined solution is MTM_WinUI3_Library.Workflow_Screenshots.slnx. Run both suites with ./eng/verify-libraries.ps1 -Library Both. Native device results require a separate record. Historical starter packages under docs are reference material. Use the active project folders and eng scripts for current work.
