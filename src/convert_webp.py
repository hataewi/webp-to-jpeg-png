#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Convert a WebP image to JPEG or PNG.

Rules:
  * any real transparency (any pixel with alpha < 255) -> PNG
  * otherwise -> JPEG

The output is written next to the source file with the same stem.
The source .webp file is never modified.
"""

from __future__ import annotations

import argparse
import ctypes
import json
import os
import sys
import time
import traceback
import uuid
from datetime import datetime
from pathlib import Path

APP_NAME = "WebP to JPEG/PNG"

try:
    from PIL import Image, ImageOps

    _PIL_IMPORT_ERROR = None
except Exception as _exc:  # pragma: no cover - only on a broken install
    Image = None
    ImageOps = None
    _PIL_IMPORT_ERROR = _exc


DEFAULT_CONFIG = {
    "jpeg_quality": 95,
    "jpeg_subsampling": 0,
    "on_conflict": "rename",
    "preserve_metadata": True,
}


# ---------------------------------------------------------------------------
# Windows helpers
# ---------------------------------------------------------------------------

def _message_box(text: str, error: bool = True) -> None:
    if sys.platform != "win32":
        return
    try:
        user32 = ctypes.windll.user32
        user32.MessageBoxW.argtypes = [
            ctypes.c_void_p,
            ctypes.c_wchar_p,
            ctypes.c_wchar_p,
            ctypes.c_uint,
        ]
        user32.MessageBoxW.restype = ctypes.c_int
        flags = 0x00000010 | 0x00040000  # MB_ICONERROR | MB_TOPMOST
        if not error:
            flags = 0x00000040 | 0x00040000  # MB_ICONINFORMATION | MB_TOPMOST
        user32.MessageBoxW(None, text, APP_NAME, flags)
    except Exception:
        pass


def _notify_created(path: Path) -> None:
    """Ask Explorer to refresh the directory entry for a new file."""
    if sys.platform != "win32":
        return
    try:
        shell32 = ctypes.windll.shell32
        shell32.SHChangeNotify.argtypes = [
            ctypes.c_uint,
            ctypes.c_uint,
            ctypes.c_wchar_p,
            ctypes.c_wchar_p,
        ]
        shell32.SHChangeNotify.restype = None
        SHCNE_CREATE = 0x00000002
        SHCNF_PATHW = 0x0005
        shell32.SHChangeNotify(SHCNE_CREATE, SHCNF_PATHW, str(path), None)
    except Exception:
        pass


def _emit(text: str) -> None:
    """Write a diagnostic line when a console/stderr is available."""
    if sys.stderr is None:
        return
    try:
        sys.stderr.write(text.rstrip() + "\n")
        sys.stderr.flush()
    except Exception:
        pass


# ---------------------------------------------------------------------------
# Configuration / logging
# ---------------------------------------------------------------------------

def load_config(path: Path) -> tuple[dict, list[str]]:
    cfg = dict(DEFAULT_CONFIG)
    warnings: list[str] = []
    try:
        with open(path, "r", encoding="utf-8") as handle:
            user = json.load(handle)
        if isinstance(user, dict):
            for key in DEFAULT_CONFIG:
                if key in user:
                    cfg[key] = user[key]
        else:
            warnings.append("config.json must contain a JSON object; using defaults")
    except FileNotFoundError:
        pass
    except Exception as exc:
        warnings.append("could not read config.json (%s); using defaults" % exc)

    try:
        quality = int(cfg.get("jpeg_quality", 95))
    except Exception:
        quality = 95
    cfg["jpeg_quality"] = max(1, min(100, quality))

    try:
        subsampling = int(cfg.get("jpeg_subsampling", 0))
    except Exception:
        subsampling = 0
    if subsampling not in (0, 1, 2):
        subsampling = 0
    cfg["jpeg_subsampling"] = subsampling

    on_conflict = str(cfg.get("on_conflict", "rename")).lower()
    if on_conflict not in ("rename", "overwrite", "skip"):
        on_conflict = "rename"
    cfg["on_conflict"] = on_conflict
    cfg["preserve_metadata"] = bool(cfg.get("preserve_metadata", True))
    return cfg, warnings


def write_log(log_dir: Path, text: str) -> None:
    try:
        log_dir.mkdir(parents=True, exist_ok=True)
        log_name = "convert-%s.log" % datetime.now().strftime("%Y-%m-%d")
        log_path = log_dir / log_name
        with open(log_path, "a", encoding="utf-8") as handle:
            handle.write(text.rstrip() + "\n")
    except Exception:
        pass


# ---------------------------------------------------------------------------
# Conversion
# ---------------------------------------------------------------------------

def has_transparency(image) -> bool:
    """Return True only when the image contains a pixel with alpha < 255."""
    if "A" not in image.getbands():
        if image.mode == "P" and "transparency" in image.info:
            converted = image.convert("RGBA")
            try:
                return converted.getchannel("A").getextrema()[0] < 255
            finally:
                converted.close()
        return False

    alpha = image.getchannel("A")
    return alpha.getextrema()[0] < 255


def _choose_target(source: Path, transparent: bool, on_conflict: str) -> Path | None:
    extension = ".png" if transparent else ".jpg"
    target = source.with_suffix(extension)

    if on_conflict == "overwrite":
        return target

    if not target.exists():
        return target

    if on_conflict == "skip":
        return None

    for index in range(1, 1000):
        candidate = target.with_name("%s (%d)%s" % (target.stem, index, target.suffix))
        if not candidate.exists():
            return candidate
    raise RuntimeError("too many files with the same name")


def _friendly_error(exc: Exception) -> str:
    if Image is not None and isinstance(exc, Image.UnidentifiedImageError):
        return "the file is damaged or is not a WEBP image"
    if isinstance(exc, FileNotFoundError):
        return "the file was not found"
    if isinstance(exc, PermissionError):
        return "access denied"
    if isinstance(exc, OSError) and getattr(exc, "winerror", None) in (5, 32):
        return "the file is in use or access is denied"
    return str(exc) or exc.__class__.__name__


def convert_one(source: Path, config: dict, log_dir: Path) -> Path | None:
    source = source.resolve()
    started = time.time()

    if not source.is_file():
        raise FileNotFoundError(str(source))
    if source.suffix.lower() != ".webp":
        raise ValueError("this is not a .webp file: %s" % source.name)
    if _PIL_IMPORT_ERROR is not None:
        raise RuntimeError("Pillow is not available: %s" % _PIL_IMPORT_ERROR)

    original_size = source.stat().st_size

    with Image.open(source) as opened:
        original_format = opened.format
        if original_format != "WEBP":
            raise ValueError(
                "the file is not a WEBP image (detected format: %s)"
                % (original_format or "unknown")
            )

        animated = bool(getattr(opened, "is_animated", False))
        frames = int(getattr(opened, "n_frames", 1) or 1)
        if animated:
            opened.seek(0)
        opened.load()

        transparent = has_transparency(opened)
        icc_profile = opened.info.get("icc_profile")
        exif = opened.info.get("exif")

        image = ImageOps.exif_transpose(opened)
        try:
            if image is not opened:
                icc_profile = image.info.get("icc_profile", icc_profile)
                exif = image.info.get("exif", exif)

            target = _choose_target(source, transparent, config["on_conflict"])
            if target is None:
                write_log(
                    log_dir,
                    "%s SKIP %s -> existing %s"
                    % (
                        datetime.now().isoformat(timespec="seconds"),
                        source,
                        source.with_suffix(".png" if transparent else ".jpg"),
                    ),
                )
                return None

            temp = target.with_name(
                ".%s.%s.tmp" % (target.name, uuid.uuid4().hex)
            )
            try:
                if transparent:
                    output = image if image.mode == "RGBA" else image.convert("RGBA")
                    try:
                        save_kwargs = {
                            "format": "PNG",
                            "compress_level": 6,
                        }
                        if config["preserve_metadata"] and icc_profile:
                            save_kwargs["icc_profile"] = icc_profile
                        output.save(temp, **save_kwargs)
                    finally:
                        if output is not image:
                            output.close()
                else:
                    output = image.convert("RGB")
                    try:
                        save_kwargs = {
                            "format": "JPEG",
                            "quality": config["jpeg_quality"],
                            "subsampling": config["jpeg_subsampling"],
                            "optimize": False,
                        }
                        if config["preserve_metadata"] and icc_profile:
                            save_kwargs["icc_profile"] = icc_profile
                        if config["preserve_metadata"] and exif:
                            save_kwargs["exif"] = exif
                        output.save(temp, **save_kwargs)
                    finally:
                        output.close()

                os.replace(temp, target)
            except Exception:
                try:
                    temp.unlink()
                except Exception:
                    pass
                raise

            _notify_created(target)

            elapsed = time.time() - started
            write_log(
                log_dir,
                "%s OK %s -> %s | %s | %dx%d | %d -> %d bytes | %.2fs%s%s"
                % (
                    datetime.now().isoformat(timespec="seconds"),
                    source,
                    target,
                    "PNG(alpha)" if transparent else "JPEG",
                    image.width,
                    image.height,
                    original_size,
                    target.stat().st_size,
                    elapsed,
                    " | animated:first-frame(%d)" % frames if animated else "",
                    " | skipped-exif" if (exif and not config["preserve_metadata"]) else "",
                ),
            )
            return target
        finally:
            if image is not opened:
                image.close()


# ---------------------------------------------------------------------------
# Entry point
# ---------------------------------------------------------------------------

def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="convert_webp.py",
        description="Convert WEBP to JPEG (opaque) or PNG (transparent).",
    )
    parser.add_argument("--no-ui", action="store_true", help="do not show MessageBox dialogs")
    parser.add_argument("--config", default=None, help="path to config.json")
    parser.add_argument("--log", default=None, help="directory for the conversion log")
    parser.add_argument("files", nargs="+", help="one or more .webp files")
    return parser


def main(argv: list[str] | None = None) -> int:
    args = build_parser().parse_args(argv)
    base_dir = Path(__file__).resolve().parent
    config_path = Path(args.config) if args.config else base_dir / "config.json"
    log_dir = Path(args.log) if args.log else base_dir / "logs"

    if _PIL_IMPORT_ERROR is not None:
        message = (
            "Pillow is not available. The bundled runtime is damaged.\n\n"
            "Reinstall the application.\n\nDetails: %s" % _PIL_IMPORT_ERROR
        )
        if args.no_ui:
            _emit(message)
        else:
            _message_box(message)
        return 2

    config, warnings = load_config(config_path)
    for warning in warnings:
        write_log(log_dir, "%s CONFIG %s" % (datetime.now().isoformat(timespec="seconds"), warning))

    exit_code = 0
    for item in args.files:
        source = Path(item)
        try:
            convert_one(source, config, log_dir)
        except Exception as exc:
            exit_code = 1
            reason = _friendly_error(exc)
            write_log(
                log_dir,
                "%s ERROR %s | %s\n%s"
                % (
                    datetime.now().isoformat(timespec="seconds"),
                    source,
                    reason,
                    traceback.format_exc().rstrip(),
                ),
            )
            message = "Could not convert:\n%s\n\n%s" % (source.name, reason)
            if args.no_ui:
                _emit(message)
            else:
                _message_box(message)
    return exit_code


if __name__ == "__main__":
    sys.exit(main())

