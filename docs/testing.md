# Test procedure

Run `powershell -ExecutionPolicy Bypass -File .\scripts\test.ps1` on Windows x64. This compiles the CLI and runs in-memory synthetic cases for request encoding, response rejection, file structure, page boundaries and injected native errors.

## First physical run

1. Disconnect other Pro 2 controllers. Connect one genuine controller directly to the Windows PC with a USB data cable. Close programs holding the controller. Keep tags away.
2. Run `powershell -ExecutionPolicy Bypass -File .\scripts\hardware-test.ps1` from the checkout. No button press or pairing is needed. This scans, queries firmware, then requests NFC status only if firmware identification succeeded.
3. Return the sanitized log from logs/. It should include 057E:2069, MI_01 binding, bulk descriptors, firmware and status or a specific stopping point. Exit 0 means the requested probe completed, 2 is usage, 3 is absent, 4 is a probe or validation failure. A scan alone does not establish bulk communication.
4. If no device appears, try another data cable or port and repeat scan. If MI_01 lacks WinUSB, retain the driver summary for analysis. Leave the binding in place for this first report.

## Pending hardware matrix

Compare the no-tag baseline with a blank NTAG215 once polling is established. Correlate status transitions with placement/removal. Verify UID check bytes, GET_VERSION, page count, lock/config and complete readback. Repeat after unplug/reconnect. Verify a removed tag invalidates the session before any subsequent page operation. No automated test currently establishes RF tag removal or readback.

Only after read validation, test a single reversible page, verify it, rewrite and restore it, then multiple pages and interruptions. Use an unused tag and snapshot existing user pages. Never target lock/config pages. Check the same UID and protection state again on resume. Final console acceptance requires an actual Switch 2.

## Controlled status comparison

Run dist/ProMiibo.Cli.exe compare in an interactive PowerShell session. At each prompt perform the indicated action, then press Enter and keep the position until the next prompt. The same USB session takes three status samples in each operator-labelled phase. Only payload equality against the first sample is reported. If all samples match, this status query alone did not expose a transition during the run. If they differ, check repeatability before assigning RF meaning.

## BLE discovery

Enable Bluetooth on the PC, unplug the controller, run dist/ProMiibo.Cli.exe ble-scan and hold SYNC for at least one second. Leave the tag aside. This 30-second passive scan checks manufacturer ID 0553 and the Pro 2 vendor/product prefix inside the manufacturer data. It reports only a match, a timeout without a match, or a scan error. No pairing, address logging or GATT operation occurs.

Run dist/ProMiibo.Cli.exe discover with a blank NTAG215 already held over the Switch 2 logo. Keep it still through the final scan stop. Save the output, including any tag_detected, tag_not_observed or error line and the final acknowledgement. A reported UID length is a discovery observation only.

For the first reversible trial, hold the same operator-identified unused NTAG215 and run check-blank. It checks for the NTAG215 delivery CC, cleared lock fields, disabled password protection, inactive ASCII mirrors, and empty user storage (all zero or an empty NDEF TLV followed by zeros). This deliberately narrow experiment profile does not define all valid NTAG215 factory contents. The two scans must agree over all 540 bytes. Page 06 lies in ordinary user memory and is only a proposed target. A pass establishes no physical write result. [NXP memory tables 6 and 8](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf)

With the experimental blank tag in place, run probe-stage. Expect blank_profile=pass, uid_bound_page03=match, six command=stage_baseline events with matching acknowledgements, scan stop and matching_reads=2. Keep this outcome distinct from a physical page write.

test-page06 is a **physical write experiment** on one operator-supplied unused tag. Keep the tag on the touchpoint until the final stop. It checks the blank profile and two independent reads, stages one four-byte page-06 marker, commits once, verifies all 540 readable bytes, then restores page 06 and rechecks all bytes. Page-04 guard fields carry original data. There is no lock, configuration or manufacturer-page record. This is experimental on genuine hardware. A failed commit or removal may leave the page changed.

The CLI publishes a SHA-256 baseline fingerprint in LocalAppData/ProMiibo/page06.pending before any commit. It never stores the physical image or UID there. An interrupted trial resumes in recovery mode on the same PC and user account. Keep the original tag and journal and rerun test-page06. It clears the journal after verifying the baseline, or restores an exact marker on a matching tag. A different tag, unexpected page change or partial marker stops recovery for examination. No automatic commit retry occurs.

test-pages06-07 uses one eight-byte record for adjacent user pages 06 and 07. Each page has a distinct marker. The test compares all 540 bytes after writing and after restoring. It uses the same process lock as test-page06 and a separate pages06_07.pending fingerprint; each command stops if the other has an unfinished trial. Resume the same command after an interruption. Recovery checks the baseline fingerprint including UID, and allows the trial bytes to be original or their expected marker values, including a partially applied write. Other differences stop recovery. Synthetic tests model interruption after the first of two pages and reject substitution of another tag.

