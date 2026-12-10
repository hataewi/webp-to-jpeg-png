# Changelog

## 1.0.0 - 2026-12-10

Initial public release.

- Adds **Convert WEBP to JPEG/PNG** to the Windows Explorer context menu for
  `.webp` files.
- Saves transparent images as PNG and opaque images as JPEG.
- Writes the output next to the source with the same name; the source file is
  never modified.
- Handles name collisions by creating `name (1).jpg` / `name (1).png` by
  default; configurable in `config.json`.
- Works with multiple selected files, Cyrillic/space file names, and the
  `.WEBP` extension.
- Self-contained installer: includes a private Python 3.12 + Pillow runtime.
- Per-user installation without administrator rights; no network requests.
- English user interface, MIT license, unsigned installer.
