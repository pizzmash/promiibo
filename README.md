# ProMiibo

**Turn a Nintendo Switch 2 Pro Controller into a USB NFC reader/writer for Windows.** ProMiibo takes a figure backup you are entitled to use, prepares it for the UID of a blank NTAG215, writes the tag, and reads it back. The controller is the only NFC hardware you need.

![Platform: Windows 11 x64](https://img.shields.io/badge/Windows_11-x64-0078D4) ![Transport: USB](https://img.shields.io/badge/USB-NTAG215-286B57) [![License: MIT](https://img.shields.io/badge/license-MIT-555555)](LICENSE)

**English** · [日本語](README.ja.md)　|　[Quick start](#quick-start) · [Hardware results](#hardware-results) · [Build from source](#build-from-source) · [Contributing](CONTRIBUTING.md)

![ProMiibo’s Japanese Windows interface with USB status, key and BIN selectors, NFC actions, and a diagnostic log](docs/images/promiibo-windows.png)

## Quick start

| What you need | Details |
| --- | --- |
| PC and controller | Windows 11 x64, one genuine **Nintendo Switch 2 Pro Controller**, and a USB data cable. The original Switch Pro Controller uses a different protocol. |
| Tag | One unused NTAG215 matching the supported blank profile. Its 135 four-byte pages include 504 bytes of user memory. |
| Local files | Your own 160-byte combined key file and a 540-byte amiibo BIN. You supply both files. |

1. Extract the entire Windows package and open **ProMiibo.exe**. Keep the bundled `amiitool` directory beside the executable. To produce the package yourself, follow [Build from source](#build-from-source).
2. Connect the controller over USB. Choose **USB接続確認** to check the connection, then select your key file and BIN. **ファイルを検証** authenticates the input offline.
3. Place the blank tag over the controller’s central NFC touchpoint. **書き込み前の照合・認識診断** lets you check the UID-specific preparation without changing the tag.
4. Choose **amiiboを書き込む** to write. Review the confirmation and keep the tag still until the app reports that writing and readback are complete.
5. On Switch 2, open **System Settings → amiibo** and start owner registration to check recognition. You can cancel at the Mii prompt. [Nintendo’s amiibo instructions (Japanese)](https://support.nintendo.com/jp/switch2/accessory/amiibo/index.html)

> [!IMPORTANT]
> Writing dedicates the tag to the selected figure. The capability container, page locks, and final configuration lock include permanent changes. If the operation stops, keep the same tag, PC, and source files. Use the detailed log and local checkpoint to check the state before trying again.

## Hardware results

| Capability | Evidence |
| --- | --- |
| USB NFC read/write | With controller firmware **2.1.4**, the staged tools read a physical amiibo and a blank tag, wrote ordinary pages, and verified their restoration. |
| Switch 2 recognition | After final configuration, both read modes matched all **540 readable bytes**. The console recognized **one personalized tag** and prompted for an owner Mii. Owner-registration writeback and game-specific use remain unverified. |
| Integrated Windows GUI | Uses the operations tested on hardware. A synthetic end-to-end test covers cancellation before writing, personalization, and verification without rewriting a completed tag. A fresh tag has yet to be tested end to end through the GUI. |
| Bluetooth LE | Passive advertisement discovery is implemented. NFC reads and writes currently use USB. |

The [hardware log](docs/progress.md) records each intermediate tag configuration, controller response, and console observation. The [protocol notes](docs/protocol.md) describe the USB packets and readback checks.

## Build from source

Run these commands in **Windows PowerShell**, starting in the repository root. The build uses the Windows x64 .NET Framework 4.x compiler and Windows Runtime metadata.

```powershell
# Build the GUI and CLI and run hardware-independent checks
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\test.ps1

# Verify the upstream amiitool r2 archive, run integration checks, and package both apps
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\package.ps1
```

The packaging script writes **`dist/ProMiibo-windows-cli.zip`**, containing both `ProMiibo.exe` and `ProMiibo.Cli.exe`. The first package build downloads the verifier if it is absent and checks its pinned SHA-256. The [Windows workflow](.github/workflows/windows.yml) builds the same artifact on pushes and pull requests.

<details>
<summary><strong>Read-only CLI diagnostics</strong></summary>

Run these commands from the extracted package directory. Start with the tag off the controller. Place the blank tag on the touchpoint before the last command.

```powershell
.\ProMiibo.Cli.exe scan          # Enumerate matching USB devices
.\ProMiibo.Cli.exe probe         # Read controller firmware
.\ProMiibo.Cli.exe check-blank   # Compare two full reads and check the blank profile
```

If Windows sees the controller but the firmware query fails, inspect the driver reported for USB interface `MI_01`. The command transport uses WinUSB on this interface. Diagnostic logs omit UID bytes, keys, and tag contents. [Hardware testing and troubleshooting](docs/testing.md)

</details>

## Project guide

| For | Start here |
| --- | --- |
| Protocol research and sources | [Research notes](docs/research.md) · [USB protocol](docs/protocol.md) |
| Working on the code | [Architecture](docs/architecture.md) · [Test guide](docs/testing.md) · [Contributing](CONTRIBUTING.md) |
| Reporting an issue | [Bug report template](.github/ISSUE_TEMPLATE/bug.md) · [Hardware report template](.github/ISSUE_TEMPLATE/hardware.md) · [Private security reporting](SECURITY.md) |
| Licensing and credits | [MIT License](LICENSE) · [Third-party notices, including amiitool](THIRD_PARTY_NOTICES.md) |

ProMiibo is an independent project unaffiliated with Nintendo. Keys and figure data are excluded from the repository and distribution. Keep them out of issue reports and attachments.
