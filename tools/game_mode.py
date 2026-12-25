"""Switch Ancient Dungeon VR between vanilla play and Archipelago (modded) play.

    py tools/game_mode.py status
    py tools/game_mode.py vanilla   # MelonLoader off + AP Lua mod moved out: the game runs untouched
    py tools/game_mode.py ap        # MelonLoader on + AP Lua mod back

How it works (fully reversible, nothing is deleted):
- MelonLoader only starts because the game loads winhttp.dll from its folder. Renaming it to
  winhttp.dll.off means the game never loads MelonLoader or any plugin; the MelonLoader\\ folder
  just sits there unused.
- Lua mods load from ADVR_Mods; the AP ones are moved to ADVR_Mods_disabled (next to it).
The game must be closed when switching.
"""

import shutil
import subprocess
import sys
from pathlib import Path
import os

GAME = Path(r"E:\SteamLibrary\steamapps\common\Ancient Dungeon VR")
LOADER_ON, LOADER_OFF = GAME / "winhttp.dll", GAME / "winhttp.dll.off"
DATA = Path(os.environ["USERPROFILE"]) / "AppData" / "LocalLow" / "Erthu" / "Ancient_Dungeon"
MODS, MODS_OFF = DATA / "ADVR_Mods", DATA / "ADVR_Mods_disabled"
AP_LUA_MODS = ["ap_hello.zip"]


def game_running() -> bool:
    out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq Ancient_Dungeon.exe"], capture_output=True, text=True).stdout
    return "Ancient_Dungeon.exe" in out


def status() -> None:
    loader = "ON" if LOADER_ON.exists() else ("OFF" if LOADER_OFF.exists() else "not installed")
    print(f"MelonLoader: {loader}")
    for name in AP_LUA_MODS:
        where = "enabled (ADVR_Mods)" if (MODS / name).exists() else ("disabled" if (MODS_OFF / name).exists() else "absent")
        print(f"Lua mod {name}: {where}")
    mode = "AP" if LOADER_ON.exists() else "VANILLA"
    print(f"=> mode: {mode}")


def move(src: Path, dst: Path) -> None:
    if src.exists():
        dst.parent.mkdir(parents=True, exist_ok=True)
        if dst.exists():
            dst.unlink()
        shutil.move(str(src), str(dst))
        print(f"moved {src.name} -> {dst.parent.name}\\")


def main() -> None:
    if len(sys.argv) != 2 or sys.argv[1] not in ("status", "vanilla", "ap"):
        sys.exit(__doc__)
    mode = sys.argv[1]
    if mode == "status":
        status()
        return
    if game_running():
        sys.exit("Close Ancient Dungeon VR first.")
    if mode == "vanilla":
        move(LOADER_ON, LOADER_OFF)
        for name in AP_LUA_MODS:
            move(MODS / name, MODS_OFF / name)
    else:
        move(LOADER_OFF, LOADER_ON)
        for name in AP_LUA_MODS:
            move(MODS_OFF / name, MODS / name)
    status()


if __name__ == "__main__":
    main()
