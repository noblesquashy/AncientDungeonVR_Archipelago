from __future__ import annotations

from typing import TYPE_CHECKING

from BaseClasses import Item, ItemClassification

from .game_data import ITEMS

if TYPE_CHECKING:
    from .world import AncientDungeonVRWorld

GAME = "Ancient Dungeon VR"

ITEM_NAME_TO_ID: dict[str, int] = {e["name"]: e["id"] for e in ITEMS}
ITEM_DATA: dict[str, dict] = {e["name"]: e for e in ITEMS}

HEART_CONTAINER = "Heart Container"
AUGMENT_CRYSTAL = "Augment Crystal"
SCRIBES_MONOCLE = "Scribe's Monocle"

# Random filler. "25 Insight" is only used to fit enough insight in a small pool (create_all_items).
FILLER_ITEMS = [e["name"] for e in ITEMS if e["category"] == "filler" and e["name"] != "25 Insight"]
INSIGHT_10, INSIGHT_25 = "10 Insight", "25 Insight"
TRAP_ITEMS = [e["name"] for e in ITEMS if e["category"] == "trap"]
FOOD_ITEMS = [e["name"] for e in ITEMS if e["category"] == "food"]

# Weapon combo id -> its part item and how many parts build it (the game's own counts).
WEAPON_PARTS: dict[str, tuple[str, int]] = {
    e["key"]: (e["name"], e["count"]) for e in ITEMS if e["category"] == "weapon_part"
}

# Insight upgrade id -> item name ("Insight Upgrade: Hidden Passages").
UPGRADE_ITEMS: dict[str, str] = {e["key"]: e["name"] for e in ITEMS if e["category"] == "insight_upgrade"}

# Insight only comes from items (user, 2026-12-26): bestiary and POI entries pay the game's own amount,
# "10/25 Insight" their number. Bestiary amounts are null until read in game: counted as 1 here (the least
# any entry gives), so the pool never has less insight than the board costs.
INSIGHT_ITEMS: dict[str, int] = {
    e["name"]: (e["insight"] if e.get("insight") is not None else 1)
    for e in ITEMS if "insight" in e
}
# The insight board costs this much; the pool carries at least this much more on top (outside the board).
INSIGHT_MARGIN = 1.15
# Logic counts insight under this name (world.collect): only the insight items made progression count.
INSIGHT_COUNT = "_insight"

ITEM_NAME_GROUPS: dict[str, set[str]] = {
    "Floors": {e["name"] for e in ITEMS if e["category"] == "floor" and e["name"].endswith("Floor")},
    "Connectors": {e["name"] for e in ITEMS if e["category"] == "floor" and e["name"].endswith("Connector")},
    "Relics": {e["name"] for e in ITEMS if e["category"] == "relic"},
    "Important Relics": {e["name"] for e in ITEMS if e["category"] == "relic" and e["classification"] == "useful"},
    "Food": set(FOOD_ITEMS),
    "Weapon Parts": {name for name, _ in WEAPON_PARTS.values()},
    "Insight Upgrades": set(UPGRADE_ITEMS.values()),
    "Bestiary Entries": {e["name"] for e in ITEMS if e["category"] == "bestiary_entry"},
    "POI Entries": {e["name"] for e in ITEMS if e["category"] == "poi_entry"},
    "Insight": set(INSIGHT_ITEMS),
    "Filler": set(FILLER_ITEMS),
    "Traps": set(TRAP_ITEMS),
}

_CLASSIFICATION = {
    "progression": ItemClassification.progression,
    "useful": ItemClassification.useful,
    "filler": ItemClassification.filler,
    "trap": ItemClassification.trap,
}


class AncientDungeonVRItem(Item):
    game = GAME


def classification_for(world: AncientDungeonVRWorld, name: str) -> ItemClassification:
    data = ITEM_DATA[name]
    cls = _CLASSIFICATION[data["classification"]]
    if name == AUGMENT_CRYSTAL:
        # A currency with many copies: needed in logic, but not worth progression balancing.
        return ItemClassification.progression_skip_balancing
    if name == HEART_CONTAINER and world.options.heart_containers == 0:
        return ItemClassification.useful
    if name in world.get_logic_items():
        return ItemClassification.progression  # quests with these options need it (rules.logic_items)
    return cls


def create_item(world: AncientDungeonVRWorld, name: str) -> AncientDungeonVRItem:
    return AncientDungeonVRItem(name, classification_for(world, name), ITEM_NAME_TO_ID[name], world.player)


def get_random_filler_item_name(world: AncientDungeonVRWorld) -> str:
    if world.random.randint(0, 99) < world.options.trap_chance:
        return world.random.choice(TRAP_ITEMS)
    return world.random.choice(FILLER_ITEMS)


def create_all_items(world: AncientDungeonVRWorld) -> None:
    pool: list[Item] = []
    for data in ITEMS:
        count = data["count"]
        if data["name"] == HEART_CONTAINER:
            count = world.options.heart_containers.value
        pool += [world.create_item(data["name"]) for _ in range(count)]

    unfilled = len(world.multiworld.get_unfilled_locations(world.player))
    if len(pool) > unfilled:
        raise Exception(f"{GAME}: {len(pool)} items for {unfilled} locations (player {world.player_name})")
    # Enough of the top-up insight counts in logic to buy every early board check; the rest is filler.
    from .locations import EARLY_BOARD_INSIGHT
    counted = 0
    for name in insight_top_up(world, unfilled - len(pool)):
        item = world.create_item(name)
        if counted < EARLY_BOARD_INSIGHT:
            item.classification = ItemClassification.progression_skip_balancing
            counted += INSIGHT_ITEMS[name]
        pool.append(item)
    pool += [world.create_filler() for _ in range(unfilled - len(pool))]
    world.multiworld.itempool += pool


def insight_top_up(world: AncientDungeonVRWorld, free: int) -> list[str]:
    """"10 Insight" items (some "25 Insight" if space is short) so that the insight outside the board covers
    every board price with a margin: the board's checks can always all be bought in the end."""
    import math
    from .locations import EARLY_BOARD_INSIGHT, LOCATION_DATA
    board = sum(d["price"] for d in LOCATION_DATA.values() if d["category"] == "insight_upgrade")
    have = sum(v for name, v in INSIGHT_ITEMS.items() if name not in (INSIGHT_10, INSIGHT_25))
    # at least enough to count in logic for the early board checks
    need = max(EARLY_BOARD_INSIGHT, math.ceil(board * INSIGHT_MARGIN) - have)
    if need <= 10 * free:
        return [INSIGHT_10] * math.ceil(need / 10)
    big = min(free, math.ceil((need - 10 * free) / 15))
    small = min(free - big, math.ceil(max(0, need - 25 * big) / 10))
    if 25 * big + 10 * small < need:
        import logging
        logging.warning(f"{GAME}: only room for {25 * big + 10 * small} of {need} extra insight "
                        f"(player {world.player_name}); some insight board checks may stay unaffordable")
    return [INSIGHT_25] * big + [INSIGHT_10] * small
