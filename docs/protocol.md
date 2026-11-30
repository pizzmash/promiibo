# USB probe protocol

Enumerate present USB devices using Configuration Manager. Match VID 057E and PID 2069. Open a single MI_01 WinUSB interface and enumerate its alternate-setting-zero bulk pipes. Stop if the descriptors are ambiguous or a driver binding is missing. The probe never installs a driver.

| Operation | USB request bytes | Accepted response |
|---|---|---|
| Firmware query | 10 91 00 01 00 00 00 00 | 10 01 00 01, USB ACK F8 at offset 5, at least 8 firmware bytes, type 02 |
| NFC status query | 01 91 00 05 00 00 00 00 | 01 01 00 05, USB ACK F8, nonempty opaque payload |

The version query adapts an upstream BLE example to the documented USB envelope. The predicted header matched on firmware 2.1.4. For the observed MI_01 instance with no published interface GUID in Device Parameters, resolving its physical device object from Configuration Manager allowed WinUSB to open the command interface. The descriptor was checked before transmission. An unexpected ACK is retained in the log and stops the sequence. A status ACK alone cannot determine presence, absence, removal or UID. No NFC setup command is sent. If the endpoint stalls, retain the original result for comparison with a known-good host trace. [Upstream command layout](https://github.com/ndeadly/switch2_controller_research/blob/a3306b473acff0d6844fb1e288883a3940df0baf/commands.md)

Each pipe has a 1500 ms timeout. The synchronous CLI sends one request and reads one response at a time. Unexpected frames stop the operation. Logs show UTC, command, request, matched response header, response length, ACK, result and native error code. Unknown frames and incoming payloads are suppressed. A timeout after transmission leaves command completion undetermined.
