# Security Policy

## Offline & Zero-Network Guarantee

Prybin is designed to operate **100% offline**:

- `System.Net.Http` implicit using is explicitly removed in `Directory.Build.props`.
- No runtime network requests, telemetry, update checks, or analytics are performed.
- Inter-process communication for single-instance mode uses a `CurrentUserOnly` local named pipe (`Prybin_IPC_v1`).

## Archive & Document Safety Controls

All untrusted document inputs are processed with `SecurityGuard` boundaries:

- **Zip Slip Prevention:** Archive entry names are stripped to file names and sanitized against invalid characters and Windows reserved device names (`CON`, `PRN`, `AUX`, `NUL`, `COM1–9`, `LPT1–9`).
- **Zip Bomb Protection:** Enforces maximum entry count (`5,000`), per-entry uncompressed size (`256 MB`), total archive uncompressed size (`1 GB`), and suspicious compression ratio checks (`>100x` above `50 MB`).
- **Overwrite Protection:** Existing files in the destination directory are preserved and collisions are automatically numbered (`01_...`).

## Supported Versions

| Version | Supported |
| :--- | :--- |
| `1.0.x` | Yes |

## Reporting a Vulnerability

If you discover a security vulnerability (for example, a parser crash, path traversal, or memory exhaustion vector), please report it privately via GitHub Security Advisories or open a minimal issue without sharing sensitive user documents.
