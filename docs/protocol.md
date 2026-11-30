# USB probe protocol

Enumerate present USB devices using Configuration Manager. Match VID 057E and PID 2069. Open a single MI_01 WinUSB interface and enumerate its alternate-setting-zero bulk pipes. Stop if the descriptors are ambiguous or a driver binding is missing. The probe never installs a driver.

| Operation | USB request bytes | Accepted response |
|---|---|---|
| Firmware query | 10 91 00 01 00 00 00 00 | 10 01 00 01, USB ACK F8 at offset 5, at least 8 firmware bytes, type 02 |
| NFC status query | 01 91 00 05 00 00 00 00 | 01 01 00 05, USB ACK F8, nonempty opaque payload |

The version query adapts an upstream BLE example to the documented USB envelope. The predicted header matched on firmware 2.1.4. For the observed MI_01 instance with no published interface GUID in Device Parameters, resolving its physical device object from Configuration Manager allowed WinUSB to open the command interface. The descriptor was checked before transmission. An unexpected ACK is retained in the log and stops the sequence. A status ACK alone cannot determine presence, absence, removal or UID. No NFC setup command is sent. If the endpoint stalls, retain the original result for comparison with a known-good host trace. [Upstream command layout](https://github.com/ndeadly/switch2_controller_research/blob/a3306b473acff0d6844fb1e288883a3940df0baf/commands.md)

Each pipe has a 1500 ms timeout. The synchronous CLI sends one request and reads one response at a time. Unexpected frames stop the operation. Logs show UTC, command, request, matched response header, response length, ACK, result and native error code. Unknown frames and incoming payloads are suppressed. A timeout after transmission leaves command completion undetermined.

## Active USB discovery

After a successful firmware query, discover sends NFC stop (01/04), start (01/03, data 00 E8 03 2C 01) and polls 01/05 four times at 200 ms intervals. Up to four bounded cycles are attempted, with stop between cycles and on normal or exceptional exit. The 1000 ms controller timeout limits exposure to an interrupted host process. A 69-byte matching status response with state 09 at offset 8 and UID length 07 at offset 16 is treated as a tag observation. UID bytes are omitted from output. It does not identify tag capacity or protection, read tag pages, or transmit any tag write command. Exit 3 means no matching observation during the window (or no attached controller; see log).

## Read-only inspect experiment

After discovery, inspect sends NFC 06 with a zero UID selector and page intervals 00-3B, 3C-77 and 78-86. After observing operation status 04 00 it requests successive buffer slices using NFC 15 and advances by their declared lengths. Direct USB on firmware 2.1.4 returned six 89-byte slices and a final 66-byte slice, each in a 100-byte response. It checks chunk lengths, end marker, descriptor echo, UID across discovery, metadata and pages, and both UID check bytes. It discards the image after reporting structural observations. The CC size field describes formatted storage. Even a successful 540-byte read cannot independently establish the physical chip model or permission to write. No GET_VERSION response is available in this path. [Paired console and controller read transaction](https://github.com/notsosaelin/PicoSwitch2/blob/34fc339c108406468943162deb9c1985b7e0e094/docs/experiments/pro2-native-nfc-read-2026-07-25.md)

The inspect-blank command uses the same three page ranges as inspect. It requests a plain read by setting payload byte 9 (packet byte 17) of 01/06 to zero. It does not supply a password, retry with credentials, or send a tag write. Status 07 ends the read before any buffered data is accepted. The CLI checks the same UID, range echo and framing as inspect.

probe-prepare uses discovery, status, read operation and read buffer. It supplies the verified tag UID, disables figure-password processing and requests only 03-03. The expected 60-byte prefix and four CC bytes are checked against the UID, range and page data. A fresh 540-byte read checks for visible changes. Matching the expected 64-byte result alone cannot establish physical write support. No staging or commit command is emitted. UID-bearing TX payloads and received tag data are redacted. [Virtual preparation buffer layout](https://github.com/notsosaelin/PicoSwitch2/blob/34fc339c108406468943162deb9c1985b7e0e094/firmware/src/nfc/ns2_virtual_nfc.c)
