"""Access rules beyond "can reach the region".

Every rule errs on the safe side: when the game's exact trigger isn't known, the rule asks for more than the
game probably needs, never less. Sources: the quest scripts (gamedata/achievements/*.lua), data/quest_list.csv,
and the scout logs and save diffs of earlier test runs (notes/research-log.md).

Two things shape most quest rules:
- The quest board only shows a quest once its predecessors are done (data/quests.json), so a quest's rule
  includes every rule up its chain, also for predecessors that aren't checks themselves.
- Relics and food can only be taken once their item has arrived, so quests about relics or food need items.
- A fresh save has no insight upgrades, and several of them switch on whole kinds of checks (POIs, secret
  rooms, orbs, foods, golden slimes ...). In AP the upgrade's item switches it on (UPGRADE_GATES).
"""
from __future__ import annotations

from collections.abc import Callable
from typing import TYPE_CHECKING

from BaseClasses import CollectionState
from worlds.generic.Rules import add_rule

from .game_data import ITEMS, QUESTS
from .items import AUGMENT_CRYSTAL, HEART_CONTAINER, INSIGHT_COUNT, SCRIBES_MONOCLE, UPGRADE_ITEMS, WEAPON_PARTS
from .locations import EARLY_BOARD, EARLY_BOARD_INSIGHT, LOCATION_DATA, VICTORY
from .regions import EXITS, FLOORS, THE_CRADLE, can_enter

if TYPE_CHECKING:
    from .world import AncientDungeonVRWorld

Rule = Callable[[CollectionState], bool]

# All 16 augment slots cost 24 crystals (prices 1, 1, 2, 2 per weapon); repairing the anvil gives 2 for free.
# With this many crystals received every slot is affordable in any buying order, so a slot that is in logic
# can never be out of reach because the crystals went elsewhere first.
CRYSTALS_FOR_SLOTS = 22
# Hammer Time needs one augment on one slot: the anvil's 2 free crystals already buy a slot; this is margin.
CRYSTALS_FOR_HAMMER_TIME = 2

TIER_3 = ["Forgotten Library", "Whispering Rooms"]
TIER_4 = ["Gloaming Mines", "Luminous Depths"]

# Tier-3 relics ("highly powerful items"). UR2OP wants three taken in one run, which only happens reliably
# once most of them can be taken: 20 of the 26 in the first pass.
TIER_3_RELICS = [e["name"] for e in ITEMS if e["category"] == "relic" and e.get("tier") == 3]
TIER_3_RELICS_FOR_UR2OP = 20

# Quests that need many repeats of something every floor has (pots, chests, rooms, shops, Bandit Boxes,
# secret rooms, Mimics, Golden Slimes, Challenge Chests).
GRIND_ANYWHERE_QUESTS = ["ceramic_panic", "master_of_unlocking", "wanderlust", "grand_spammed", "double_or_nothing",
                         "attics_anonymous", "errant_entrance", "surprise_teeth", "shiney_slimey",
                         "mind_if_we_pop_in"]
GRIND_FLOORS = 4

# Overstuffed counts four food tiers in one delve (overstuffed.lua): potato, apple and steak kinds, dragonfruit.
FOOD_TIERS = [["Potato", "Yam", "Beet"], ["Apple", "Plum", "Pear", "Orange"], ["Steak", "Chicken"], ["Dragonfruit"]]
ALL_FOOD = [e["name"] for e in ITEMS if e["category"] == "food"]
# Dentist's Delight: eat a golden food. Golden food turns up rarely and can be any kind, so half of them.
FOODS_FOR_GOLDEN_FOOD = 6

# Hale and Hearty: 5 full hearts (MaxHealth >= 10). Without 4 Heart Containers, the max-health relics.
HEART_RELICS = ["Charm of a First Love", "Dowry Chest", "Heavy Yoke"]

WEAPON_ORDER = ["crossbowdagger", "magicwand", "flailbomb"]

