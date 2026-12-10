# Security policy

## Supported versions

| Version | Supported |
| --- | --- |
| 1.x | Yes |

## Reporting a vulnerability

Please report security issues privately through GitHub Security Advisories:

<https://github.com/hataewi/webp-to-jpeg-png/security/advisories/new>

Do not open a public issue for a vulnerability.

## Scope

**WebP to JPEG/PNG** is a per-user Windows utility:

- installs under `%LOCALAPPDATA%\Programs\WebpToJpegPng`;
- writes only `HKCU` registry entries for the Explorer context menu and Add/Remove
  Programs;
- makes no network requests;
- runs a bundled Python/Pillow runtime and a small C# installer/uninstaller.

The installer is **unsigned**, so Windows SmartScreen may warn. Release assets
are accompanied by `SHA256SUMS.txt`; verify the hash before running.
