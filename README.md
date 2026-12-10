<p align="center">
  <img src="docs/icon.png" width="128" height="128" alt="WebP to JPEG/PNG icon">
</p>

<h1 align="center">WebP to JPEG/PNG</h1>

<p align="center">
  Adds <b>Convert WEBP to JPEG/PNG</b> to the Windows Explorer context menu.<br>
  Transparent images become PNG; opaque images become JPEG.
</p>

<p align="center">
  <a href="https://github.com/hataewi/webp-to-jpeg-png/actions/workflows/build.yml"><img src="https://github.com/hataewi/webp-to-jpeg-png/actions/workflows/build.yml/badge.svg" alt="Build status"></a>
  <a href="https://github.com/hataewi/webp-to-jpeg-png/releases/latest"><img src="https://img.shields.io/github/v/release/hataewi/webp-to-jpeg-png" alt="Latest release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/hataewi/webp-to-jpeg-png" alt="MIT license"></a>
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4" alt="Windows 10 and 11">
</p>

<p align="center">
  <a href="https://github.com/hataewi/webp-to-jpeg-png/releases/latest"><b>Download the latest release</b></a>
</p>

<!-- Add screenshots here later, for example:
     ![Context menu](docs/screenshot-context-menu.png)
-->

## Features

- Right-click one or more `.webp` files and choose **Convert WEBP to JPEG/PNG**.
- Any real transparency (at least one pixel with alpha < 255) produces a
  **PNG** file with alpha.
- Fully opaque images produce a **JPEG** at quality 95.
- The output is written next to the source with the same name:
  `photo.webp` → `photo.jpg` or `photo.png`.
- The source `.webp` is never modified.
- Name collisions become `photo (1).jpg` by default; this is configurable.
- Works with Cyrillic/space file names and the `.WEBP` extension.
- Silent success; errors are shown in a dialog and written to a log.
- No administrator rights, no network requests, no background services.
- The installer is self-contained: it includes a private Python 3.12 + Pillow
  runtime, so no separate Python/Pillow/ImageMagick installation is needed.

## How it works

1. Explorer starts the installed `pythonw.exe` with `convert_webp.py`.
2. Pillow decodes the WebP image and checks the actual minimum alpha value.
3. The converter writes a PNG (transparent) or JPEG (opaque) next to the source
   using an atomic temporary file.
4. Explorer is notified so the new file appears immediately.

Animated WebP files are converted using their first frame only.

## Requirements

- Windows 10 x64 (1903 or later) or Windows 11 x64.
- .NET Framework 4.8, included with these Windows versions. It is used only by
  the installer and uninstaller.
- No separate Python, Pillow, ImageMagick, or .NET 10 installation.
- No administrator rights.

## Installation

1. Download `WebPToJpegPng-Setup-1.0.0.exe` from the
   [latest release](https://github.com/hataewi/webp-to-jpeg-png/releases/latest).
2. Run it from File Explorer and click **Install**.
3. Right-click a `.webp` file and choose **Convert WEBP to JPEG/PNG**.

The app installs to `%LOCALAPPDATA%\Programs\WebpToJpegPng` and writes only
`HKCU` registry entries. It appears in **Settings → Apps** as
**WebP to JPEG/PNG (context menu)**.

The installer is unsigned, so Windows SmartScreen may show a warning:
**More info → Run anyway**. Verify the download with `SHA256SUMS.txt` from the
same release.

## Usage

- Select one or several `.webp` files, right-click, and choose the menu item.
- The converter creates the output next to each source file.
- If the target already exists, the default behavior is to create
  `name (1).jpg` / `name (1).png`.
- A failed conversion opens an error dialog and records details in
  `logs\convert-YYYY-MM-DD.log` in the install directory.
- Animated WebP: only the first frame is converted.

## Configuration

Edit `config.json` in the install directory:

```json
{
  "jpeg_quality": 95,
  "jpeg_subsampling": 0,
  "on_conflict": "rename",
  "preserve_metadata": true
}
```

| Key | Values | Description |
| --- | --- | --- |
| `jpeg_quality` | 1–100 | JPEG quality. |
| `jpeg_subsampling` | 0, 1, 2 | 4:4:4, 4:2:2, or 4:2:0. |
| `on_conflict` | `rename`, `overwrite`, `skip` | Behavior when the target exists. |
| `preserve_metadata` | `true`/`false` | Keep ICC/EXIF data when possible. |

No restart is needed after editing the file.

## Uninstall

Use **Settings → Apps → WebP to JPEG/PNG (context menu) → Uninstall**, or run
`Uninstall.exe` from the install directory. The menu item, Add/Remove entry,
and program files are removed. No administrator rights are required.

## Build from source

Build requirements:

- Windows 10/11 x64.
- Python 3.12 x64 (tested with 3.12.7).
- Pillow 12.3.0 (`pip install -r requirements-build.txt`).
- .NET Framework 4.8 (`csc.exe`).
- Windows PowerShell 5.1.

```powershell
python -m pip install -r requirements-build.txt
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

The build:

1. stages a portable Python runtime in `build\portable`;
2. runs `tests/selftest.py` (15 tests);
3. creates `build\payload.zip`;
4. compiles `dist\WebPToJpegPng-Setup-<version>.exe` and
   `dist\SHA256SUMS.txt`.

`build/` and `dist/` are ignored by git. Release binaries are produced by the
GitHub Actions workflows, not committed to the repository.

## Testing

- Converter self-tests: `tests/selftest.py`, run automatically by `build.ps1`.
- Full installer test:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\install-test.ps1 `
  -SetupPath .\dist\WebPToJpegPng-Setup-1.0.0.exe
```

The install test writes to `HKCU` and must run in a normal Windows session, not
from a sandboxed file preview.

## Project layout

```
src/convert_webp.py       converter
src/config.json           default configuration
src/setup/*.cs            installer, uninstaller, shared registry code
tests/selftest.py         converter tests
tests/install-test.ps1    end-to-end silent install/uninstall test
build.ps1                 portable runtime + payload + setup build
assets/app.ico            application icon
docs/icon.png             README icon
docs/release-notes/       GitHub release notes
LICENSES/                 Python, Pillow, libwebp license texts
```

## Limitations

- 64-bit Windows only.
- Only `.webp` files; folders and other formats are not processed.
- Animated WebP → first frame only.
- Multiple selected files are processed by separate processes; selecting
  dozens of files can be resource-intensive.
- The installer is unsigned.
- If the install directory is moved manually, the menu item stops working;
  run the installer again.

## Security and privacy

- Per-user installation in `%LOCALAPPDATA%`, registry writes only to `HKCU`.
- No services, autostart entries, PATH changes, or file-association changes.
- No network requests.
- The bundled Python/Pillow runtime is used only by the converter.
- Verify release assets with `SHA256SUMS.txt`.
- Report security issues privately through GitHub Security Advisories; see
  [SECURITY.md](SECURITY.md).

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Please keep the installer
self-contained, user-facing text in English, and do not commit build artifacts.

## License

[MIT](LICENSE) © 2026 hataewi.

Third-party components are covered by their own licenses; see
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) and [LICENSES/](LICENSES/).

## Acknowledgements

- [Python](https://www.python.org/) and [Pillow](https://python-pillow.org/)
  provide the bundled image runtime.
- [libwebp](https://chromium.googlesource.com/webm/libwebp) provides WebP
  decoding/encoding inside Pillow.
- Application icon generated with AI by hataewi.
