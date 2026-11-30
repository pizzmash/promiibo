# ProMiibo

**Turn a Nintendo Switch 2 Pro Controller into a USB NFC reader/writer for Windows.** ProMiibo takes a figure backup you are entitled to use, prepares it for the UID of a blank NTAG215, writes the tag, and reads it back. The controller is the only NFC hardware you need.

![Platform: Windows 11 x64](https://img.shields.io/badge/Windows_11-x64-0078D4) ![Transport: USB](https://img.shields.io/badge/USB-NTAG215-286B57) [![License: MIT](https://img.shields.io/badge/license-MIT-555555)](LICENSE)

**English** · [日本語](README.ja.md)　|　[Quick start](#quick-start) · [Windows download](#windows-download) · [Build from source](#build-from-source) · [Contributing](CONTRIBUTING.md)

## Windows download

Sign in to GitHub, open a successful **Windows CLI** run on the main branch, and download **ProMiibo-windows-cli** under **Artifacts**. Extract the archive and the package ZIP inside it. Open **ProMiibo.exe** with the bundled `amiitool` folder beside it. The GUI is in Japanese; the steps below use its button labels. [Download from GitHub Actions](https://github.com/pizzmash/promiibo/actions/workflows/windows.yml?query=branch%3Amain)

## Quick start

| What you need | Details |
| --- | --- |
| PC and controller | Windows 11 x64, one genuine **Nintendo Switch 2 Pro Controller**, and a USB data cable. NFC writing requires USB and the Switch 2 model. |
| Tag | One unused NTAG215 matching the supported blank profile. The app checks the blank tag before writing. |
| Local files | Your own 160-byte combined key file and a 540-byte amiibo BIN. You supply both files. |

> [!IMPORTANT]
> Choose the figure before writing. Permanent locks dedicate the tag to that figure. If writing stops, keep the same tag, PC, and source files so ProMiibo can check its saved progress.

1. Connect the controller over USB. Choose **USB接続確認** to check the connection, then select your key file and BIN. **ファイルを検証** authenticates the input offline.
2. Place the blank tag over the controller’s central NFC touchpoint. **書き込み前の照合・認識診断** lets you check the UID-specific preparation without changing the tag.
3. Choose **amiiboを書き込む** to write. Review the confirmation and keep the tag still until the app reports that writing and readback are complete.
4. On Switch 2, open **System Settings → amiibo** and start owner registration to check recognition. You can cancel at the Mii prompt. [Nintendo’s amiibo instructions (Japanese)](https://support.nintendo.com/jp/switch2/accessory/amiibo/index.html)

![ProMiibo’s Japanese Windows interface with USB status, key and BIN selectors, NFC actions, and a diagnostic log](docs/images/promiibo-windows.png)

**Current support.** A Switch 2 recognized one tag written with the staged tools over USB (controller firmware 2.1.4). The GUI uses the same operations and has passed synthetic end-to-end tests. A full GUI run on a fresh physical tag, owner-registration writeback, and in-game use remain unverified. [Hardware test notes](docs/progress.md)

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
