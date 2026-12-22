# Changelog

## 1.0.1 - 2026-12-22

Security and maintenance release. Upgrading from 1.0.0 is recommended.

- Updated the bundled Pillow from 12.3.0 to 13.0.0. This resolves all 43
  Dependabot advisories reported against 12.3.0 (5 critical, 24 high,
  14 medium); every one has 13.0.0 as its first patched version.
- Updated the bundled Python runtime from 3.12.7 to 3.12.10.
- Strengthened the installer's existing-directory guard: a non-empty target
  directory is now replaced only when it contains all previous-installation
  markers (`pythonw.exe`, `convert_webp.py`, `Uninstall.exe`). Previously any
  directory containing `pythonw.exe` could be overwritten via `/DIR=`.
- Extended the installer test with the unrelated-directory guard and quoted
  `/DIR=` paths so install paths containing spaces work.
- Updated third-party notices for Pillow 13.0.0 (MIT-CMU license).
- No changes to conversion behavior, configuration, or the context-menu entry.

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