# ---------- what insight upgrades switch on (gamedata/progress_shops/acolyte/*.lua and their texts) ----------
POI_UPGRADE = UPGRADE_ITEMS["a_point_of_interest"]  # "Areas featuring unique elements may be found"
HIDDEN_PASSAGES = UPGRADE_ITEMS["hidden_passages"]  # secret rooms in walls, ceilings, floors
DEVILISH_DEALS = UPGRADE_ITEMS["devilish_deals"]  # sacrifice statues
ORBS_GALORE = UPGRADE_ITEMS["orbs_galore"]  # without it: no orbs in any drop table, Alchemist's Mark weight 0
EXOTIC_DELICACIES = UPGRADE_ITEMS["exotic_delicacies"]  # without it: steak and dragonfruit spawn as potatoes
GOURMET_SELECTIONS = UPGRADE_ITEMS["gourmet_selections"]  # potato -> yam/beet, apple -> plum/cheese/pear/orange,
                                                         # steak -> chicken
JACKPOT_JUNCTION = UPGRADE_ITEMS["jackpot_junction"]  # slot machines in shops
SHINEY_SLIMEY = UPGRADE_ITEMS["shiney_slimey"]  # slimes may spawn as Golden Slimes
WILLFUL_HEARTS = UPGRADE_ITEMS["willful_hearts"]  # ethereal hearts may roll as one of the five Heart relics
PRECIOUS_POTTERY = UPGRADE_ITEMS["honeypot"]  # golden pots
BUSINESS_SENSELESS = UPGRADE_ITEMS["business_senseless"]  # merchants restock an item after each purchase
GATING_UPGRADES = [POI_UPGRADE, HIDDEN_PASSAGES, DEVILISH_DEALS, ORBS_GALORE, EXOTIC_DELICACIES,
                   GOURMET_SELECTIONS, JACKPOT_JUNCTION, SHINEY_SLIMEY, WILLFUL_HEARTS, PRECIOUS_POTTERY,
                   BUSINESS_SENSELESS]

FOOD_NEEDS: dict[str, list[str]] = {
    "Steak": [EXOTIC_DELICACIES], "Dragonfruit": [EXOTIC_DELICACIES],
    "Yam": [GOURMET_SELECTIONS], "Beet": [GOURMET_SELECTIONS], "Plum": [GOURMET_SELECTIONS],
    "Pear": [GOURMET_SELECTIONS], "Orange": [GOURMET_SELECTIONS], "Cheese": [GOURMET_SELECTIONS],
    "Chicken": [EXOTIC_DELICACIES, GOURMET_SELECTIONS],
}
# Relic sources beyond the normal pools: SPECIAL = sacrifice statues and secret rooms. Each entry lists
# alternatives (any one is enough).
HEART_RELIC_IDS = {"winsome_heart", "covetous_heart", "impassioned_heart", "tortured_heart", "resolute_heart"}
COMMON_POOLS = {"SHOP", "PODEST", "CHEST", "GOLDEN_CHEST", "BOSS"}


def relic_needs(item: dict) -> list[str] | None:
    """Upgrade items of which one is needed before this relic can turn up, or None."""
    if item["key"] in HEART_RELIC_IDS:
        return [WILLFUL_HEARTS]
    if item["key"] == "alchemists_mark":
        return [ORBS_GALORE]
    if not set(item.get("pools", [])) & COMMON_POOLS and "SPECIAL" in item.get("pools", []):
        return [DEVILISH_DEALS, HIDDEN_PASSAGES] + ([PRECIOUS_POTTERY] if item["key"] == "velvet_purse" else [])
    return None


RELIC_NEEDS: dict[str, list[str]] = {e["name"]: n for e in ITEMS if e["category"] == "relic" and (n := relic_needs(e))}
QUEST_UPGRADES: dict[str, list[str]] = {
    "attics_anonymous": [HIDDEN_PASSAGES], "errant_entrance": [HIDDEN_PASSAGES],  # secret rooms
    "jackpot": [JACKPOT_JUNCTION], "shiney_slimey": [SHINEY_SLIMEY],
    "orb_some_trio": [ORBS_GALORE], "insistent_demands": [ORBS_GALORE], "itsy_bitsy": [ORBS_GALORE],
    "grand_cartographer": [POI_UPGRADE], "second_sight": [POI_UPGRADE],  # POIs
}
CRYSTAL_UPGRADES: dict[str, str] = {"DestroyedGoldenPot": PRECIOUS_POTTERY, "WonJackpot": JACKPOT_JUNCTION}

