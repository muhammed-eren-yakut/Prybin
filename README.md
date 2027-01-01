# Prybin — Offline File Media Extractor

[![CI & Release](https://github.com/muhammed-eren-yakut/Prybin/actions/workflows/ci.yml/badge.svg)](https://github.com/muhammed-eren-yakut/Prybin/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0078D6.svg)](#installation--usage-portable)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4.svg)](#build--test-from-source)
[![Offline](https://img.shields.io/badge/Network-100%25%20Offline-2E7D32.svg)](SECURITY.md)

[Türkçe](README.tr.md)

> **100% Offline • Zero Network Requests • Original Quality**  
> *Lightweight Windows (10 / 11 x64) desktop utility to extract embedded media from documents*

Prybin extracts embedded images, audio, video, and attachments from `.pdf`, `.docx`, `.pptx`, `.xlsx`, `.epub`, `.odt`, `.odp`, and `.ods` files **without an internet connection**, at original resolution, with one click.

---

## Screenshots

| Main Window (Dark) | Main Window (Light) | Settings |
| :---: | :---: | :---: |
| ![Main Window Dark](docs/screenshots/main-dark-en.png) | ![Main Window Light](docs/screenshots/main-light-en.png) | ![Settings](docs/screenshots/settings-dark-en.png) |

---

## Supported Formats

| Category | Formats | Extracted Content |
| :--- | :--- | :--- |
| **PDF** | `.pdf` | Raw JPEG (`DCTDecode`), transparency-composited `SMask` PNG, `CMYK → RGB`, `FlateDecode`, nested `Form XObject` images, embedded attachments |
| **Microsoft Office** | `.docx`, `.pptx`, `.xlsx` | PNG, JPEG, GIF, BMP, TIFF, WebP, SVG, EMF/WMF, MP3, WAV, M4A, OGG, FLAC, MP4, WebM, MOV, AVI |
| **Open Formats** | `.epub`, `.odt`, `.odp`, `.ods` | All in-archive media and vector assets |

---

## Key Features

- **Privacy First:** Zero runtime network calls (`System.Net.Http` implicit usings are removed in `Directory.Build.props`), no telemetry, no update checks, and no analytics.
- **Smart Filters:**
  - **Skip backgrounds:** Filters low-detail full-page/slide backgrounds in PDF, PPTX, and ODP while preserving real full-page photographs.
  - **Skip small icons:** Configurable size/pixel threshold (`2 KB / 32 px`, `5 KB / 50 px`, `15 KB / 100 px`, `50 KB / 150 px`).
  - **SHA-256 Deduplication:** Extracts a single copy of logos or images repeated across pages.
- **Safe Archive Handling:** Protects against Zip Slip path traversal, Zip Bombs (entry count, uncompressed size, and compression ratio limits), reserved Windows device names, and silently overwriting existing files (`01_...` auto-numbering).
- **Desktop Integration:** Always on top (`Topmost`), System Tray mode, silent Windows startup (`--minimized`), Single-Instance IPC with multi-file Explorer selection support, `HKCU` Windows context menu for supported extensions, English & Turkish UI, and System / Dark / Light themes.
- **High-Resolution Preview:** Click cards to select, double-click or click the magnifier icon for Lightbox preview, and optional `.emf`/`.wmf` → PNG conversion.

---

## Keyboard Shortcuts & CLI Flags

| Shortcut / Flag | Action |
| :--- | :--- |
| `Ctrl + O` | Open file picker |
| `Ctrl + A` | Select all visible items |
| `Ctrl + Enter` | Extract selected items |
| `Esc` | Close Lightbox preview or Settings modal |
| `--minimized` | Start minimized in the system tray |
| `--extract-now <files>` | Extract media silently without opening the window |

---

## Installation & Usage

Choose either the **Installer** or **Portable** build from [GitHub Releases](https://github.com/muhammed-eren-yakut/Prybin/releases):

- **Installer (Recommended):** Download `Prybin-Setup-vX.Y.Z-win-x64.exe` — installs per-user without admin privileges, adds Start Menu / Installed Apps entries, and cleans up context menu & startup entries on uninstall.
- **Portable:** Download `Prybin-Portable-vX.Y.Z-win-x64.zip` (or standalone `Prybin.exe`) — zero installation required.

1. Optionally verify the downloaded file checksum against `SHA256SUMS.txt`:
   ```powershell
   Get-FileHash .\Prybin-Setup-v1.0.0-win-x64.exe -Algorithm SHA256
   ```
2. Drag and drop files or folders onto Prybin and click **Extract Media** (default output: `<filename>_prybin` next to the source document).

> **Windows SmartScreen Note:** Because Prybin is an unsigned open-source binary, Windows SmartScreen may show *"Windows protected your PC"* on first launch. Click **More info → Run anyway**, or build directly from source below.

---

## Project Architecture

```text
src/
├── Prybin.Core/          # Extraction, filtering, security guards, and thumbnail generation
└── Prybin.App/           # WPF desktop UI, ViewModels, localization, and Windows integration
tests/
└── Prybin.Core.Tests/    # xUnit unit and format verification suite
```

---

## Build & Test from Source

Requirement: **.NET 10 SDK** (`net10.0-windows`, Windows x64)

```powershell
# Run unit and format tests
dotnet test tests/Prybin.Core.Tests/Prybin.Core.Tests.csproj -c Release -v minimal

# Publish single-file portable executable
dotnet publish src/Prybin.App/Prybin.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false `
  -o publish/win-x64
```

---

## Contributing, Security & License

- Contributions are welcome! Please read [CONTRIBUTING.md](CONTRIBUTING.md) before opening a Pull Request.
- For security controls and vulnerability reporting, see [SECURITY.md](SECURITY.md).
- Release history is tracked in [CHANGELOG.md](CHANGELOG.md).
- Licensed under the [MIT License](LICENSE). See [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) for third-party component notices.
