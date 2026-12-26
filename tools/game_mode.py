"""Switch Ancient Dungeon VR between vanilla play and Archipelago (modded) play.

    py tools/game_mode.py status
    py tools/game_mode.py vanilla   # MelonLoader off: the game runs untouched
    py tools/game_mode.py ap        # MelonLoader on: the AP plugin loads

MelonLoader only starts because the game loads winhttp.dll from its folder. Renaming it to
winhttp.dll.off means the game never loads MelonLoader or any plugin; nothing is deleted.
The game must be closed when switching.
"""
import sys
from pathlib import Path

from advr_common import GAME, game_running

LOADER_ON, LOADER_OFF = GAME / "winhttp.dll", GAME / "winhttp.dll.off"


def status() -> None:
    loader = "ON" if LOADER_ON.exists() else ("OFF" if LOADER_OFF.exists() else "not installed")
    print(f"MelonLoader: {loader}")
    print(f"=> mode: {'AP' if LOADER_ON.exists() else 'VANILLA'}")


def rename(src: Path, dst: Path) -> None:
    if src.exists():
        dst.unlink(missing_ok=True)
        src.rename(dst)
        print(f"renamed {src.name} -> {dst.name}")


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
        rename(LOADER_ON, LOADER_OFF)
    else:
        rename(LOADER_OFF, LOADER_ON)
    status()


if __name__ == "__main__":
    main()
