"""Stand-in for the Archipelago server during offline tests of plugin/APClient.

    py tools/ap_send.py "Infested Dungeon Floor"     # send an item (appends to the inbox)
    py tools/ap_send.py "Relic: gold_chime" "Coins x10"
    py tools/ap_send.py --list                       # every valid item name
    py tools/ap_send.py --status                     # items sent + checks the game reported
    py tools/ap_send.py --reset                      # wipe inbox, checks and plugin state

Item names: one unlock per floor/connector (see --list), Coins x10, Key, Heal,
Relic: <relic_id>  (relic ids = folder names in gamedata/items).
"""

import json
import sys
from pathlib import Path

GAME = Path(r"E:\SteamLibrary\steamapps\common\Ancient Dungeon VR")
DIR = GAME / "UserData" / "ADVRArchipelago"
INBOX, CHECKS, STATE = DIR / "inbox.jsonl", DIR / "checks.jsonl", DIR / "state.json"

# Must match Floors.UnlockItem in plugin/APClient/Floors.cs. The start floor (Overgrown Gatehouse) has none.
UNLOCKS = [
    "Entangled Thicket Connector", "Maggot Caves Connector", "Sunken Courtyard Floor",
    "Infested Dungeon Floor", "Noxious Sewers Floor", "Forgotten Library Floor",
    "Scorched Archives Connector", "Whispering Rooms Floor", "Gloaming Mines Floor",
    "Luminous Depths Floor", "The Cradle Floor",
]
OTHER = ["Coins x10", "Key", "Heal", "Relic: <relic_id>"]


def lines(path: Path) -> list[dict]:
    if not path.exists():
        return []
    return [json.loads(l) for l in path.read_text(encoding="utf-8").splitlines() if l.strip()]


def status() -> None:
    items = lines(INBOX)
    print(f"items sent ({len(items)}):")
    for i, it in enumerate(items, 1):
        print(f"  {i:3}. {it['name']}")
    checks = lines(CHECKS)
    print(f"checks reported by the game ({len(checks)}):")
    for c in checks:
        print(f"  {c['time']}  {c['id']}  {c['name']}")
    if STATE.exists():
        s = json.loads(STATE.read_text(encoding="utf-8"))
        print(f"relic counts per floor: {s.get('RelicCounts')}, one-shots applied: {s.get('OneShotApplied')}, goal: {s.get('GoalDone')}")


def main() -> None:
    args = sys.argv[1:]
    if not args:
        sys.exit(__doc__)
    DIR.mkdir(parents=True, exist_ok=True)
    if args == ["--list"]:
        print("\n".join(UNLOCKS + OTHER))
    elif args == ["--status"]:
        status()
    elif args == ["--reset"]:
        for p in (INBOX, CHECKS, STATE):
            p.unlink(missing_ok=True)
        INBOX.write_text("", encoding="utf-8")
        print("reset: inbox, checks and state cleared (restart the game so the plugin reloads)")
    else:
        with INBOX.open("a", encoding="utf-8") as f:
            for name in args:
                if name not in UNLOCKS and name not in OTHER[:3] and not name.startswith("Relic: "):
                    print(f"warning: '{name}' is not a known item (see --list); sending anyway")
                f.write(json.dumps({"name": name}) + "\n")
                print("sent:", name)


if __name__ == "__main__":
    main()
