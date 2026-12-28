"""Paths and names shared by the tools in this folder. Not run on its own.

The game folder defaults to this PC's install; set ADVR_GAME_DIR to use another one.
"""
import os
from pathlib import Path

GAME = Path(os.environ.get("ADVR_GAME_DIR", r"E:\SteamLibrary\steamapps\common\Ancient Dungeon VR"))
GAMEDATA = GAME / "Ancient_Dungeon_Data" / "StreamingAssets" / "gamedata"
MELON_LOG = GAME / "MelonLoader" / "Latest.log"

# The plugin's folder: per-seed state (seeds\), save backups, scout logs, settings live in
# UserData\MelonPreferences.cfg. Offline test mode (server "offline" in the game's Archipelago menu) uses seeds\offline\.
AP_DIR = GAME / "UserData" / "ADVRArchipelago"
SCOUT_DIR = AP_DIR / "scout"
OFFLINE_DIR = AP_DIR / "seeds" / "offline"
BACKUP_DIR = AP_DIR / "save_backups"

# The game's own data folder: saves (Slot_*), Player.log.
SAVES = Path.home() / "AppData" / "LocalLow" / "Erthu" / "Ancient_Dungeon"

REPO = Path(__file__).resolve().parent.parent
APWORLD_DATA = REPO / "apworld" / "ancient_dungeon_vr" / "data"


def load_items() -> list[dict]:
    """The apworld's item table (tools/build_ap_tables.py), the same file the plugin embeds."""
    import json
    return json.loads((APWORLD_DATA / "items.json").read_text(encoding="utf-8"))


# Floor and connector unlock items by DUNGEON_FLOOR name. The start floor, the Overgrown Gatehouse, has none.
FLOOR_UNLOCKS = {e["key"]: e["name"] for e in load_items() if e["category"] == "floor"}


def game_running() -> bool:
    import subprocess
    out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq Ancient_Dungeon.exe"], capture_output=True, text=True).stdout
    return "Ancient_Dungeon.exe" in out
