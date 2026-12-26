"""Build the mod from local fix4 inputs. The repository stores only edits."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil

ROOT = Path(__file__).resolve().parent
MANIFEST = ROOT / "fix4-base.json"
PATCHES = ROOT / "patches"


def digest(data):
    return hashlib.sha256(data).hexdigest()


def checked(path, expected):
    data = path.read_bytes()
    if digest(data) != expected:
        raise ValueError(f"Unexpected SHA-256 for {path}")
    return data


def edits(text):
    """Each header gives a zero-based source line offset and deletion count."""
    if not text.endswith("\n"):
        raise ValueError("Missing final newline")
    blocks = []
    cursor = 0
    for line in text[:-1].split("\n"):
        header = re.fullmatch(r"@@ (\d+) (\d+)", line)
        if header:
            start, count = map(int, header.groups())
            if start < cursor:
                raise ValueError("Edits overlap or are out of order")
            cursor = start + count
            blocks.append((start, cursor, []))
        elif line.startswith("+") and blocks:
            blocks[-1][2].append(line[1:] + "\n")
        else:
            raise ValueError(f"Invalid edit: {line!r}")
    return blocks


def apply(original, patch):
    lines = original.decode("utf8").splitlines(keepends=True)
    result = []
    cursor = 0
    for start, stop, replacement in edits(patch):
        if stop > len(lines):
            raise ValueError("Edit exceeds input length")
        result.extend(lines[cursor:start])
        result.extend(replacement)
        cursor = stop
    result.extend(lines[cursor:])
    return "".join(result).encode("utf8")


def build(game, source, output):
    game, source, output = (p.resolve() for p in (game, source, output))
    if output.exists() or any(output.is_relative_to(p) for p in (game, source, ROOT)):
        raise ValueError("Use a new output directory outside the inputs and repository")
    manifest = json.loads(MANIFEST.read_text("utf8"))
    checked(game / "project.binary", manifest["project"])
    for name in ("override.cfg", "mods/k9", "tests", ".git"):
        if (game / name).exists():
            raise ValueError("Game must be a clean copy: " + name)
    scripts = {}
    for name, hashes in manifest["scripts"].items():
        if (game / name).exists():
            raise ValueError("Game contains an unpacked script: " + name)
        checked(game / (name + "c"), hashes["compiled"])
        checked(game / (name + ".remap"), hashes["remap"])
        original = checked(source / name, hashes["source"])
        patch = (PATCHES / (name + ".k9patch")).read_text("utf8")
        scripts[name] = apply(original, patch)
        if digest(scripts[name]) != hashes["patched"]:
            raise ValueError("Unverified patch output: " + name)
    shutil.copytree(game, output)
    for name, data in scripts.items():
        (output / name).write_bytes(data)
        (output / (name + ".remap")).rename(output / (name + ".remap.k9off"))
    for folder in ("mods/k9", "tests"):
        for path in (ROOT / folder).rglob("*"):
            if path.is_file() and path.suffix in {".gd", ".csv", ".png"}:
                dest = output / path.relative_to(ROOT)
                dest.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(path, dest)
    shutil.copyfile(ROOT / "override.cfg", output / "override.cfg")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    for arg in ("game", "source", "output"):
        cli.add_argument(arg, type=Path)
    build(**vars(cli.parse_args()))
