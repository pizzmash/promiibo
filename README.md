# ProMiibo

ProMiibo uses a genuine Nintendo Switch 2 Pro Controller connected over USB to personalize a blank NTAG215 on Windows 11 x64. A Switch 2 recognized the trial tag and showed the owner-Mii registration prompt after verified configuration on controller firmware 2.1.4. This physical result was obtained with the staged tools on one tag. The integrated Windows GUI uses those operations and has a synthetic end-to-end test. BLE NFC, game-specific behavior and owner writeback have not been verified. This independent project is unaffiliated with Nintendo. Use only data you are entitled to use.

## Windows GUI

Extract the entire Windows ZIP and open ProMiibo.exe. Connect the controller with a USB data cable. Select your combined 160-byte key file and 540-byte figure BIN, place one unused NTAG215 at the reader and click **amiiboを書き込む**. Keep the tag in place through readback. The app checks the blank profile and authenticates the selected data for the tag UID before asking you to approve personalization. CC, locking and final configuration changes are permanent. Some stages may already be permanent if the operation is interrupted. Use the same PC, tag and source files to check or resume. Diagnostic logs omit UID, keys and tag contents. The completed tag can be tested in the Switch 2 amiibo settings.

## CLI first run

Unpack the CLI package and connect one controller with a USB data cable. Leave tags off the controller. In PowerShell run:

```powershell
.\ProMiibo.Cli.exe scan
.\ProMiibo.Cli.exe probe
.\ProMiibo.Cli.exe status
```

Probe reads firmware information. Status repeats the firmware check before requesting NFC status. USB command access requires WinUSB on vendor interface MI_01. Discovery can report a controller with a different driver. Retain the sanitized output. See [hardware testing](docs/testing.md) in the source checkout.

## Build and verify

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\test.ps1
powershell -ExecutionPolicy Bypass -File .\scripts\hardware-test.ps1
```

Requires the Windows x64 .NET Framework 4.x compiler and runtime. Build only with scripts/build.ps1. The binary is dist/ProMiibo.Cli.exe. The Windows CI workflow packages this executable and notices into a ZIP suitable for a manually approved GitHub Release.

For offline verification, use the bundled amiitool r2 verifier with your own 160-byte combined key file and 540-byte physical dump. ProMiibo checks record structure and UID check bytes, invokes strict HMAC verification and discards the plaintext. This path runs independently of USB.

```powershell
.\ProMiibo.Cli.exe verify "D:\private\key_retail.bin" "D:\private\tag.bin"
```

See [research](docs/research.md), [protocol](docs/protocol.md), [architecture](docs/architecture.md), [progress](docs/progress.md) and [日本語](README.ja.md).

Use `ble-scan` for experimental passive Pro 2 advertisement detection on Windows. GATT command transport and NFC remain unverified.

Run `discover` with a blank NTAG215 held over the logo to exercise bounded USB NFC polling. Scan commands were acknowledged on firmware 2.1.4. One operator-placed tag was detected with a seven-byte UID. GET_VERSION chip identification remains unverified.

Use `inspect` with an amiibo held on the logo to test read-only page access. The command keeps the image in memory and logs only structural observations. On firmware 2.1.4 a physical amiibo returned 540 bytes across 135 pages with matching UID and check bytes. The blank tag returned status 07 48 before buffer retrieval.

Use `inspect-blank` to request the same 135 pages without figure-password processing. Firmware 2.1.4 returned all 135 pages on the operator-provided blank tag in this mode. Use check-blank for a read-only comparison of two scans and a conservative blank-memory profile.

The experimental test-page06 command writes and restores one ordinary user page on a verified empty trial tag. In the first physical test, only the four marker bytes differed and all 540 readable bytes matched after restoration. The two-page test-pages06-07 trial verified eight changed bytes and restored the entire readable image on the same tag. See [test procedure and interruption recovery](docs/testing.md).
