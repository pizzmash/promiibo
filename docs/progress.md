# Progress · 2026-11-30

| Milestone | Evidence |
|---|---|
| Transport and tag research | Source links and open questions in research.md |
| CLI, executable and offline tests | Built on Windows. Local scan returned zero matching present USB nodes. |
| USB exchange | 2026-11-30 hardware run: MI_01, Microsoft WinUSB, bulk IN 82 / OUT 02 (hex). Firmware 2.1.4 replied with 20 bytes, NFC status with 69 bytes, both ACK F8. |
| RF initialization, detection, UID and memory | Detected physical tags and verified 540-byte reads from a blank tag and an amiibo via USB. |
| Reversible tag writes | Single-page and two-page markers restored with full-image comparisons; restored after operator-reported USB reconnect. |
| File processing | Operator-selected BIN passed strict authentication with its supplied key. Target-UID preparation tested with synthetic inputs; physical target comparison pending. |
| Integrated writes, console acceptance, GUI | Japanese Windows GUI and read-only preparation available. Integrated amiibo writes and console acceptance pending. |

USB compare on firmware 2.1.4 returned nine identical 61-byte status payloads across baseline, tag placed and tag removed (three samples per phase, 69 bytes including header, ACK F8). No tag transition was observable in this experiment. Next milestone: establish USB NFC session initialization and polling from a known-good wired Pro 2 transaction. BLE scanning is optional. Record even unsuccessful replies and driver binding. No irreversible operation approved or attempted. CI workflow is prepared for GitHub. Remote execution and release publication have not occurred.

The subsequent USB discovery run on firmware 2.1.4 acknowledged 01/03 and 01/04 with F8. All sixteen 01/05 queries returned 69 bytes, with state 00 or 01. Final stop was acknowledged. No tag-bearing state was observed; tag placement was not independently controlled in that run. The operator then held a blank tag over the logo. At 10:09:45 UTC the first status poll reported a tag with a seven-byte UID, followed by an acknowledged stop. No UID value or memory contents were logged. Chip type, capacity and protection remain unverified.

The inspect command is built. Synthetic tests covered the 600-byte framed response and UID mismatch. A USB run with no tag observation exited before read initiation. A positive run on a physically presented blank tag is required.

Placed-tag inspect on firmware 2.1.4 detected the tag and accepted read initiation. Operation status progressed from 02 00 to repeated 07 48 until timeout. Final stop was acknowledged; zero buffer chunks were requested. The meaning of 07 48 is unresolved. The inspect-header experiment keeps the zero-UID read selector and changes only the range list to pages 00-03. It checks 16 bytes against discovery UID and check bytes if the operation completes.

The operator placed the same blank tag for inspect-header. At 10:20:58 UTC the controller reported a seven-byte UID, then operation state 02 00 followed by 07 48 in all 19 remaining polls. Stop was acknowledged. Neither the four-page nor the 135-page run reached 04 00 or requested a buffer chunk. Shrinking the range did not resolve the failure. Chip identity, memory contents and lock state remain unknown.

A useful positive control, if available, is an amiibo known to scan on this console. Repeat the original read-only inspect on the same USB setup. A successful control would narrow the difference to the tag or the controller's handling of that tag; failure of both would warrant comparison of the controller setup and command framing with a known-good host. The reference transaction used a physical amiibo and a USB-to-BLE bridge. Neither result alone decodes 07 48.

The operator presented the amiibo control. The same USB full-range request reached 04 00 after 02 00; the first buffer request returned 100 bytes with ACK F8. The previous parser expected 81 bytes for the first response and stopped before copying any data. The original capture omitted the chunk fields, so its declared length and any padding remain unknown. The parser now bounds each copy by the declared length, actual transfer length, remaining buffer and final flag. A repeat with the control is needed to validate the complete image.

At 10:24:30 UTC on firmware 2.1.4, inspect completed on the same physical amiibo control. Seven USB transfers returned six 89-byte chunks and one 66-byte final chunk. The reconstructed 600-byte buffer contained the expected range echo and 540 bytes of tag pages. The discovery UID matched both returned representations and both check bytes passed. The final stop was acknowledged. The blank-tag 07 48 result remains unresolved. No tag write occurred.

The next blank-tag experiment is inspect-blank on firmware 2.1.4. It changes only the read password-mode field versus the earlier full-range request. Synthetic tests exercised both modes end to end. Physical readback in plain mode is pending.

At 10:28:58 UTC inspect-blank on firmware 2.1.4 returned all 540 tag bytes, UID matched and both check bytes passed. CC matched E1 10 3E, static and dynamic lock fields were zero, and AUTH0 was FF. Final scan stop was acknowledged. This was the same operator-provided blank used for the 07 48 figure-mode runs. A chip version response and physical write have not been observed.

Next physical test: check-blank reads two independent sessions, compares the entire page images including UID and checks the initial trial profile in memory. It does not send a write command.

At 10:32:09 UTC check-blank returned two identical 540-byte snapshots, both with the empty trial profile. Stop was acknowledged after each scan. Next experiment: probe-prepare compares a UID-bound single-page result with page 03 of a checked blank baseline, then compares a fresh 540-byte read.

