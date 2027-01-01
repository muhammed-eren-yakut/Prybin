# Contributing to Prybin

Thank you for your interest in contributing to **Prybin**!  
Prybin is built around a strict privacy-first principle: **100% offline execution with zero runtime network requests**.

---

## Development Environment

- **OS:** Windows 10 or Windows 11 (x64)
- **SDK:** [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`net10.0-windows`)
- **IDE:** Visual Studio 2022/2026, JetBrains Rider, or VS Code with C# Dev Kit

---

## Getting Started

1. Fork and clone the repository:
   ```powershell
   git clone https://github.com/muhammed-eren-yakut/Prybin.git
   cd Prybin
   ```
2. Restore and build the solution:
   ```powershell
   dotnet restore Prybin.slnx
   dotnet build Prybin.slnx -c Release
   ```
3. Run the test suite:
   ```powershell
   dotnet test tests/Prybin.Core.Tests/Prybin.Core.Tests.csproj -c Release --verbosity minimal
   ```

---

## Project Architecture

```text
src/
├── Prybin.Core/          # Pure extraction, filtering, security, and thumbnail logic (no WPF dependency)
│   ├── Extractors/       # PdfMediaExtractor (PDFium + PdfPig), ZipMediaExtractor (Office/EPUB/ODF)
│   ├── Models/           # MediaItem, ExtractionOptions, ScanResult, DocumentWarning
│   ├── Security/         # SecurityGuard (Zip Slip, Zip Bomb, reserved names, path caps)
│   └── Services/         # ExtractionCoordinator, BackgroundDetector, DeduplicationService, EmfConverter
└── Prybin.App/           # WPF desktop UI, MVVM ViewModels, localization (.resx), Windows integration
tests/
└── Prybin.Core.Tests/    # xUnit unit and format verification tests
```

---

## Code & Security Guidelines

- **Zero Network Rule:** Never introduce `System.Net.Http`, telemetry, update checks, or analytics. `System.Net.Http` implicit usings are intentionally removed in `Directory.Build.props`.
- **Core / UI Separation:** Keep all parsing, filtering, and security checks inside `Prybin.Core` without UI dependencies.
- **Security Boundaries:** Any new archive or document extractor must respect `SecurityGuard` limits (Zip Slip, Zip Bomb, Windows reserved device names, and non-overwriting output paths).
- **Tests Required:** Bug fixes and new format/filter features must include unit tests in `tests/Prybin.Core.Tests`.
- **Clean Builds:** Ensure `dotnet build Prybin.slnx -c Release` finishes with **0 errors and 0 warnings**.

---

## Submitting a Pull Request

1. Create a feature branch from `main` (e.g. `feat/webp-metadata` or `fix/pdf-smask`).
2. Keep changes focused and minimal.
3. Verify all tests pass and no secrets or local tooling files are included.
4. Open a Pull Request describing the change and how it was tested.

For security vulnerabilities, please follow [SECURITY.md](SECURITY.md).
