"""Regions: the home base plus one region per floor and connector.

Items persist between runs, so a region counts as reachable when some run can get there: it needs its own
unlock item, a reachable floor that leads into it, and (for deeper floors) enough permanent Heart Containers.
Route map: notes/archipelago.md, "ADVR route map and region logic" (from gamedata/world/world_graph.json).
"""
from __future__ import annotations

from typing import TYPE_CHECKING

from BaseClasses import CollectionState, Region

from .game_data import ITEMS
from .items import HEART_CONTAINER

if TYPE_CHECKING:
    from .world import AncientDungeonVRWorld

HOME_BASE = "Home Base"
START_FLOOR = "Overgrown Gatehouse"
THE_CRADLE = "The Cradle"

# Floor label -> its unlock item ("X Floor" / "X Connector"); the start floor has none.
UNLOCK_ITEM: dict[str, str] = {
    e["name"].rsplit(" ", 1)[0]: e["name"] for e in ITEMS if e["category"] == "floor"
}
FLOORS: list[str] = [START_FLOOR, *UNLOCK_ITEM]

# Ways on from each floor: drops after the boss, side openings, connector gates and connector ends.
EXITS: dict[str, list[str]] = {
    "Overgrown Gatehouse": ["Entangled Thicket", "Infested Dungeon", "Maggot Caves"],
    "Entangled Thicket": ["Sunken Courtyard"],
    "Maggot Caves": ["Noxious Sewers"],
    "Sunken Courtyard": ["Forgotten Library", "Whispering Rooms"],
    "Infested Dungeon": ["Forgotten Library"],
    "Noxious Sewers": ["Forgotten Library", "Whispering Rooms"],
    "Forgotten Library": ["Gloaming Mines", "Scorched Archives"],
    "Scorched Archives": ["Luminous Depths"],
    "Whispering Rooms": ["Gloaming Mines", "Luminous Depths"],
    "Gloaming Mines": ["The Cradle"],
    "Luminous Depths": ["The Cradle"],
    "The Cradle": [],
}

# Permanent Heart Containers expected before entering a floor (capped by the heart_containers option).
HEARTS_NEEDED: dict[str, int] = {
    "Forgotten Library": 1, "Whispering Rooms": 1, "Scorched Archives": 1,
    "Gloaming Mines": 2, "Luminous Depths": 2,
    "The Cradle": 3,
}


def hearts_needed(world: AncientDungeonVRWorld, floor: str) -> int:
    return min(HEARTS_NEEDED.get(floor, 0), world.options.heart_containers.value)


def can_enter(world: AncientDungeonVRWorld, floor: str, state: CollectionState) -> bool:
    """The unlock and hearts for a floor, not counting how to get next to it."""
    if floor == START_FLOOR:
        return True
    return state.has(UNLOCK_ITEM[floor], world.player) and \
        state.has(HEART_CONTAINER, world.player, hearts_needed(world, floor))


def create_and_connect_regions(world: AncientDungeonVRWorld) -> None:
    regions = {name: Region(name, world.player, world.multiworld) for name in [HOME_BASE, *FLOORS]}
    world.multiworld.regions += regions.values()

    regions[HOME_BASE].connect(regions[START_FLOOR], "Start a Run")
    for source, targets in EXITS.items():
        for target in targets:
            regions[source].connect(
                regions[target], f"{source} to {target}",
                lambda state, t=target: can_enter(world, t, state),
            )
