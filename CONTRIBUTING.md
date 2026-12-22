# Contributing

Thanks for your interest in **WebP to JPEG/PNG**.

## Requirements

- Windows 10/11 x64.
- Python 3.12 x64 (tested with 3.12.10).
- Pillow 13.0.0 (from `requirements-build.txt`).
- .NET Framework 4.8 (`csc.exe`).
- Windows PowerShell 5.1.

No internet access is needed for the build itself.

## Build

```powershell
python -m pip install -r requirements-build.txt
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

The script stages a portable Python runtime, runs `tests/selftest.py`, creates
`build/payload.zip`, and produces:

```
dist\WebPToJpegPng-Setup-<version>.exe
dist\SHA256SUMS.txt
```

`build/` and `dist/` are ignored by git; do not commit build artifacts.

## Tests

```powershell
python -m pip install -r requirements-build.txt
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\install-test.ps1 -SetupPath .\dist\WebPToJpegPng-Setup-1.0.1.exe
```

`install-test.ps1` performs a real per-user install in a temporary directory,
checks the registry and converter, and uninstalls. It must be run in a normal
Windows session (not from a sandboxed preview), because it writes to `HKCU`.

## Pull requests

- Keep the installer self-contained; do not add runtime dependencies that must
  be installed on the target machine.
- Keep user-facing text in English.
- Update `CHANGELOG.md` for user-visible changes.
- Bump `VERSION` for a release; the release workflow checks the tag against it.
- Do not commit `dist/`, `build/`, logs, or personal paths.
- Add screenshots under `docs/` only when they are intentionally provided.
- Test the converter self-tests and, where possible, the installer.

By contributing, you agree that your changes are licensed under the MIT
license of this project.
