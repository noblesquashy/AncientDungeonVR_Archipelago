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

INSIGHT_10, INSIGHT_25 = "10 Insight", "25 Insight"
COIN_DONATION = "20 Coin Donation"
# Random filler: coins and heals. Insight and coin donations come in the counts the YAML sets (user,
# 2026-12-27); "25 Insight" is no longer used (its id stays reserved).
FILLER_ITEMS = [e["name"] for e in ITEMS
                if e["category"] == "filler" and e["name"] not in (INSIGHT_10, INSIGHT_25, COIN_DONATION)]
TRAP_ITEMS = [e["name"] for e in ITEMS if e["category"] == "trap"]
FOOD_ITEMS = [e["name"] for e in ITEMS if e["category"] == "food"]

# Weapon combo id -> its part item and how many parts build it (the game's own counts).
WEAPON_PARTS: dict[str, tuple[str, int]] = {
    e["key"]: (e["name"], e["count"]) for e in ITEMS if e["category"] == "weapon_part"
}

# Insight upgrade id -> item name ("Insight Upgrade: Hidden Passages").
UPGRADE_ITEMS: dict[str, str] = {e["key"]: e["name"] for e in ITEMS if e["category"] == "insight_upgrade"}

# Coin augment id -> its unlock item ("Augment Unlock: Honed Edge"): buying the augment is its check, attaching
# it to a slot needs this item (user, 2026-12-27).
AUGMENT_ITEMS: dict[str, str] = {e["key"]: e["name"] for e in ITEMS if e["category"] == "augment"}

# Insight only comes from items (user, 2026-12-26). Bestiary and POI entries pay ENTRY_INSIGHT_SCALE times the
# game's own amount (user, 2026-12-27: 948 in all, more than the whole board's 673), "10/25 Insight" their
# number. A bestiary amount the game files don't give is counted as 1 (the least any entry pays).
ENTRY_INSIGHT_SCALE = 4
INSIGHT_ITEMS: dict[str, int] = {
    e["name"]: (e["insight"] if e.get("insight") is not None else 1)
    * (ENTRY_INSIGHT_SCALE if e["category"] in ("bestiary_entry", "poi_entry") else 1)
    for e in ITEMS if "insight" in e
}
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
    "Augment Unlocks": set(AUGMENT_ITEMS.values()),
    "Bestiary Entries": {e["name"] for e in ITEMS if e["category"] == "bestiary_entry"},
    "POI Entries": {e["name"] for e in ITEMS if e["category"] == "poi_entry"},
    "Insight": set(INSIGHT_ITEMS) - {INSIGHT_25},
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

    pool += [world.create_item(INSIGHT_10) for _ in range(world.options.insight_injections.value)]
    pool += [world.create_item(COIN_DONATION) for _ in range(world.options.coin_donations.value)]
    pool += [world.create_item(AUGMENT_CRYSTAL) for _ in range(world.options.augment_crystal_injections.value)]

    unfilled = len(world.multiworld.get_unfilled_locations(world.player))
    if len(pool) > unfilled:
        raise Exception(f"{GAME}: {len(pool)} items for {unfilled} locations (player {world.player_name})")
    count_early_board_insight(pool)
    pool += [world.create_filler() for _ in range(unfilled - len(pool))]
    world.multiworld.itempool += pool


def count_early_board_insight(pool: list[Item]) -> None:
    """Makes enough insight items count in logic (world.collect) to buy every early board check: the
    "10 Insight" items first, then the entries that pay the most. The rest stay filler."""
    from .locations import EARLY_BOARD_INSIGHT, LOCATION_DATA
    payers = sorted((i for i in pool if i.name in INSIGHT_ITEMS),
                    key=lambda i: (i.name != INSIGHT_10, -INSIGHT_ITEMS[i.name], i.name))
    counted = 0
    for item in payers:
        if counted >= EARLY_BOARD_INSIGHT:
            break
        if not item.advancement:
            item.classification = ItemClassification.progression_skip_balancing
        counted += INSIGHT_ITEMS[item.name]
    board = sum(d["price"] for d in LOCATION_DATA.values() if d["category"] == "insight_upgrade")
    total = sum(INSIGHT_ITEMS[i.name] for i in payers)
    if total < board:  # every entry is always in the pool, so this would be a data mistake
        raise Exception(f"{GAME}: the pool pays {total} insight but the insight board costs {board}")
