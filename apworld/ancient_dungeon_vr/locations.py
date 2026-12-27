from __future__ import annotations

from typing import TYPE_CHECKING

from BaseClasses import Location, LocationProgressType

from .game_data import LOCATIONS
from .items import GAME, INSIGHT_ITEMS, AncientDungeonVRItem
from .regions import THE_CRADLE

if TYPE_CHECKING:
    from .world import AncientDungeonVRWorld

LOCATION_NAME_TO_ID: dict[str, int] = {e["name"]: e["id"] for e in LOCATIONS}
LOCATION_DATA: dict[str, dict] = {e["name"]: e for e in LOCATIONS}

# The insight board's chains: how many purchases deep each upgrade is (Hidden Passages 1, its children 2 ...).
# Checks within EARLY_BOARD_DEPTH purchases can hold anything (user, 2026-12-26); deeper ones hold filler.
_BOARD = {e["key"]: e for e in LOCATIONS if e["category"] == "insight_upgrade"}


def _depth(key: str) -> int:
    after = _BOARD[key].get("after")
    return 1 if not after else _depth(after) + 1


BOARD_DEPTH: dict[str, int] = {e["name"]: _depth(k) for k, e in _BOARD.items()}
EARLY_BOARD_DEPTH = 2
EARLY_BOARD: list[str] = [n for n, d in BOARD_DEPTH.items() if d <= EARLY_BOARD_DEPTH]
# The plugin refuses a deeper purchase that would leave less insight than the unbought early ones cost, so no
# buying order can leave an early check unaffordable: together they need this much insight.
EARLY_BOARD_INSIGHT = sum(_BOARD[LOCATION_DATA[n]["key"]]["price"] for n in EARLY_BOARD)

GOAL_LOCATION = "Defeat The Beast"
VICTORY = "Victory"

_GROUP_NAMES = {
    "floor": "Floors", "boss": "Bosses", "relic": "Relics", "quest": "Quests", "bestiary": "Bestiary",
    "poi": "Points of Interest", "talk": "NPC Talks", "crystal": "Augment Crystals",
    "weapon_part": "Weapon Parts", "augment_slot": "Augment Slots", "augment": "Augments",
    "insight_upgrade": "Insight Board",
}
LOCATION_NAME_GROUPS: dict[str, set[str]] = {}
for _e in LOCATIONS:
    LOCATION_NAME_GROUPS.setdefault(_GROUP_NAMES[_e["category"]], set()).add(_e["name"])
    if _e["category"] == "quest":
        LOCATION_NAME_GROUPS.setdefault(f"{_e['tier'].capitalize()} Quests", set()).add(_e["name"])
    LOCATION_NAME_GROUPS.setdefault(_e["region"], set()).add(_e["name"])


class AncientDungeonVRLocation(Location):
    game = GAME


def is_enabled(world: AncientDungeonVRWorld, data: dict) -> bool:
    if data["category"] == "quest":
        return bool(world.options.easy_quests if data["tier"] == "easy" else world.options.difficult_quests)
    return True


def create_all_locations(world: AncientDungeonVRWorld) -> None:
    for data in LOCATIONS:
        if not is_enabled(world, data):
            continue
        region = world.get_region(data["region"])
        location = AncientDungeonVRLocation(world.player, data["name"], data["id"], region)
        # Luck-based checks hold only filler unless the player opts in. Checks whose trigger isn't known yet
        # (a wrong guess must not block a seed), relic grinds and the filler-only ones (their reason is in the
        # table: golden food, a Difficult quest first, Tome/Flail augment slots) never hold anything important.
        luck_only = data.get("rare") and not world.options.rare_check_progression
        if data.get("uncertain") or data.get("grind") or data.get("filler_only") or luck_only:
            location.progress_type = LocationProgressType.EXCLUDED
        if data["category"] == "insight_upgrade" and data["name"] not in EARLY_BOARD:
            # Deeper on the board: insight is spent in whatever order the player likes and only comes from items,
            # so these hold filler only, and never insight itself (that could run out on the board).
            location.progress_type = LocationProgressType.EXCLUDED
            location.item_rule = lambda item, p=world.player: not (item.player == p and item.name in INSIGHT_ITEMS)
        region.locations.append(location)

    # The goal: The Beast dies. An event, not a check (the client reports it with a goal StatusUpdate).
    world.get_region(THE_CRADLE).add_event(
        GOAL_LOCATION, VICTORY, location_type=AncientDungeonVRLocation, item_type=AncientDungeonVRItem,
    )