For a controlled recovery exercise, pause-page06 writes the single-page test marker and exits after verifying it. Only after checkpoint_verified, remove the tag and disconnect the USB cable. Reconnect the controller, present the same tag and run test-page06. Require page06_restored full_readback_match=yes before concluding recovery. This covers a disconnect between transactions; loss of acknowledgement during a commit remains a synthetic test.

On Windows x64, scripts/package.ps1 builds the CLI, obtains amiitool r2, verifies its archive checksum and runs scripts/test-verifier.ps1 against the packaged binary. An existing upstream ZIP can be passed via -Archive. The verifier test generates synthetic data and keys under a temporary directory and tests successful strict verification and rejection of a corrupted authenticated byte. The resulting CLI ZIP includes the helper and its notices.

The package build runs Checks.exe --amiitool with the pinned helper. This synthetic integration test changes the target UID, recomputes and verifies both HMACs via amiitool, checks other decoded bytes and rejects a changed ciphertext. GUI verification with user-provided files: select both paths, click Verify files, then present a blank tag and click Check before writing. No file paths, plaintext, UID values or keys are written to diagnostic logs by these operations.

Local desktop smoke test on 2026-11-30: launched ProMiibo.exe and activated USB接続確認. The form reported USB接続済み, firmware=2.1.4, and completion. Verification with operator-selected real files remains pending.

### Reversible prepared user-area integration trial

Select the same verified inputs and the original blank NTAG215. In the GUI select the user-area write and restore action, or run `ProMiibo.Cli.exe trial-user-area <key-file> <image-file>`. Keep the tag in place until `user_area_restored full_readback_match=yes`. Expect `prepared_user_area_verified pages=126 protected_pages_match=yes` before restoration on a fresh run. If interrupted, repeat with the same files and tag. A pending trial resumes restoration. An unexpected byte or identity stops recovery. Only baseline and expected-image fingerprints persist locally. Use a supported empty tag dedicated to testing. Console acceptance is a later checkpoint.

For console recognition before permanent configuration, run console-check with the same two file arguments. It leaves the verified ordinary pages in place with a local pending record. Remove the tag when console_check_ready appears. Use a read-only amiibo prompt on the console and cancel registration or saving. Record the exact response. Reconnect the controller to the PC and run restore-user-area with the same files and tag. This command requires a pending record. Confirm user_area_restored before reusing the tag.

After the console rejection, run prepare again with the same source and restored blank tag. Once tag_scan_finished appears, remove the tag. Record checkpoint_analysis. The result describes the reconstructed intermediate image and the feasibility of the CC bit transition; it does not authorize writing configuration or identify the console failure by itself.

### Single-tag CC checkpoint

Use the CC trial GUI button only with the designated trial tag. Confirm its physical identity before starting. Other tags must be away from the reader. Wait for cc_console_ready before removal. On success test the first console recognition prompt, cancel without saving, then select the CC recovery action using the same tag and files. On interruption use the recovery action directly. Recovery first reads the physical tag, reports factory or figure CC and can restore the ordinary user pages. It never reissues the CC record. A completed marker prevents starting another tag in this local trial. Earlier versions cannot restore this checkpoint. The CC change cannot be undone. [Public figure layout](https://www.3dbrew.org/wiki/Amiibo)

After CC recovery, cc-read-modes needs only the same tag and the PC with its completed recovery record. Expected milestones are cc_mode_plain=verified and cc_mode_figure=attempt, followed by either a matching full readback or a controller status/error. It sends no tag writes and reads no files containing keys or figure data.

The credential-trial command requires the explicit --program-85-86 argument, the restored single-tag CC record, and authorization for both credential pages. Its local attempt record prevents blind replay after an ambiguous commit. Use cc-read-modes for subsequent diagnosis. The credential-console and credential-restore actions take the original two files and reproduce the authenticated ordinary-page contents from the previous console trial. They compare the prepared full-image fingerprint to the CC trial record. Both use only ordinary user-page writes. Keep the tag in place until credential_console_ready, test only the first Switch 2 recognition prompt, then restore with the same files. Expect credential_console_restored. Masked credential values cannot be verified through a page dump.

The separately approved static-lock experiment requires a pending verified credential-console image on the same tag. static-trial --program-02 checks the live image against the earlier prepared fingerprint, then verifies another full read in figure mode before staging a single page-02h record. An attempt marker persists before transmission. If completion is ambiguous, use static-trial --readback to inspect; it cannot resend the commit. After static_console_ready, remove the tag, test the first console recognition prompt and cancel. Do not use an earlier restoration workflow on this personalized tag.

For the approved single-tag dynamic lock checkpoint, dynamic-trial --program-82 requires the completed static checkpoint. It reads and compares the full plain and figure-mode images before transmitting one record for page 82h. The reserved byte is transmitted as zero and its readback is verified against the original snapshot. An attempt record precedes the commit. Use dynamic-trial --readback after an ambiguous reply. After dynamic_console_ready, test the first Switch 2 recognition prompt without saving or restoring the tag.
