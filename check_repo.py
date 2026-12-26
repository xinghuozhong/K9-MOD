"""Offline PR checks. No game, Godot, art, or external Python packages required."""
import ast
import hashlib
import csv
import json
import re
import subprocess
from pathlib import Path

from build_dev import ROOT, MANIFEST, PATCHES, apply, edits
from refresh_patch import generate


def require(ok, message):
    if not ok:
        raise ValueError(message)


def files():
    if (ROOT / ".git").exists():
        raw = subprocess.check_output(["git", "ls-files", "-z", "--cached",
                                       "--others", "--exclude-standard"], cwd=ROOT)
        return [ROOT / n.decode("utf8") for n in raw.split(b"\0") if n]
    return [p for p in ROOT.rglob("*") if p.is_file() and "__pycache__" not in p.parts]


def check():
    # Preserve the exact GPL text shipped at the upstream 0.03-fix4 tag.
    license_hash = hashlib.sha256((ROOT / "LICENSE").read_bytes()).hexdigest()
    require(license_hash == "3972dc9744f6499f0f9b2dbf76696f2ae7ad8af9b23dde66d6af86c9dfb36986",
            "Missing or changed GPL v3 text")
    for name in ("NOTICE.md", "ASSET_RIGHTS.md", "README.md", "CONTRIBUTING.md"):
        require("GPL-3.0-only" in (ROOT / name).read_text("utf8"), name)
    manifest = json.loads(MANIFEST.read_text("utf8"))
    scripts = manifest["scripts"]
    require(len(scripts) == 18, "Expected the 18 fix4 integration points")
    names = {p.relative_to(PATCHES).as_posix() for p in PATCHES.rglob("*.k9patch")}
    require(names == {n + ".k9patch" for n in scripts}, "Patch list differs from manifest")
    for name, hashes in scripts.items():
        require(re.fullmatch(r"(factory|player|pixel_top)/[a-z_0-9]+\.gd", name), name)
        require(set(hashes) == {"compiled", "remap", "source", "patched"}, name)
        require(all(re.fullmatch("[0-9a-f]{64}", v) for v in hashes.values()), name)
        require(edits((PATCHES / (name + ".k9patch")).read_text("utf8")), name)
    a, b = b"a\nb\nc\nd\n", "前\nb\nc\n后\n".encode()
    require(apply(a, generate(a, b)) == b, "Edit round trip failed")
    for bad in ("@@ 6 0\n+x\n", "@@ 1 2\n@@ 2 1\n", "bad\n"):
        try:
            apply(a, bad)
        except ValueError:
            continue
        raise ValueError("Malformed patch accepted")

    art = ROOT / "mods/k9/art/slots.csv"
    rows = list(csv.reader(art.read_text("utf-8-sig").splitlines()))[1:]
    require(len(rows) == len({r[0] for r in rows}) == 148, "Check slots.csv")
    html = (ROOT / "tools/K9-Preview.html").read_text("utf8")
    embedded, _ = json.JSONDecoder().raw_decode(html.split("const rows=", 1)[1])
    require(rows == embedded, "Preview and slots.csv disagree")
    allowed = {".py", ".cs", ".cfg", ".csv", ".k9patch", ".gd", ".md", ".html", ".txt", ".yml"}
    for path in files():
        rel = path.relative_to(ROOT).as_posix()
        require(not path.is_symlink(), rel)
        require(path.suffix in allowed or rel in {".gitignore", ".gitattributes", "fix4-base.json", "LICENSE"}, rel)
        if path.suffix == ".gd":
            require(rel.startswith(("mods/k9/", "tests/k9_")), rel)
        text = path.read_text("utf-8-sig")
        require(not re.search(r"(?i)[a-z]:[\\/]users[\\/]|/(?:home|Users)/[\w.-]+/", text), rel)
        require("\0" not in text, rel)
        if path.suffix == ".py":
            ast.parse(text, filename=rel)
    print("PASS: GPL-3.0-only, repository files, Python syntax, 18 patches, 148 art slots and preview")


if __name__ == "__main__":
    check()
