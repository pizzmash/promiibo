# Research notes · 2026-11-30

## Evidence and transport choice

“Documented” describes an upstream observation or a chip specification. The first ProMiibo hardware run is recorded in [progress.md](progress.md). Firmware and status queries succeeded on one USB controller.

| Topic | Documented evidence | Engineering decision or open question |
|---|---|---|
| USB identity | The Pro 2 exposes 057e:2069. The vendor command interface is interface 1 with bulk transfers. The HID input interface serves a different purpose. | Prefer USB. Enumerate present device instances and inspect the installed service for MI_01. Windows driver binding and endpoint descriptors need local evidence. [Linux driver](https://github.com/novakpetya/linux-switch2), [Switch 2 Pro Controller](https://switch2brew.org/wiki/Pro_Controller), [Windows host implementation](https://github.com/revelation-7/ProCon2Win/blob/main/libs/ns2input/ns2input.c) |
| BLE | Nintendo manufacturer advertisement data, custom GATT command/response characteristics and nonstandard pairing. A display name alone cannot establish identity. | A Windows GATT backend would need discovery, notification subscription and pairing validation. No BLE transport implemented. [Bluetooth research](https://github.com/ndeadly/switch2_controller_research/blob/a3306b473acff0d6844fb1e288883a3940df0baf/bluetooth_interface.md) |
| NFC | Family command 01 includes status 05, read device 06, write device 08, write buffer 14 and read buffer 15 (hex). Some entries are inferred by the upstream author. | Acknowledgement alone establishes neither RF activity nor completed I/O. Initialization order, feature selection, polling interval, cancellation, fragment layout and tag removal require correlated traces on this model. [Commands](https://github.com/ndeadly/switch2_controller_research/blob/a3306b473acff0d6844fb1e288883a3940df0baf/commands.md) |
| Other captures | Upstream issue 1 discusses USB capture data for rumble. | Evidence of transport usage only. [Issue 1](https://github.com/ndeadly/switch2_controller_research/issues/1) |

The original [Switchbrew wiki](https://switchbrew.org/), [Switch reverse-engineering project](https://github.com/dekuNukem/Nintendo_Switch_Reverse_Engineering) and [Joy-Con Toolkit](https://github.com/CTCaer/jc_toolkit) provide historical context. Their MCU sequences and first-generation HID subcommands have no established applicability here.

## NTAG215

The manufacturer specifies 135 four-byte pages (540 bytes), including 504 bytes of user storage. The chip has a seven-byte UID. An NXP GET_VERSION response contains product and storage fields. A UID or a 540-byte buffer alone cannot identify the chip. READ returns four consecutive pages. WRITE addresses one page. These are RF commands and need a verified controller transport. [NXP data sheet, sections 8.5–8.8 and 10](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf)

| Pages (hex) | Contents | Experiment policy |
|---|---|---|
| 00–02 | UID, check bytes, internal byte, static lock bits | Exclude |
| 03 | Capability container | Exclude |
| 04–81 | User data | Candidate range only |
| 82 | Dynamic lock bytes and reserved byte | Exclude |
| 83–86 | Configuration, password, PACK and reserved bytes | Exclude |

Static and dynamic locks can permanently prevent later writes. Password protection (AUTH0 and ACCESS), configuration locking and the existing memory contents also affect eligibility. Reserved bits must be preserved. A trial requires positive tag identification, an unused tag under the operator's control, decoded protection state and a pre-write snapshot. An inconclusive read must inhibit writes. No tag write command is exposed.

## Files and cryptography

[amiitool](https://github.com/socram8888/amiitool) provides pack/unpack and integrity verification. It separates the encrypted payload (AES-CTR) from keyed integrity checks (HMAC-SHA256 for tag and data). Its internal layout differs from physical page order. UID-dependent key derivation means a byte-for-byte copy onto another tag is insufficient. A full physical dump is 540 bytes. The authenticated processing span used by amiitool is 520 bytes. A combined key file has two 80-byte records. File length alone cannot authenticate either input. [Key layout](https://github.com/socram8888/amiitool/blob/master/include/nfc3d/keygen.h), [pack/unpack](https://github.com/socram8888/amiitool/blob/master/amiibo.c)

[PyAmiibo](https://github.com/tobywf/pyamiibo) is a Python alternative under GPLv3. The preferred candidate for later integration is MIT-licensed amiitool with its crypto dependencies reviewed at the selected revision. No upstream implementation, key material or tag dump is bundled. Switch 2 acceptance and any required personalization or permanent lock settings remain unverified.

## Implementation choice

C# and the Windows .NET Framework compiler build a small Windows executable without restoring packages. Configuration Manager and WinUSB expose native device identity, descriptors, transfer results and timeouts. This avoids bundling libusb or requiring Python on the target PC and can also support a later asynchronous desktop GUI. A driver associated with the vendor interface remains a prerequisite for command traffic. [WinUSB guide](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/using-winusb-api-to-communicate-with-a-usb-device)

## Transport reassessment after the USB comparison

Nintendo Japan explicitly confirms that the Switch 2 Pro Controller supports amiibo during wired communication with the Switch 2. Nintendo Australia also states that the controller automatically uses wired communication over USB and retains NFC. The wired NFC restriction applies to the original Switch Pro Controller. The UK error-code article previously cited conflicts with these model-specific instructions. [Nintendo Japan](https://support.nintendo.com/jp/switch2/accessory/controller/pro-controller/index.html), [Nintendo Australia](https://www.nintendo.com/au/support/articles/how-to-enable-disable-nintendo-switch-pro-controller-wired-communication-on/)

Prioritize USB. ProMiibo has verified the Windows bulk transport and status query. Nine identical replies to 01/05 leave the RF state undetermined. Next, establish the USB command order from NFC session entry through polling on a known-good Pro 2 host. Compare direction, subcommand, timing and completion events. Upstream labels 01/03 and 01/04 unknown. The published capture inventory has no specifically identified Pro 2 NFC session. BLE discovery remains an independent fallback. [Upstream command table](https://github.com/ndeadly/switch2_controller_research/blob/a3306b473acff0d6844fb1e288883a3940df0baf/commands.md), [capture inventory](https://github.com/ndeadly/switch2_controller_research/tree/a3306b473acff0d6844fb1e288883a3940df0baf/captures)

## Evidence for starting USB discovery

PicoSwitch2 records a console-side USB scan start, status, read sequence and scan stop. Its separate host probe uses a genuine controller over a BLE bridge and describes both the initial open-ended and subsequent 1000 ms discovery windows. ProMiibo tests the bounded variant over native USB. The console-facing project result alone does not validate local RF detection. [Native read experiment](https://github.com/notsosaelin/PicoSwitch2/blob/34fc339c108406468943162deb9c1985b7e0e094/docs/experiments/pro2-native-nfc-read-2026-07-25.md), [host probe](https://github.com/notsosaelin/PicoSwitch2/blob/34fc339c108406468943162deb9c1985b7e0e094/tools/nfc_probe.ps1)

## Blank NTAG215 read on another Windows host

Longshot PR 280 reports reading a blank NTAG215 using a Switch 2 Pro Controller on firmware 1.1.5 and distinguishes it from a figure. In reader_read, byte 9 of the 19-byte operation descriptor controls use of the figure password. The seven selector bytes stay zero for both reads. This is evidence for a controlled read-mode comparison on our firmware 2.1.4. It does not establish a universal meaning for status detail 48. [Hardware report](https://git.magicbean.dev/MagicBeanDev/Longshot/pulls/280), [reader implementation](https://git.magicbean.dev/MagicBeanDev/Longshot/src/commit/e09420925c10f8b444740f75e2306ca544c12f46/host/nn_nfp.c)

## Console checkpoint

The TagMo NTAG215 writer sets static locks on page 02h, dynamic locks on 82h, configuration on 83h and 84h including CFGLCK, and credentials on 85h and 86h. NXP documents one-way CC and lock bits, and permanent configuration locking after a power cycle. Ordinary reads mask PWD and PACK. A full readback cannot establish that these credentials were programmed. A failed personalization could leave a partly locked tag. The upstream sequence alone cannot establish which fields Switch 2 requires. [TagMo writer](https://github.com/HiddenRamblings/TagMo/blob/d4e8246c9f087db70f2ad159a831f851127f033c/app/src/main/java/com/hiddenramblings/tagmo/nfctech/TagWriter.kt), [NXP datasheet](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf)

In TagMo's ordinary NTAG215 path the data write starts at page 03h and ends at 81h, before credential and lock configuration. This identifies the capability container as an independent variable for the next console comparison. A page-03h write can permanently change the NDEF capacity/access declaration. An interrupted USB exchange has an unknown completion outcome until the CC is independently read back. [TagMo ordinary tag writer](https://github.com/HiddenRamblings/TagMo/blob/d4e8246c9f087db70f2ad159a831f851127f033c/app/src/main/java/com/hiddenramblings/tagmo/nfctech/TagWriter.kt#L161-L168), [NXP datasheet section 8.5.4](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf)

## Credential experiment decision

The CC-only physical checkpoint permits normal page reads and fails in figure mode before buffered data are available. A candidate next experiment is to personalize only the restored trial tag's PWD (85h) and PACK (86h), then compare the same reader modes. AUTH0, ACCESS and both lock regions stay outside its scope. NXP masks the credential bytes on read, so the original values cannot be backed up and a full image comparison cannot demonstrate their restoration. A lost acknowledgement can leave only one credential updated; a subsequent figure-mode read is a behavioral check, not an independent readback of both values. This experiment requires separate operator consent. [NXP datasheet, section 8.8.1](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf)

## Static-lock decision after the credential trial

Switchbrew documents an original Switch NFC raw-to-plain conversion check for static lock value E00Fh (memory bytes 0F E0). This supports testing it independently on Switch 2; the original Switch implementation is not a Switch 2 specification. NXP figure 9 maps the bits to permanently locking the CC (03h) and pages 0Dh through 0Fh, and freezing further changes to the static-lock groups. The existing restored blank contents must never be locked. The original source must first be prepared for the bound UID, ordinary pages written and independently read back against the previous prepared fingerprint. The first two bytes of page 02h must be preserved. If the write result is ambiguous, read first and never automatically retry. The old full ordinary-page restoration is no longer possible once these pages are locked. Dynamic locks and configuration are outside this proposed trial. [Switchbrew NFC services](https://switchbrew.org/wiki/NFC_services), [NXP datasheet section 8.5.2, figure 9](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf)

## Dynamic lock and configuration after static locking

Switchbrew reports separate dynamic-lock and CFG0/CFG1 checks during conversion to plain format. It reports CFG0 04000000h and CFG1 0000005Fh as little-endian words. These descriptions are reference points, not a trace of this Switch 2. TagMo writes dynamic lock bytes 01 00 0F with reserved bits zero. On NTAG215 page 82h, NXP figure 11 maps byte 0 bit 0 to data pages 10h through 1Fh and byte 2 bits 0 through 3 to freezing the dynamic lock settings across pages 10h through 81h. The latter does not make all those data pages read-only. A separate single-page experiment would compare the prepared tag against its verified static checkpoint before writing, inspect the readable lock bits and surrounding bytes after writing, then repeat the console prompt. Page 83h (AUTH0) and page 84h (including CFGLCK and AUTHLIM) require separate consideration. Recognition with dynamic locks alone is uncertain. [Switchbrew](https://switchbrew.org/wiki/NFC_services#NTAG215_dynamic_lock), [NXP section 8.5.3](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf), [TagMo writer](https://github.com/HiddenRamblings/TagMo/blob/d4e8246c9f087db70f2ad159a831f851127f033c/app/src/main/java/com/hiddenramblings/tagmo/nfctech/TagWriter.kt#L306-L325)

The config-preflight command compares plain and figure-mode snapshots to the dynamic-lock checkpoint. Only the eight noncredential configuration bytes are logged. NXP specifies zero on writes to reserved fields and warns of permanent authentication lockout after reaching AUTHLIM. Compare the full CFG0 after changing AUTH0 and independently establish authenticated access before committing CFGLCK; stop on unexpected configuration readback or authentication failure. [NXP datasheet sections 8.5.7 and 8.8.2](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf)
