# Progress · 2026-11-30

| Milestone | Evidence |
|---|---|
| Transport and tag research | Source links and open questions in research.md |
| CLI, executable and offline tests | Built on Windows. Local scan returned zero matching present USB nodes. |
| USB exchange | 2026-11-30 hardware run: MI_01, Microsoft WinUSB, bulk IN 82 / OUT 02 (hex). Firmware 2.1.4 replied with 20 bytes, NFC status with 69 bytes, both ACK F8. |
| RF initialization, detection, UID and memory | Awaiting traces and physical tests |
| Reversible tag writes | Pending verified reads, protection decoding and blank-tag baseline |
| File processing | Structural checks and optional external strict verifier implemented. Authentic key/dump verification not exercised. |
| Integrated writes, console acceptance, GUI | Pending hardware milestones |

Next observation: run compare with a blank NTAG215 and report the three operator-labelled phases. Record even unsuccessful replies and driver binding. No irreversible operation approved or attempted. CI workflow is prepared for GitHub. Remote execution and release publication have not occurred.
