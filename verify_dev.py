"""Run the K9 Godot test suite in a fresh, isolated Windows profile."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

CASES = [
    ("terms", "terms", ["TERMS PASS 72", "MENU PASS"]),
    ("distribution", "distribution", ["OPENING PASS 72", "POOL PASS 512",
                                        "CUSTODY PASS", "IRON PASS", "PREVIEW PASS 3"]),
    ("actions", "actions", ["FIT PASS", "MODE ZERO PASS", "PACE PASS 16 x 3",
                            "ESCAPE PASS 8", "INSPECTOR PASS", "POSTURE PASS"]),
    ("hooks", "hooks", ["PLUS WEAR PASS", "HOOK HIT armbinder", "HOOK HIT thigh_root",
                        "LOW HOOK PASS"]),
    ("hooks_reload", "hooks", ["PLUS RELOAD PASS"]),
    ("route", "route", ["INSPECTION PASS", "APPROACH PASS 12", "ESCORT PASS 5"]),
    ("encounters", "encounters", ["ARM PASS", "MIRACLE PASS", "TURRET PASS", "DRONE PASS",
                                  "GATE PASS", "FINALE PASS", "GROUP BOX PASS",
                                  "GROUP IRON PASS", "TEAM EDGE PASS", "TEAM CENTER PASS",
                                  "VANILLA GATE PASS"]),
    ("ending", "ending", ["END MATRIX PASS 96", "END PATROL PASS",
                          "END CONTINUE PASS", "END SAVE PASS"]),
    ("ending_reload", "ending", ["END RELOAD PASS", "END TITLE PASS"]),
    ("ending_pending", "ending", ["END PENDING PASS"]),
    ("fix4", "fix4", ["STORAGE PASS", "CLEAR MARK PASS", "DEPLOY PASS"]),
    ("fix4_reload", "fix4", ["DEPLOY RELOAD PASS"]),
    ("play", "play", ["PLAY PASS 3"]),
    ("play_reload", "play", ["PLAY RELOAD PASS"]),
    ("save", "save", ["GEAR PASS", "DISK PASS"]),
    ("reload", "save", ["GEAR PASS", "RELOAD PASS"]),
    ("interface", "interface", ["TITLE PASS 5", "POSTURE INPUT PASS", "MODAL INPUT PASS"]),
    ("portrait", "portrait", ["PACKAGED ART PASS 16", "PORTRAIT UI PASS 5", "PORTRAIT LIST PASS 148"]),
    ("traversal", "traversal", ["ESCAPE ROUTE PASS"]),
]


def verify(engine, output):
    if os.name != "nt":
        raise RuntimeError("This runner isolates Windows APPDATA only.")
    engine, output = engine.resolve(strict=True), output.resolve(strict=True)
    if (output / "override.cfg").read_bytes() != Path(__file__).with_name("override.cfg").read_bytes():
        raise ValueError("Expected the K9 development project override.")
    profile = Path(tempfile.mkdtemp(prefix="test-k9-gear-")).resolve()
    env = dict(os.environ, APPDATA=str(profile), LOCALAPPDATA=str(profile), K9_TEST_SAVE="isolated")
    print("Logs and temporary saves:", profile, flush=True)
    for name, script, checks in CASES:
        args = [str(engine), "--headless", "--verbose", "--path", str(output), "--script",
                f"res://tests/k9_{script}_test.gd", "--quit-after", "360"]
        limits = {"play": "24000", "interface": "4000", "portrait": "1500", "traversal": "80000"}
        if script in limits:
            args[-1] = limits[script]
            args.extend(["--fixed-fps", "60"])
        if script in ("save", "hooks", "ending", "fix4", "play"):
            args.extend(["--", "--" + name])
        log = profile / (name + ".log")
        with log.open("wb") as stream:
            result = subprocess.run(args, env=env, stdout=stream, stderr=subprocess.STDOUT, timeout={"traversal": 480, "play": 240}.get(script, 120))
        report = log.read_text(encoding="utf-8", errors="replace")
        print(name, *[line for line in report.splitlines() if line.startswith("K9 ") or "ERROR" in line or "WARNING" in line], sep="\n", flush=True)
        missing = [check for check in [*checks, "CLEANUP PASS"] if "K9 " + check not in report.splitlines()]
        if result.returncode or missing or "ERROR" in report or "WARNING" in report:
            raise RuntimeError(f"{name} failed, exit={result.returncode}, missing={missing}, see {log}")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("engine", type=Path)
    cli.add_argument("output", type=Path)
    verify(**vars(cli.parse_args()))
