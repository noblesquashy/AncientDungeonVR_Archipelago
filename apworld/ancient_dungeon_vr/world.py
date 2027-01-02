from collections.abc import Mapping
from typing import Any

from worlds.AutoWorld import World

from . import items, locations, regions, rules, web_world
from . import options as advr_options  # renamed: World already has an "options" attribute

# Bumped together with archipelago.json's world_version; the client warns on a mismatch.
WORLD_VERSION = "0.5.0"


class AncientDungeonVRWorld(World):
    """
    Ancient Dungeon VR is a roguelite dungeon crawler built from voxels: descend through randomly built floors,
    collect relics, food and weapon parts, and reach The Beast at the bottom of the dungeon.
    In Archipelago, every floor and connector is locked until its item arrives, relics and food stay
    see-through until unlocked, and quests, bestiary entries, points of interest, NPC talks, weapon parts and
    the Blacksmith's anvil send checks. The goal is to defeat The Beast.
    """

    game = items.GAME
    web = web_world.AncientDungeonVRWebWorld()

    options_dataclass = advr_options.AncientDungeonVROptions
    options: advr_options.AncientDungeonVROptions

    location_name_to_id = locations.LOCATION_NAME_TO_ID
    item_name_to_id = items.ITEM_NAME_TO_ID
    location_name_groups = locations.LOCATION_NAME_GROUPS
    item_name_groups = items.ITEM_NAME_GROUPS

    origin_region_name = regions.HOME_BASE
    topology_present = True

    def get_logic_items(self) -> set[str]:
        """Items the rules depend on with these options (made progression). Computed on first use: item-link
        group worlds create items without running generate_early."""
        if "_logic_items" not in self.__dict__:
            self._logic_items = rules.logic_items(self)
        return self._logic_items

    def generate_early(self) -> None:
        self.get_logic_items()
        # One of the first floor unlocks comes early, so the first runs aren't spent on the Gatehouse alone.
        first_steps = [regions.UNLOCK_ITEM[f] for f in regions.EXITS[regions.START_FLOOR]]
        if not any(self.options.start_inventory.value.get(name, 0) for name in first_steps):
            self.multiworld.early_items[self.player][self.random.choice(first_steps)] = 1

    def create_regions(self) -> None:
        # Each rule written out, by entrance or location name, and the members of named counts: read by the
        # logic review (tools/logic_review.py), unused in generation.
        self.rule_texts: dict[str, str] = {}
        self.rule_groups: dict[str, list[str]] = {}
        regions.create_and_connect_regions(self)
        locations.create_all_locations(self)

    def create_items(self) -> None:
        items.create_all_items(self)

    def set_rules(self) -> None:
        rules.set_all_rules(self)

    def create_item(self, name: str) -> items.AncientDungeonVRItem:
        return items.create_item(self, name)

    # Insight items that are progression also add their insight to a count the rules read (items.INSIGHT_COUNT).
    def collect(self, state, item) -> bool:
        changed = super().collect(state, item)
        if changed and item.name in items.INSIGHT_ITEMS:
            state.prog_items[self.player][items.INSIGHT_COUNT] += items.INSIGHT_ITEMS[item.name]
        return changed

    def remove(self, state, item) -> bool:
        changed = super().remove(state, item)
        if changed and item.name in items.INSIGHT_ITEMS:
            state.prog_items[self.player][items.INSIGHT_COUNT] -= items.INSIGHT_ITEMS[item.name]
        return changed

    def get_filler_item_name(self) -> str:
        return items.get_random_filler_item_name(self)

    def fill_slot_data(self) -> Mapping[str, Any]:
        return {
            **self.options.as_dict(
                "easy_quests", "difficult_quests", "heart_containers", "rare_check_progression",
                "insight_injections", "coin_donations", "augment_crystal_injections", "trap_chance", "death_link",
                "death_link_give_up", "skip_tutorial_rooms", "starting_coin_donation",
            ),
            "entry_insight_scale": items.ENTRY_INSIGHT_SCALE,  # the plugin pays entries this many times over
            "world_version": WORLD_VERSION,
        }
