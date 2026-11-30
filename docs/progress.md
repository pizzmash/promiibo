# Progress · 2026-11-30

| Milestone | Evidence |
|---|---|
| Transport and tag research | Source links and open questions in research.md |
| CLI, executable and offline tests | Built on Windows. Local scan returned zero matching present USB nodes. |
| USB exchange | Implemented experimental firmware and NFC status queries. Requires a connected, accessible Pro 2. |
| RF initialization, detection, UID and memory | Awaiting traces and physical tests |
| Reversible tag writes | Pending verified reads, protection decoding and blank-tag baseline |
| File processing | Structural checks and optional external strict verifier implemented. Authentic key/dump verification not exercised. |
| Integrated writes, console acceptance, GUI | Pending hardware milestones |

First required observation: run the no-tag USB session in testing.md. Record even unsuccessful replies and driver binding. No irreversible operation approved or attempted. CI workflow is prepared for GitHub. Remote execution and release publication have not occurred.
