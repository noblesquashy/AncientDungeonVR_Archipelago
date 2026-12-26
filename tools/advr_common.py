"""Paths and names shared by the tools in this folder. Not run on its own.

The game folder defaults to this PC's install; set ADVR_GAME_DIR to use another one.
"""
import os
from pathlib import Path

GAME = Path(os.environ.get("ADVR_GAME_DIR", r"E:\SteamLibrary\steamapps\common\Ancient Dungeon VR"))
GAMEDATA = GAME / "Ancient_Dungeon_Data" / "StreamingAssets" / "gamedata"
MELON_LOG = GAME / "MelonLoader" / "Latest.log"

# The plugin's folder: offline AP inbox, checks and state, plus scout logs.
AP_DIR = GAME / "UserData" / "ADVRArchipelago"
SCOUT_DIR = AP_DIR / "scout"

# The game's own data folder: saves (Slot_*), Player.log.
SAVES = Path.home() / "AppData" / "LocalLow" / "Erthu" / "Ancient_Dungeon"

REPO = Path(__file__).resolve().parent.parent

# Floor and connector unlock items by DUNGEON_FLOOR name. Must match Floors.cs in plugin/APClient
# (FloorInfo.UnlockItem). The start floor, the Overgrown Gatehouse, has none.
FLOOR_UNLOCKS = {
    "ENTANGLED_THICKET": "Entangled Thicket Connector",
    "MAGGOT_CAVES": "Maggot Caves Connector",
    "SUNKEN_COURTYARD": "Sunken Courtyard Floor",
    "INFESTED_DUNGEON": "Infested Dungeon Floor",
    "NOXIOUS_SEWERS": "Noxious Sewers Floor",
    "FORGOTTEN_LIBRARY": "Forgotten Library Floor",
    "SCORCHED_ARCHIVES": "Scorched Archives Connector",
    "WHISPERING_ROOMS": "Whispering Rooms Floor",
    "GLOAMING_MINES": "Gloaming Mines Floor",
    "LUMINOUS_DEPTHS": "Luminous Depths Floor",
    "THE_CRADLE": "The Cradle Floor",
}

# One-shot items (APData.cs). Relics are "Relic: <relic_id>", id = folder name in gamedata/items.
ONE_SHOTS = ["Coins x10", "Key", "Heal"]
RELIC_PREFIX = "Relic: "


def game_running() -> bool:
    import subprocess
    out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq Ancient_Dungeon.exe"], capture_output=True, text=True).stdout
    return "Ancient_Dungeon.exe" in out
