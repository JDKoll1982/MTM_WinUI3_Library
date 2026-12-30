# Screenshot acceptance crosswalk

IDs follow the 13 bullets under Acceptance Criteria in the supplied Markdown. They identify required verification work. They do not indicate that the code is already implemented.

|ID|Expected outcome|Cards|Views|
|---|---|---|---|
|AC01|Idle-only context menu and manager|C01 C07 C08 H01|03 04|
|AC02|All management operations, atomic rename, step editing, deletion and metadata consistency|C01–C08 F05 H01|04 05 09–14|
|AC03|Append without altering existing captures|C06 D01 D03 H01|04 26|
|AC04|Remembered mode, silent H.264 30 fps and v2 metadata|B01 B03 F01 F02 H02|01 16|
|AC05|First eligible event, transport and all stop paths|F01 F04 H02|07 15 16 27|
|AC06|New host windows and deterministic return|F03 H02|07 08 28|
|AC07|Remove detection APIs and green status while retaining actual capture|B02 B03 H01|01 02 03 26|
|AC08|Read and migrate legacy settings|B02 B03|02|
|AC09|Five matching frames, bounds, warning and independent cancellation|E01 E02 S07 H01|26|
|AC10|DWM-like popup edges with dark content preserved|E03 F03 H01|28|
|AC11|Partial by design. Approved semantic actions and redacted commits only|D01 D02 D03 H03|08|
|AC12|Deduplicated control descriptors and valid short references|D01 D02 C06 H03|08|
|AC13|Solution and both test suites, integration checks and final reconciliation|R02 Z01 Z02|All relevant views|

Scope exclusions remain in the supplied spec. Video review, transcoding, audio capture, webcam use, remote services and editing raw pixels are outside this delivery. The old 28 improvements are traceable in checks.csv under Legacy.
