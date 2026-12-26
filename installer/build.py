"""Compile the Windows drag-and-drop installer using a local development build."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
ENGINE = "Godot_v4.7.2-stable_win64.exe"
ENGINE_HASH = "AB1824F85BFD8E0E4128182C000C4003A3E042245B2967848D089B2A04B22424"
BASE_LIST_HASH = "9228c8e139a6ac8e4c523413e40b0defc552c3a60fc178d1d819b113768aa40d"


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest().upper()


def build(base, game, runtime, out):
    base, game, runtime, out = (p.resolve() for p in (base, game, runtime, out))
    if out.exists() or any(out.is_relative_to(p) for p in (base, game, runtime, ROOT)):
        raise ValueError("Use a new folder outside the repository and inputs")
    if sha(runtime / ENGINE) != ENGINE_HASH:
        raise ValueError("Expected the official Godot 4.7.2 Windows x64 binary")
    paths = sorted(p.relative_to(base).as_posix() for p in base.rglob("*") if p.is_file())
    inventory = "\r\n".join(n + "|" + sha(base / n) for n in paths).encode("utf8")
    if hashlib.sha256(inventory).hexdigest() != BASE_LIST_HASH:
        raise ValueError("The input must be a clean fix4 export with all 4464 files")
    manifest = json.loads((ROOT / "fix4-base.json").read_text("utf8"))
    payload = ["override.cfg", *manifest["scripts"]]
    for name, hashes in manifest["scripts"].items():
        if sha(game / name) != hashes["patched"].upper():
            raise ValueError("Unexpected patched script: " + name)
    mod = ROOT / "mods/k9"
    for p in sorted(mod.rglob("*")):
        if not p.is_file() or p.suffix not in {".gd", ".png"}:
            continue
        name = p.relative_to(ROOT).as_posix()
        if not re.fullmatch(r"mods/k9/(?:[a-z0-9_]+\.gd|art/[a-z0-9_]+\.png)", name):
            raise ValueError("Unexpected resource name: " + name)
        payload.append(name)
    for name in payload:
        if name not in manifest["scripts"] and sha(ROOT / name) != sha(game / name):
            raise ValueError("Rebuild the development copy: " + name)

    dist = out / "K9-RC1"
    dist.mkdir(parents=True)
    for name in ("LICENSE", "NOTICE.md", "ASSET_RIGHTS.md"):
        shutil.copyfile(ROOT / name, dist / name)
    for name in (ENGINE, "Godot-LICENSE.txt"):
        shutil.copyfile(runtime / name, dist / name)
    for name in ("安装与卸载.txt", "游玩说明.txt"):
        text = (HERE / name).read_text("utf8")
        if name == "游玩说明.txt" and not any(n.endswith(".png") for n in payload):
            text = "本地无图构建，使用原版立绘。下文立绘说明仅适用于带图版。\n\n" + text
        (dist / name).write_text(text, encoding="utf-8-sig")
    (out / "files").write_bytes(inventory)
    (out / "payload").write_text("\n".join(n + "|" + sha(game / n) for n in payload), encoding="utf8")
    (out / "engine").write_text(ENGINE_HASH, encoding="ascii")
    csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    args = [str(csc), "/nologo", "/codepage:65001", "/optimize+",
            "/r:System.Windows.Forms.dll", "/r:System.Drawing.dll"]
    resources = [f"/resource:{n},{n}" for n in ("files", "engine", "payload")]
    resources.extend(f"/resource:{game / n},k9.{n}" for n in payload)
    subprocess.run(args + resources + ["/target:winexe", "/out:K9-RC1/K9-Setup.exe",
                                      str(HERE / "Installer.cs")], cwd=out, check=True)
    subprocess.run(args + ["/r:K9-RC1/K9-Setup.exe", "/out:K9-RC1/QA.exe",
                           str(HERE / "QA.cs")], cwd=out, check=True)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    for arg in ("base", "game", "runtime", "out"):
        cli.add_argument(arg, type=Path)
    build(**vars(cli.parse_args()))
