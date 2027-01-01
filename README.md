# Prybin — Offline File Media Extractor

[Türkçe](README.tr.md)

> **100% Offline • Zero Network Requests • Original Quality**  
> *Lightweight Windows (10 / 11 x64) desktop utility to extract embedded media from documents*

Prybin extracts embedded images, audio, video, and attachments from `.pdf`, `.docx`, `.pptx`, `.xlsx`, `.epub`, `.odt`, `.odp`, and `.ods` files **without an internet connection**, at original resolution, with one click.

---

## Supported Formats

| Category | Formats | Extracted Content |
| :--- | :--- | :--- |
| **PDF** | `.pdf` | Raw JPEG (`DCTDecode`), transparency-composited `SMask` PNG, `CMYK → RGB`, `FlateDecode`, nested `Form XObject` images, embedded attachments |
| **Microsoft Office** | `.docx`, `.pptx`, `.xlsx` | PNG, JPEG, GIF, BMP, TIFF, WebP, SVG, EMF/WMF, MP3, WAV, M4A, OGG, MP4, WebM |
| **Open Formats** | `.epub`, `.odt`, `.odp`, `.ods` | All in-archive media and vector assets |

---

## Key Features

- **Privacy First:** Zero runtime network calls (`HttpClient` excluded at project level), no telemetry, no analytics.
- **Smart Filters:**
  - **Skip backgrounds:** Filters low-detail full-page/slide backgrounds in PDF, PPTX, and ODP while preserving real full-page photographs.
  - **Skip small icons:** Configurable size/pixel threshold (`2 KB/32 px`, `5 KB/50 px`, `15 KB/100 px`, `50 KB/150 px`).
  - **SHA-256 Deduplication:** Extracts a single copy of logos or images repeated across pages.
- **Safe Archive Handling:** Protects against Zip Slip path traversal, Zip Bombs (compression ratio & uncompressed size limits), reserved Windows device names, and silently overwriting existing files.
- **Desktop Integration:** Always on top (`Topmost`), System Tray mode, silent startup (`--minimized`), Single-Instance IPC, `HKCU` Windows context menu for supported formats, English & Turkish UI, and System / Dark / Light themes.
- **High-Resolution Preview:** Click cards to select, double-click or click the magnifier icon for Lightbox preview, and optional `.emf`/`.wmf` → PNG conversion.

---

## Installation & Usage (Portable)

1. Download `Prybin.exe` from the [GitHub Releases](https://github.com/muhammed-eren-yakut/Prybin/releases) page (single portable executable, no installer required).
2. Optionally verify the file checksum against `SHA256SUMS.txt`:
   ```powershell
   Get-FileHash .\Prybin.exe -Algorithm SHA256
   ```
3. Drag and drop files onto Prybin and click **Extract Media** (default output: `<filename>_prybin` next to the source document).

> **Windows SmartScreen Note:** Because Prybin is an unsigned open-source binary, Windows SmartScreen may show *"Windows protected your PC"* on first launch. Click **More info → Run anyway**, or build directly from source below.

---

## Build & Test from Source

Requirement: **.NET 10 SDK** (`net10.0-windows`, Windows x64)

```powershell
# Run unit and format tests
dotnet test tests/Prybin.Core.Tests/Prybin.Core.Tests.csproj -v minimal

# Publish single-file portable executable
dotnet publish src/Prybin.App/Prybin.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false `
  -o publish/win-x64
```

---

## License

Licensed under the [MIT License](LICENSE). See [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) for third-party component notices and [SECURITY.md](SECURITY.md) for security policy details.
