"""Regenerate a single mod edit from a locally modified development script."""
import argparse
import difflib
import json
from pathlib import Path

from build_dev import MANIFEST, PATCHES, apply, checked, digest


def generate(source, result):
    a, b = (data.decode("utf8").splitlines(keepends=True) for data in (source, result))
    if b and not b[-1].endswith("\n"):
        raise ValueError("Use UTF-8 with a final LF")
    parts = []
    for tag, i, j, k, end in difflib.SequenceMatcher(None, a, b, autojunk=False).get_opcodes():
        if tag != "equal":
            parts.append(f"@@ {i} {j - i}\n")
            parts.extend("+" + line for line in b[k:end])
    return "".join(parts)


def refresh(source, output, name):
    manifest = json.loads(MANIFEST.read_text("utf8"))
    hashes = manifest["scripts"][name]
    original = checked(source / name, hashes["source"])
    edited = (output / name).read_bytes().replace(b"\r\n", b"\n")
    if edited == original:
        raise ValueError("No mod changes detected")
    patch = generate(original, edited)
    if apply(original, patch) != edited:
        raise ValueError("Patch round trip failed")
    path = PATCHES / (name + ".k9patch")
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(patch, encoding="utf8", newline="\n")
    hashes["patched"] = digest(edited)
    MANIFEST.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf8", newline="\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("name", choices=json.loads(MANIFEST.read_text("utf8"))["scripts"])
    refresh(**vars(parser.parse_args()))