At 10:34:45 UTC probe-prepare on the operator-provided blank returned a single 64-byte operation buffer and matched the baseline UID, range and page 03. Both independent 540-byte reads were identical and passed the trial profile. All stops acknowledged. Next, probe-stage will send a baseline-only record to the controller and stop without NFC 08. Physical staging and physical writes remain unverified.

The 10:37:48 UTC probe-stage run acknowledged all six baseline-only chunks and the final stop. The two 540-byte reads matched. No NFC 08 was sent. A page 06 pattern-and-restore command is now built. Synthetic tests cover lost commit acknowledgement, recovery tag mismatch, restoration and full-image comparison. The first physical commit is pending.

At 10:41:39 UTC test-page06 committed the marker and reached 05 00. Independent readback verified only page 06 had changed. At 10:41:40 the restoration also reached 05 00; the subsequent 540-byte read matched the baseline. Final stop acknowledged, no pending recovery. Next test spans contiguous user pages 06 and 07; hardware result pending.

At 10:43:53 UTC the operator-provided blank tag reached write state 05 00 for the two-page marker and restoration. Full readback verified only pages 06 and 07 differed at the marker step; all 540 bytes matched baseline after restoration. Final stop acknowledged. Separately, the packaged upstream r2 verifier accepted a freshly packed synthetic image and rejected a byte flip inside its authenticated contents. No real credentials or amiibo input files were used for that test.

The next hardware exercise is recovery across a real USB disconnect between verified writes. pause-page06 stops after independently verifying the page-06 marker and leaves a pending recovery fingerprint. The operator may then remove the tag and disconnect the controller. After reconnect and presenting the same blank trial tag, test-page06 must restore and verify the entire baseline.

On 2026-11-30 a controlled interruption left a verified four-byte marker on page 06 and closed the original process. After the operator reconnected and re-presented the tag, recovery committed its original content, verified all 540 readable bytes and removed the recovery record. This was a between-transaction reconnect, not an unplug during an RF write.

The GUI has file selection, offline authentication, read-only target preparation, controller and tag status, a reversible test-page write, activity display and exportable diagnostics. prepare uses the upstream verifier in strict mode, updates the UID and check bytes in its internal layout, packs, decrypts and authenticates again, and compares the plaintext outside the recomputed HMACs. Its output is a count of changed user pages. All tag data sent by prepare is read-only. Physical lock configuration, personalization, integrated amiibo write and console acceptance are pending separate validation and approval for irreversible actions.

At 10:58:54 UTC the operator reported integrity_verified from the desktop file verification action. This confirms authentication of the selected source image. Preparing it for a physical target UID and Switch 2 acceptance are separate checks.

At 11:00:22 UTC the operator reported preparation_verified with 126 differing user pages and no tag changes. Source authentication and UID-specific preparation have now run with operator-selected files. The next physical checkpoint is the trial-user-area command. It temporarily writes the 126 ordinary pages in four transactions, checks a complete readback after each, restores the blank contents, and compares the full readable image. Hardware results for this checkpoint are pending.

At 11:06:15 UTC the operator reported user_area_restored full_readback_match=yes. This establishes agreement with the baseline across 540 readable bytes. Both the fresh trial and recovery can emit this line. Console acceptance remains untested.

On 2026-11-30 Switch 2 rejected the ordinary-user-pages-only checkpoint as "not an amiibo" (operator report). At 11:12:34 UTC the operator reported full 540-byte readback agreement after restoring the blank tag. This run does not identify the failing console check. The read-only prepare diagnostic now reconstructs that intermediate image in memory and checks it with the strict verifier. It reports authentication, whether moving from the current CC to the packed CC would need a bit cleared, and whether static lock bytes match. Packed trailer bytes are inherited from the blank baseline and therefore cannot establish a finalization profile.

At 11:16:04 UTC the operator reported checkpoint_analysis authentication=accepted cc_transition=set_only static_lock_match=False tag_changes=none. The reconstructed intermediate image passed strict offline authentication. The current and prepared CC differ and can be reconciled by setting bits. The static lock fields also differ. These observations do not identify the console rejection criterion. The proposed next experiment changes only page 03h permanently on one designated tag and repeats the same ordinary-page checkpoint. Static/dynamic locks and credentials are outside this experiment. Approval is pending. The existing blank-profile recovery checks require the factory CC; any approved experiment must bind recovery to the post-CC baseline before temporary user-page writes.

The operator explicitly approved one irreversible page-03h CC change on the previously used tag. The GUI requires physical selection of that tag. Earlier completed trials retained no reusable identifier. A durable local fingerprint binds subsequent reads and recovery to the selected blank baseline and prepared contents. The trial stages and verifies ordinary pages, then permits one four-byte CC record from E1 10 3E 00 to F1 10 FF EE. Full readback precedes console testing. Recovery distinguishes the original and programmed CC, restores only ordinary pages and retires the single-tag record. An unexpected CC or unrelated memory change requires investigation. Hardware results for this operation are pending.

At 11:23:47 UTC the operator reported that Switch 2 again displayed "not an amiibo" and the GUI reported cc_trial_restored user_pages_match=yes cc=figure. Matching the figure CC in addition to the prepared user pages was insufficient on this unit. The single-tag journal is complete. The next comparison runs two fresh scans with identical UID-bound full-page read requests, first in plain mode and then with the figure-password flag. It requires the restored trial fingerprint and ACCESS zero. It cannot identify an individual failed RF authentication step from a controller error code.
