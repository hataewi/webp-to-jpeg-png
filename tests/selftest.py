#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""Self-tests for the WEBP -> JPEG/PNG converter.

The tests create their fixtures in a working directory and run the
converter as a separate process, exactly as the context-menu command does.

Usage:
    python selftest.py
    python selftest.py --python ...\python.exe --converter ...\convert_webp.py
"""

from __future__ import annotations

import argparse
import hashlib
import importlib.util
import json
import os
import shutil
import subprocess
import sys
import tempfile
import traceback
from pathlib import Path

sys.dont_write_bytecode = True

from PIL import Image, ImageDraw  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_CONVERTER = ROOT / "src" / "convert_webp.py"


class TestFailure(AssertionError):
    pass


def check(condition, message):
    if not condition:
        raise TestFailure(message)


def sha256(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def make_fixtures(base):
    base = Path(base)

    # Opaque RGB image
    opaque = Image.new("RGB", (48, 32), (30, 60, 120))
    draw = ImageDraw.Draw(opaque)
    draw.rectangle([0, 0, 23, 31], fill=(220, 40, 40))
    opaque.save(base / "opaque.webp", "WEBP", quality=90)
    opaque.close()

    # Transparent RGBA image with an opaque red centre
    alpha = Image.new("RGBA", (48, 32), (0, 0, 0, 0))
    draw = ImageDraw.Draw(alpha)
    draw.rectangle([8, 8, 39, 23], fill=(255, 0, 0, 255))
    alpha.save(base / "alpha.webp", "WEBP", quality=90)
    alpha.close()

    # RGBA with a fully opaque alpha channel
    opaque_alpha = Image.new("RGBA", (16, 16), (0, 128, 255, 255))
    opaque_alpha.save(base / "opaque_alpha.webp", "WEBP", quality=90)
    opaque_alpha.close()

    # Animated WebP: first frame is opaque red, the rest are ignored
    frames = []
    for index in range(3):
        frame = Image.new("RGB", (16, 16), (min(255, 40 + index * 80), 0, 0))
        frames.append(frame)
    frames[0].save(
        base / "anim.webp",
        "WEBP",
        save_all=True,
        append_images=frames[1:],
        duration=100,
        loop=0,
        quality=90,
    )
    for frame in frames:
        frame.close()

    shutil.copyfile(base / "opaque.webp", base / "UPPER.WEBP")
    shutil.copyfile(base / "opaque.webp", base / "\u0438\u043c\u044f \u0441 \u043f\u0440\u043e\u0431\u0435\u043b\u043e\u043c.webp")
    shutil.copyfile(base / "opaque.webp", base / "collision.webp")
    shutil.copyfile(base / "opaque.webp", base / "overwrite.webp")
    shutil.copyfile(base / "opaque.webp", base / "skip.webp")
    shutil.copyfile(base / "opaque.webp", base / "invalid.webp")

    (base / "collision.jpg").write_bytes(b"SENTINEL")
    (base / "overwrite.jpg").write_bytes(b"SENTINEL")
    (base / "skip.jpg").write_bytes(b"SENTINEL")

    (base / "bad.webp").write_bytes(b"this is not a webp image")
    fake = Image.new("RGB", (8, 8), (1, 2, 3))
    fake.save(base / "fake.webp", "JPEG")
    fake.close()

    (base / "invalid.json").write_text("{not json", encoding="utf-8")
    (base / "overwrite.json").write_text(
        json.dumps({"on_conflict": "overwrite"}), encoding="utf-8"
    )
    (base / "skip.json").write_text(
        json.dumps({"on_conflict": "skip"}), encoding="utf-8"
    )


class Runner:
    def __init__(self, python, converter, workdir, logdir):
        self.python = str(python)
        self.converter = str(converter)
        self.workdir = str(workdir)
        self.logdir = str(logdir)
        self.count = 0
        self.failures = []

    def run(self, *files, config=None, expect=0):
        cmd = [self.python, self.converter, "--no-ui", "--log", self.logdir]
        if config is not None:
            cmd += ["--config", str(config)]
        cmd += [str(f) for f in files]
        try:
            proc = subprocess.run(
                cmd,
                cwd=self.workdir,
                stdout=subprocess.PIPE,
                stderr=subprocess.PIPE,
                text=True,
                encoding="utf-8",
                errors="replace",
                timeout=120,
            )
            code = proc.returncode
            out = proc.stdout or ""
            err = proc.stderr or ""
        except OSError:
            # In a very restricted sandbox piped stdio may be unavailable;
            # inherit it and rely on file checks.
            proc = subprocess.run(cmd, cwd=self.workdir, timeout=120)
            code = proc.returncode
            out = ""
            err = ""
        check(code == expect, "exit code %r, expected %r\nstdout:\n%s\nstderr:\n%s" % (code, expect, out, err))
        return code, out, err

    def test(self, name):
        def decorator(func):
            self.count += 1
            try:
                func()
                print("[PASS] %s" % name)
            except Exception as exc:
                self.failures.append((name, exc))
                print("[FAIL] %s: %s" % (name, exc))
                traceback.print_exc()
            return func

        return decorator


def load_converter_module(converter_path):
    spec = importlib.util.spec_from_file_location("convert_webp_under_test", str(converter_path))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def main(argv=None):
    parser = argparse.ArgumentParser()
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--converter", default=str(DEFAULT_CONVERTER))
    parser.add_argument("--workdir", default=str(ROOT / "build" / "selftest-temp"))
    parser.add_argument("--keep", action="store_true", help="keep the test directory")
    args = parser.parse_args(argv)

    python = Path(args.python)
    converter = Path(args.converter)
    if not python.is_file():
        print("Python not found: %s" % python)
        return 2
    if not converter.is_file():
        print("Converter not found: %s" % converter)
        return 2

    temp_root = Path(args.workdir).resolve()
    if temp_root.exists():
        shutil.rmtree(temp_root, ignore_errors=True)
    temp_root.mkdir(parents=True, exist_ok=True)
    logdir = temp_root / "logs"
    logdir.mkdir()
    success = False
    try:
        make_fixtures(temp_root)
        runner = Runner(python, converter, temp_root, logdir)
        module = load_converter_module(converter)

        @runner.test("opaque RGB -> JPEG")
        def _opaque():
            source = temp_root / "opaque.webp"
            before = sha256(source)
            runner.run(source)
            target = temp_root / "opaque.jpg"
            check(target.is_file(), "opaque.jpg was not created")
            check(sha256(source) == before, "source .webp changed")
            check(not (temp_root / "opaque.png").exists(), "unexpected PNG")
            with Image.open(target) as image:
                check(image.format == "JPEG", "wrong output format: %s" % image.format)
                check(image.size == (48, 32), "wrong size: %s" % (image.size,))

        @runner.test("transparent RGBA -> PNG with alpha")
        def _alpha():
            runner.run(temp_root / "alpha.webp")
            target = temp_root / "alpha.png"
            check(target.is_file(), "alpha.png was not created")
            check(not (temp_root / "alpha.jpg").exists(), "unexpected JPEG")
            with Image.open(target) as image:
                check(image.format == "PNG", "wrong output format: %s" % image.format)
                check("A" in image.getbands(), "alpha channel lost")
                image.load()
                check(image.getpixel((0, 0))[3] == 0, "corner is not transparent")
                check(image.getpixel((20, 16))[3] == 255, "centre is not opaque")

        @runner.test("fully opaque RGBA -> JPEG")
        def _opaque_alpha():
            runner.run(temp_root / "opaque_alpha.webp")
            check((temp_root / "opaque_alpha.jpg").is_file(), "opaque_alpha.jpg missing")
            check(not (temp_root / "opaque_alpha.png").exists(), "unexpected PNG")

        @runner.test("animated WebP -> one static output")
        def _animated():
            with Image.open(temp_root / "anim.webp") as image:
                check(bool(getattr(image, "is_animated", False)), "fixture is not animated")
            runner.run(temp_root / "anim.webp")
            check((temp_root / "anim.jpg").is_file() or (temp_root / "anim.png").is_file(), "no output")
            check(not (temp_root / "anim (1).jpg").exists(), "unexpected second output")

        @runner.test("uppercase .WEBP")
        def _uppercase():
            runner.run(temp_root / "UPPER.WEBP")
            check((temp_root / "UPPER.jpg").is_file(), "UPPER.jpg missing")

        @runner.test("Cyrillic name with spaces")
        def _unicode():
            source = temp_root / "\u0438\u043c\u044f \u0441 \u043f\u0440\u043e\u0431\u0435\u043b\u043e\u043c.webp"
            runner.run(source)
            target = temp_root / "\u0438\u043c\u044f \u0441 \u043f\u0440\u043e\u0431\u0435\u043b\u043e\u043c.jpg"
            check(target.is_file(), "Cyrillic target missing")

        @runner.test("existing target -> (1) suffix")
        def _collision():
            sentinel = (temp_root / "collision.jpg").read_bytes()
            runner.run(temp_root / "collision.webp")
            check((temp_root / "collision (1).jpg").is_file(), "collision (1).jpg missing")
            check((temp_root / "collision.jpg").read_bytes() == sentinel, "existing file overwritten")

        @runner.test("on_conflict=overwrite")
        def _overwrite():
            runner.run(temp_root / "overwrite.webp", config=temp_root / "overwrite.json")
            check((temp_root / "overwrite.jpg").read_bytes() != b"SENTINEL", "file was not overwritten")
            with Image.open(temp_root / "overwrite.jpg") as image:
                check(image.format == "JPEG", "overwritten file is not JPEG")

        @runner.test("on_conflict=skip")
        def _skip():
            runner.run(temp_root / "skip.webp", config=temp_root / "skip.json")
            check((temp_root / "skip.jpg").read_bytes() == b"SENTINEL", "file was overwritten")
            check(not (temp_root / "skip (1).jpg").exists(), "unexpected renamed file")

        @runner.test("corrupt file -> error, no output")
        def _bad():
            runner.run(temp_root / "bad.webp", expect=1)
            check(not (temp_root / "bad.jpg").exists(), "output created for corrupt file")
            check(not (temp_root / "bad.png").exists(), "output created for corrupt file")

        @runner.test("renamed JPEG -> error, no output")
        def _fake():
            runner.run(temp_root / "fake.webp", expect=1)
            check(not (temp_root / "fake.jpg").exists(), "output created for fake file")

        @runner.test("invalid config -> defaults")
        def _invalid_config():
            runner.run(temp_root / "invalid.webp", config=temp_root / "invalid.json")
            check((temp_root / "invalid.jpg").is_file(), "conversion failed with invalid config")

        @runner.test("no temporary files left")
        def _no_tmp():
            leftovers = list(temp_root.glob(".*.tmp"))
            check(not leftovers, "temporary files left: %s" % leftovers)

        @runner.test("log contains OK and ERROR")
        def _log():
            logs = list(logdir.glob("*.log"))
            check(bool(logs), "no log file")
            text = "".join(path.read_text(encoding="utf-8") for path in logs)
            check(" OK " in text, "no OK entry in log")
            check(" ERROR " in text, "no ERROR entry in log")

        @runner.test("alpha decision unit test")
        def _unit_alpha():
            cases = [
                (Image.new("RGB", (4, 4), (1, 2, 3)), False),
                (Image.new("RGBA", (4, 4), (1, 2, 3, 255)), False),
                (Image.new("RGBA", (4, 4), (1, 2, 3, 0)), True),
            ]
            for image, expected in cases:
                try:
                    actual = bool(module.has_transparency(image))
                finally:
                    image.close()
                check(actual == expected, "expected %s, got %s" % (expected, actual))

        print("")
        if runner.failures:
            print("FAILED %d of %d tests" % (len(runner.failures), runner.count))
            for name, exc in runner.failures:
                print("  - %s: %s" % (name, exc))
            return 1
        print("PASS %d/%d" % (runner.count, runner.count))
        success = True
        return 0
    finally:
        if success and not args.keep:
            shutil.rmtree(temp_root, ignore_errors=True)
        else:
            print("Temporary directory kept: %s" % temp_root)


if __name__ == "__main__":
    sys.exit(main())