QUEST_AFTER: dict[str, list[str]] = {q["key"]: q["after"] for q in QUESTS}
ITEM_NAME_OF_RELIC: dict[str, str] = {e["key"]: e["name"] for e in ITEMS if e["category"] == "relic"}


def logic_items(world: AncientDungeonVRWorld) -> set[str]:
    """Items that rules depend on with these options, beyond the always-progression ones. They must be
    progression, or the generator won't count them (items.classification_for uses this)."""
    names: set[str] = set(GATING_UPGRADES)
    if world.options.easy_quests or world.options.difficult_quests:
        # Easy quests hang off food and relic quests too: Itsy Bitsy follows Dentist's Delight, Hale and Hearty
        # follows Feed the Friend, and Deep Cut and four more follow UR2OP.
        names.update(ALL_FOOD)
        names.update(TIER_3_RELICS)
    if world.options.easy_quests:
        names.add(SCRIBES_MONOCLE)
        if world.options.heart_containers < 4:
            names.update(HEART_RELICS)
    return names


def set_all_rules(world: AncientDungeonVRWorld) -> None:
    p = world.player
    hearts_option = world.options.heart_containers.value

    def reach(region: str) -> Rule:
        return lambda state: state.can_reach_region(region, p)

    def reach_any(regions: list[str]) -> Rule:
        return lambda state: any(state.can_reach_region(r, p) for r in regions)

    def relic(name: str, state: CollectionState) -> bool:
        return state.has(name, p) and (name not in RELIC_NEEDS or state.has_any(RELIC_NEEDS[name], p))

    def relics(names: list[str], state: CollectionState) -> int:
        return sum(relic(n, state) for n in names)

    def food(name: str, state: CollectionState) -> bool:
        return state.has(name, p) and state.has_all(FOOD_NEEDS.get(name, []), p)

    def foods(names: list[str], state: CollectionState) -> int:
        return sum(food(n, state) for n in names)

    def weapon(combo: str) -> Rule:
        if combo == "swordknife":
            return lambda state: True  # the starting weapon
        item, count = WEAPON_PARTS[combo]
        return lambda state: state.has(item, p, count)

    def weapons_up_to(combo: str) -> Rule:
        needed = WEAPON_ORDER[:WEAPON_ORDER.index(combo) + 1]
        return lambda state: all(weapon(w)(state) for w in needed)

    # Picking the parts up is a separate thing from owning the weapon: the parts spawn by the save's own
    # pickup counts (the plugin leaves those vanilla), one weapon at a time, on these floors (scout logs).
    # Owning the weapon (being able to fight with it) needs all its part items.
    tome_floors = ["Infested Dungeon", "Noxious Sewers", "Forgotten Library", "Whispering Rooms"]
    part_access: dict[str, Rule] = {
        "crossbowdagger": lambda state: True,  # from the first floor on
        "magicwand": reach_any(tome_floors),  # after all crossbow parts were picked up
        "flailbomb": lambda state: reach_any(tome_floors)(state) and state.can_reach_region("Luminous Depths", p),
    }

    def slots(combo: str) -> Rule:
        return lambda state: weapon(combo)(state) and state.has(AUGMENT_CRYSTAL, p, CRYSTALS_FOR_SLOTS)

    def traverse(floor: str) -> Rule:
        """Get through a floor without damage: reach it and be able to go on to a next floor."""
        return lambda state: state.can_reach_region(floor, p) and any(
            can_enter(world, nxt, state) for nxt in EXITS[floor])

    def floors_reachable(n: int) -> Rule:
        return lambda state: sum(state.can_reach_region(f, p) for f in FLOORS) >= n

    # Beast-blood augments: blood comes from damaging The Beast, also on a death in the fight.
    beast_blood = reach(THE_CRADLE)

    def hale_and_hearty(state: CollectionState) -> bool:
        if hearts_option >= 4:
            return state.has(HEART_CONTAINER, p, 4)
        return state.has(HEART_CONTAINER, p, hearts_option) and relics(HEART_RELICS, state) == len(HEART_RELICS)

    # ---------- each quest's own condition; chains are added below ----------
    own: dict[str, Rule] = {
        # weapons ("Armaments": Assassin = crossbow, Magician = tome, Paladin = flail, Mercenary = sword).
        # "Collect all parts" reads the save's story_X flag, which follows the pickups (a_contract_breached.lua).
        "a_contract_breached": part_access["crossbowdagger"],
        "a_pact_sundered": part_access["magicwand"],
        "a_vow_forsworn": part_access["flailbomb"],
        # "Buy at least 5 different augments": 1 to 3 per weapon cost coins, the rest beast blood
        "merciless_killer": lambda s: slots("crossbowdagger")(s) and beast_blood(s),
        "eldritch_mage": lambda s: slots("magicwand")(s) and beast_blood(s),
        "holy_champion": lambda s: slots("flailbomb")(s) and beast_blood(s),
        "savage_soldier": lambda s: slots("swordknife")(s) and beast_blood(s),
        "hammer_time": lambda s: s.has(AUGMENT_CRYSTAL, p, CRYSTALS_FOR_HAMMER_TIME),
        # relics
        "ur2op": lambda s: reach_any(TIER_3)(s) and relics(TIER_3_RELICS, s) >= TIER_3_RELICS_FOR_UR2OP,
        "they_belong_in_a_museum": lambda s: relics(TIER_3_RELICS, s) == len(TIER_3_RELICS),
        "reliquary_carry": lambda s: reach_any(TIER_4)(s) and relics(TIER_3_RELICS, s) == len(TIER_3_RELICS),
        "second_sight": lambda s: s.can_reach_region("Whispering Rooms", p) and relic(SCRIBES_MONOCLE, s),
        "unerring_daring": lambda s: weapon("crossbowdagger")(s) or weapon("magicwand")(s),  # a ranged weapon
        # food (picking food up needs its item)
        "feed_the_friend": lambda s: food("Dragonfruit", s),
        "dentist_delight": lambda s: foods(ALL_FOOD, s) >= FOODS_FOR_GOLDEN_FOOD,
        "fine_dining": lambda s: food("Dragonfruit", s),
        "overstuffed": lambda s: all(foods(tier, s) > 0 for tier in FOOD_TIERS),
        "hale_and_hearty": hale_and_hearty,
        # Hidden board milestones (not checks) that open later quests. prog_X_unlocked completes when X is bought,
        # or in the home base once X is active (prog_*.lua: IsBought, which the plugin ties to X's item).
        "prog_jackpot_junction_unlocked": lambda s: s.has(JACKPOT_JUNCTION, p),
        "prog_orbs_galore_unlocked": lambda s: s.has(ORBS_GALORE, p),
        "prog_shiney_slimey_unlocked": lambda s: s.has(SHINEY_SLIMEY, p),
        "prog_exotic_delicacies_unlocked": lambda s: s.has(EXOTIC_DELICACIES, p),
        "prog_encountered_a_poi": lambda s: s.has(POI_UPGRADE, p),
        "prog_encountered_a_dragonfruit": lambda s: food("Dragonfruit", s),
        # places and enemies
        "mosquito_bite": reach(THE_CRADLE),  # completes on entering The Cradle (user, 2026-12-26)
        "art_critic": reach("Whispering Rooms"),  # living paintings
        "un_parry_leled": reach("Forgotten Library"),  # enemy_fg_possessed_armor
        "grand_cartographer": lambda s: all(s.can_reach_region(f, p) for f in FLOORS),  # a POI on every floor
        "the_bestiary": floors_reachable(7),  # 45 different creatures
        # Long counter quests that work on any floor: only once 4 places (the Gatehouse counts, connectors
        # too) are reachable, so a seed never asks for them while only the Gatehouse is open (user, 2026-12-26).
        **{q: floors_reachable(GRIND_FLOORS) for q in GRIND_ANYWHERE_QUESTS},
        # Coin quests (live test 2026-12-26: the seed asked for Cleared Out with only the Gatehouse open).
        # Coins pile up over several floors; a shop holds too few items for four without the restock.
        "big_spender": floors_reachable(GRIND_FLOORS),  # acquire 4 shop items in one delve
        "deep_pockets": floors_reachable(GRIND_FLOORS),  # hold 250 coins at once
        "cleared_out": lambda s: s.has(BUSINESS_SENSELESS, p) and floors_reachable(GRIND_FLOORS)(s),
        "untouchable_trek": reach_any(TIER_3),
        "the_gatekeeper": traverse("Overgrown Gatehouse"),
        "the_delver": traverse("Infested Dungeon"),
        "the_cultivator": traverse("Sunken Courtyard"),
        "the_anosmic": traverse("Noxious Sewers"),
        "the_librarian": traverse("Forgotten Library"),
        "the_savant": traverse("Whispering Rooms"),
        "the_miner": traverse("Gloaming Mines"),
        "the_spelunker": traverse("Luminous Depths"),
    }

    def chain_rules(quest: str) -> list[Rule]:
        """The quest's own rule plus every predecessor's, each once."""
        rules: list[Rule] = []
        seen: set[str] = set()
        todo = [quest]
        while todo:
            q = todo.pop()
            if q in seen:
                continue
            seen.add(q)
            if q in own:
                rules.append(own[q])
            if q in QUEST_UPGRADES:
                rules.append(lambda s, needed=QUEST_UPGRADES[q]: s.has_all(needed, p))
            todo += QUEST_AFTER.get(q, [])
        return rules

    def quest_rule(quest: str) -> Rule | None:
        rules = chain_rules(quest)
        if not rules:
            return None
        return lambda state: all(rule(state) for rule in rules)

    # ---------- NPC talks ----------
    # The weapon talks follow the parts being complete; whether they also wait for the weapon to be usable
    # isn't known, so they ask for both.
    talk: dict[str, Rule] = {
        "blacksmith:crossbow": lambda s: part_access["crossbowdagger"](s) and weapons_up_to("crossbowdagger")(s),
        "blacksmith:tome": lambda s: part_access["magicwand"](s) and weapons_up_to("magicwand")(s),
        "blacksmith:flail": lambda s: part_access["flailbomb"](s) and weapons_up_to("flailbomb")(s),
        "blacksmith:augmentcrystals": lambda s: s.has(AUGMENT_CRYSTAL, p),
    }

    for location in world.get_locations():
        data = LOCATION_DATA.get(location.name)
        if data is None:
            continue
        category, key = data["category"], data["key"]
        if category == "quest":
            rule = quest_rule(key)
            if rule:
                add_rule(location, rule)
        elif category == "talk":
            if key in talk:
                add_rule(location, talk[key])
        elif category == "weapon_part":
            add_rule(location, part_access[key.split(":")[0]])
        elif category in ("augment_slot", "augment"):
            combo = key.split(":")[0] if category == "augment_slot" else key.split("_")[1]
            add_rule(location, slots(combo))
        elif category == "poi":
            add_rule(location, lambda s: s.has(POI_UPGRADE, p))
        elif category == "bestiary":
            if key.startswith(("poi_", "enemy_poi_")):  # creatures of a point of interest
                add_rule(location, lambda s: s.has(POI_UPGRADE, p))
            elif key == "enemy_slime_golden":
                add_rule(location, lambda s: s.has(SHINEY_SLIMEY, p))
        elif category == "relic":
            needs = RELIC_NEEDS.get(ITEM_NAME_OF_RELIC.get(key, ""))
            if needs:
                add_rule(location, lambda s, needs=needs: s.has_any(needs, p))
        elif category == "crystal" and key in CRYSTAL_UPGRADES:
            add_rule(location, lambda s, needed=CRYSTAL_UPGRADES[key]: s.has(needed, p))
        elif category == "insight_upgrade" and location.name in EARLY_BOARD:
            # The first two purchases on the board: enough insight for all five (the plugin makes the player
            # buy these before anything deeper). Deeper ones have no rule: they hold filler only (locations.py).
            add_rule(location, lambda s: s.has(INSIGHT_COUNT, p, EARLY_BOARD_INSIGHT))

    world.multiworld.completion_condition[p] = lambda state: state.has(VICTORY, p)
