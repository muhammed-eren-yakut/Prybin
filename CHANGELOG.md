# Changelog

All notable changes to **Prybin** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - 2026-01-01

### Added
- **PDF Extraction:** Raw JPEG (`DCTDecode`), transparency-composited `SMask` PNG, `CMYK → RGB` conversion, `FlateDecode`, nested `Form XObject` recursion, and embedded attachments via PDFium + PdfPig.
- **Office & Open Document Extraction:** `.docx`, `.pptx`, `.xlsx`, `.epub`, `.odt`, `.odp`, and `.ods` media extraction (PNG, JPEG, GIF, BMP, TIFF, WebP, SVG, EMF/WMF, MP3, WAV, M4A, OGG, FLAC, MP4, WebM, MOV, AVI).
- **Smart Filters:** Background detection for PDF, PPTX, and ODP slides (`BackgroundDetector`), configurable small-icon thresholds, and SHA-256 deduplication.
- **Security Controls:** Zip Slip path sanitization, Zip Bomb bounds, Windows reserved device name protection, and non-overwriting numbered output filenames (`01_...`).
- **Windows Desktop Integration:** Portable single-file `.exe`, `Topmost` toggle, System Tray background mode, `--minimized` startup option, `--extract-now` silent extraction, single-instance IPC with multi-file debounce, `HKCU` context menu for supported formats, System/Dark/Light themes, and English/Turkish localization.
- **Preview:** Thumbnail grid with kind filters and high-resolution Lightbox preview (double-click or magnifier button), plus optional `.emf`/`.wmf` → PNG conversion.
