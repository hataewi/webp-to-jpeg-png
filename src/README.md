# WebP to JPEG/PNG

A small Windows program that adds **Convert WEBP to JPEG/PNG** to the context
menu of `.webp` files.

- If the image has real transparency (at least one pixel with alpha < 255),
  a **PNG** file is created.
- Otherwise a **JPEG** file is created (quality 95).
- The new file is written next to the source with the same name:
  `photo.webp` → `photo.jpg` or `photo.png`. The source `.webp` is never
  modified.
- If the target already exists, `photo (1).jpg` is created by default
  (configurable).

## Requirements

- Windows 10 x64 (1903 or later) or Windows 11 x64.
- .NET Framework 4.8, which is already part of these Windows versions. It is
  used only by the installer and uninstaller.
- Python, Pillow, ImageMagick, .NET 10 and an internet connection are **not**
  required: the app runs on a private portable Python 3.12 + Pillow runtime
  included in the installer.
- Administrator rights are not required.

## Installation

1. Run the installer from File Explorer. Do not launch it from a sandboxed or
   remote file preview; those environments may not be allowed to write to
   `%LOCALAPPDATA%`.
2. Click **Install**. The app is installed to
   `%LOCALAPPDATA%\Programs\WebpToJpegPng`.
3. Right-click a `.webp` file and choose
   **Convert WEBP to JPEG/PNG**.

The installer is unsigned, so Windows SmartScreen may show a warning:
**More info → Run anyway**. The installer does not access the internet.

## Usage

- You can select several `.webp` files at once; Explorer starts one conversion
  process per file.
- File names with spaces and non-Latin characters are supported, as is the
  `.WEBP` extension.
- Successful conversions are silent. On error, a dialog appears and details
  are written to `logs\convert-YYYY-MM-DD.log` in the install directory.
- Animated WebP: only the **first frame** is converted.
- EXIF orientation is applied to the pixels when possible; the ICC profile is
  preserved.

## Settings

Edit `config.json` in the install directory:

```json
{
  "jpeg_quality": 95,
  "jpeg_subsampling": 0,
  "on_conflict": "rename",
  "preserve_metadata": true
}
```

- `jpeg_quality` — JPEG quality, 1–100.
- `jpeg_subsampling` — 0 (4:4:4), 1 (4:2:2), or 2 (4:2:0).
- `on_conflict` — `rename` (default, append ` (1)`), `overwrite`, or `skip`.
- `preserve_metadata` — keep ICC/EXIF when possible.

No restart is needed after changing the configuration.

## Uninstall

- **Settings** → **Apps** → **WebP to JPEG/PNG (context menu)** →
  **Uninstall**, or
- run `Uninstall.exe` from the install directory.

The context-menu item, the installed-apps entry, and the program files are
removed. Administrator rights are not required.

## If the menu item does not appear

1. Make sure the installation completed without errors.
2. Restart Explorer (Task Manager → Explorer → Restart) or reboot.
3. Make sure the file has a real `.webp` extension (not `.webp.txt`).
4. Run the installer again — it is idempotent.

## Limitations

- 64-bit Windows only.
- Only `.webp` files; folders and other formats are not processed.
- Animated WebP → first frame only.
- Multiple selected files are processed by separate processes; selecting
  dozens of files can be resource-intensive.
- The installer is unsigned.
- If the install directory is moved manually, the menu item stops working;
  run the installer again.

## Security

- Per-user installation: `%LOCALAPPDATA%` and `HKCU`, no UAC.
- No services, autostart entries, PATH changes, or file-association changes.
- No network requests.
- Python 3.12 and Pillow are bundled; see `THIRD_PARTY_NOTICES.md`,
  `LICENSES/`, and `PYTHON_LICENSE.txt`.
