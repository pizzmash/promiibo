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
