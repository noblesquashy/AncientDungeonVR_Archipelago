"""Copy a mod from this repo into Ancient Dungeon VR's mods folders.

Usage (from the repo root):
    py tools/deploy_mod.py mods/ap_hello dev        # unzipped dev folder (does NOT load as of ea0.1.11.2)
    py tools/deploy_mod.py mods/ap_hello zip        # zipped, into ADVR_Mods (the one that works)
    py tools/deploy_mod.py mods/ap_hello loadtest   # step 2 test: one copy per candidate folder
    py tools/deploy_mod.py mods/ap_hello clean      # remove every copy this script made

"loadtest" deploys one renamed copy per candidate folder (relic ids ap_hello_zip, ap_hello_dev,
ap_hello_dev2 ...) so Player.log shows which mods folder the game actually reads.
"""

import os
import shutil
import sys
import tempfile
import zipfile
from pathlib import Path

GAME_DATA = Path(os.environ["USERPROFILE"]) / "AppData" / "LocalLow" / "Erthu" / "Ancient_Dungeon"
MODS = GAME_DATA / "ADVR_Mods"
GAME_INSTALL = Path(r"E:\SteamLibrary\steamapps\common\Ancient Dungeon VR")  # this PC's install

# Candidate folders. The game's code holds the strings "ADVR_Mods" and "mods/mods_in_development";
# which base folder the second is relative to is what loadtest finds out.
TARGETS = {
    "zip": ("zip", MODS),
    "dev": ("folder", MODS / "mods_in_development"),
    "dev2": ("folder", GAME_DATA / "mods" / "mods_in_development"),
    "dev3": ("folder", GAME_INSTALL / "mods" / "mods_in_development"),
    "dev4": ("folder", GAME_INSTALL / "ADVR_Mods" / "mods_in_development"),
}

TEXT_SUFFIXES = {".lua", ".csv", ".modinfo", ".json"}


def build_copy(src: Path, dest: Path, suffix: str) -> None:
    """Copy src to dest. With a suffix, rename the mod and its ids so copies don't clash."""
    base_id = src.name  # e.g. "ap_hello"
    new_id = f"{base_id}_{suffix}" if suffix else base_id
    for path in src.rglob("*"):
        rel = Path(*[part.replace(base_id, new_id) for part in path.relative_to(src).parts])
        out = dest / rel
        if path.is_dir():
            out.mkdir(parents=True, exist_ok=True)
            continue
        out.parent.mkdir(parents=True, exist_ok=True)
        if suffix and path.suffix in TEXT_SUFFIXES:
            text = path.read_text(encoding="utf-8-sig")
            text = text.replace(base_id, new_id)
            if path.suffix == ".modinfo":
                text = text.replace('"modName": "', f'"modName": "[{suffix}] ', 1)
            bom = path.read_bytes().startswith(b"\xef\xbb\xbf")
            out.write_text(text, encoding="utf-8-sig" if bom else "utf-8")
        else:
            shutil.copy2(path, out)


def folder_name(src: Path, suffix: str) -> str:
    return f"{src.name}_{suffix}" if suffix else src.name


def deploy(src: Path, target: str, suffix: str = "") -> Path:
    kind, where = TARGETS[target]
    name = folder_name(src, suffix)
    where.mkdir(parents=True, exist_ok=True)
    if kind == "folder":
        dest = where / name
        if dest.exists():
            shutil.rmtree(dest)
        build_copy(src, dest, suffix)
        return dest
    # zip: the archive holds one root folder named after the mod, like the VS Code extension makes
    zip_path = where / f"{name}.zip"
    with tempfile.TemporaryDirectory() as tmp:
        staged = Path(tmp) / name
        build_copy(src, staged, suffix)
        with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as zf:
            for path in staged.rglob("*"):
                zf.write(path, path.relative_to(tmp).as_posix())
    return zip_path


def clean(src: Path) -> None:
    for target, (kind, where) in TARGETS.items():
        for suffix in ("", target):
            name = folder_name(src, suffix)
            path = where / (f"{name}.zip" if kind == "zip" else name)
            if path.is_dir():
                shutil.rmtree(path)
                print("removed", path)
            elif path.is_file():
                path.unlink()
                print("removed", path)


def main() -> None:
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    src = Path(sys.argv[1]).resolve()
    mode = sys.argv[2]
    if not (src / "mod.modinfo").is_file():
        sys.exit(f"{src} has no mod.modinfo")
    if mode == "clean":
        clean(src)
    elif mode == "loadtest":
        for target in TARGETS:
            print("deployed", deploy(src, target, suffix=target))
    elif mode in TARGETS:
        print("deployed", deploy(src, mode))
    else:
        sys.exit(__doc__)


if __name__ == "__main__":
    main()
