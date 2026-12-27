"""Builds the release files of the apworld with Archipelago's own code.

    py tools/build_apworld.py --ap <Archipelago source folder> [--python <its Python>]

1. Links apworld/ancient_dungeon_vr into <ap>/worlds (a junction, made once; nothing is copied).
2. Runs the apworld's tests.
3. Writes the YAML template and presets into yaml/ (Options.generate_yaml_templates).
4. Packages dist/ancient_dungeon_vr.apworld (Launcher "Build APWorlds").

The source folder needs Archipelago's requirements installed (a venv). --python defaults to
<ap>/../venv312/Scripts/python.exe, then to the Python running this script. Rerun after changing
the options or tools/build_ap_tables.py.
"""
import argparse
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
WORLD = REPO / "apworld" / "ancient_dungeon_vr"
GAME = "Ancient Dungeon VR"


def run(python: Path, ap: Path, *args: str) -> None:
    env = {**__import__("os").environ, "SKIP_REQUIREMENTS_UPDATE": "1"}
    print(">", *args, flush=True)
    subprocess.run([str(python), *args], cwd=ap, env=env, check=True)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--ap", type=Path, required=True)
    parser.add_argument("--python", type=Path)
    parser.add_argument("--skip-tests", action="store_true")
    args = parser.parse_args()
    ap = args.ap.resolve()
    python = args.python or next((p for p in [ap.parent / "venv312" / "Scripts" / "python.exe"] if p.exists()),
                                 Path(sys.executable))

    link = ap / "worlds" / "ancient_dungeon_vr"
    if not link.exists():
        subprocess.run(["cmd", "/c", "mklink", "/J", str(link), str(WORLD)], check=True)
    elif link.resolve() != WORLD.resolve():
        sys.exit(f"{link} exists and is not a link to {WORLD}: move it aside first")

    if not args.skip_tests:
        run(python, ap, "-m", "pytest", "worlds/ancient_dungeon_vr", "-q", "-p", "no:cacheprovider")

    out = REPO / "yaml"
    with tempfile.TemporaryDirectory() as tmp:
        code = ("import sys, Options; from worlds.AutoWorld import AutoWorldRegister; "
                "Options.generate_yaml_templates(sys.argv[1])")
        run(python, ap, "-c", code, tmp)
        made = [*Path(tmp).glob(f"{GAME}.yaml"), *Path(tmp).glob(f"Presets/{GAME} - *.yaml")]
        if not made:
            sys.exit("no template was written")
        for f in made:
            dest = out / f.relative_to(tmp)
            dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(f, dest)
            print("wrote", dest.relative_to(REPO))

    run(python, ap, "Launcher.py", "Build APWorlds", "--", GAME)
    built = ap / "build" / "apworlds" / "ancient_dungeon_vr.apworld"
    (REPO / "dist").mkdir(exist_ok=True)
    shutil.copyfile(built, REPO / "dist" / built.name)
    print("wrote", (REPO / "dist" / built.name).relative_to(REPO))


if __name__ == "__main__":
    main()
