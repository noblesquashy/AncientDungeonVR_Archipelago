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

from typing import TYPE_CHECKING

from worlds.generic.Rules import add_rule

from . import logic
from .game_data import ITEMS, QUESTS
from .items import AUGMENT_CRYSTAL, HEART_CONTAINER, INSIGHT_COUNT, SCRIBES_MONOCLE, UPGRADE_ITEMS, WEAPON_PARTS
from .locations import EARLY_BOARD, EARLY_BOARD_INSIGHT, LOCATION_DATA, VICTORY
from .logic import ALWAYS, Rule, all_of, any_of, at_least
from .regions import EXITS, FLOORS, THE_CRADLE, enter_rule

if TYPE_CHECKING:
    from .world import AncientDungeonVRWorld

# Augment slots cost 1, 1, 2, 2 crystals per weapon; repairing the anvil gives 2 for free. Only the Sword and
# Crossbow slots can hold anything important (user, 2026-12-27): their 8 slots cost 12, so with 10 crystals
# received all of them are affordable if no crystals go to Tome or Flail slots first. The plugin never refuses
# a purchase (user, 2026-12-27: the player buys what they want, even if a check in logic gets harder to reach).
IMPORTANT_SLOT_WEAPONS = ["swordknife", "crossbowdagger"]
CRYSTALS_FOR_IMPORTANT_SLOTS = 10
# Tome and Flail slots hold filler only; their rule asks for every slot to be affordable (24 - 2 free).
CRYSTALS_FOR_ALL_SLOTS = 22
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
# Relics outside every pool that only turn up once a quest unlocked them: Volatile Heart is The Savant's reward
# (achievement.unlocksItem) and spawns like the Heart relics, as an ethereal heart (user, 2026-12-27).
RELIC_AFTER_QUEST: dict[str, str] = {"volatile_heart": "the_savant"}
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
    """Rules are logic.Rule objects: the generator gets each rule's function, the logic review its text
    (world.rule_texts, world.rule_groups)."""
    p = world.player
    hearts_option = world.options.heart_containers.value
    groups = world.rule_groups

    def item(name: str, count: int = 1) -> Rule:
        return logic.has(name, p, count)

    def reach(region: str) -> Rule:
        return logic.reach(region, p)

    def reach_any(regions: list[str]) -> Rule:
        return any_of(reach(r) for r in regions)

    def relic(name: str) -> Rule:
        """The relic's item, and one of the upgrades it needs to turn up, if any."""
        if name not in RELIC_NEEDS:
            return item(name)
        return item(name) & any_of(item(n) for n in RELIC_NEEDS[name])

    def tier_3_relics(count: int) -> Rule:
        return at_least("Tier 3 relics", count, [relic(n) for n in TIER_3_RELICS], groups)

    def food(name: str) -> Rule:
        """The food's item and the upgrades that make it spawn."""
        return all_of([item(name), *(item(n) for n in FOOD_NEEDS.get(name, []))])

    def weapon(combo: str) -> Rule:
        if combo == "swordknife":
            return ALWAYS  # the starting weapon
        name, count = WEAPON_PARTS[combo]
        return item(name, count)

    def weapons_up_to(combo: str) -> Rule:
        return all_of(weapon(w) for w in WEAPON_ORDER[:WEAPON_ORDER.index(combo) + 1])

    # Picking the parts up is a separate thing from owning the weapon: the parts spawn by the save's own
    # pickup counts (the plugin leaves those vanilla), one weapon at a time, on these floors (scout logs).
    # Owning the weapon (being able to fight with it) needs all its part items.
    tome_floors = ["Infested Dungeon", "Noxious Sewers", "Forgotten Library", "Whispering Rooms"]
    part_access: dict[str, Rule] = {
        "crossbowdagger": ALWAYS,  # from the first floor on
        "magicwand": reach_any(tome_floors),  # after all crossbow parts were picked up
        "flailbomb": reach_any(tome_floors) & reach("Luminous Depths"),
    }

    def slots(combo: str) -> Rule:
        """Any augment slot of this weapon can be bought (an augment goes into a slot of its weapon)."""
        crystals = CRYSTALS_FOR_IMPORTANT_SLOTS if combo in IMPORTANT_SLOT_WEAPONS else CRYSTALS_FOR_ALL_SLOTS
        return weapon(combo) & item(AUGMENT_CRYSTAL, crystals)

    def traverse(floor: str) -> Rule:
        """Get through a floor without damage: reach it and be able to go on to a next floor."""
        return reach(floor) & any_of(enter_rule(world, nxt) for nxt in EXITS[floor])

    def floors_reachable(count: int) -> Rule:
        return at_least("Places reached", count, [reach(f) for f in FLOORS], groups)

    if hearts_option >= 4:
        hale_and_hearty = item(HEART_CONTAINER, 4)
    else:
        hale_and_hearty = item(HEART_CONTAINER, hearts_option) & all_of(relic(n) for n in HEART_RELICS)

    # ---------- each quest's own condition; chains are added below ----------
    own: dict[str, Rule] = {
        # weapons ("Armaments": Assassin = crossbow, Magician = tome, Paladin = flail, Mercenary = sword).
        # "Collect all parts" reads the save's story_X flag, which follows the pickups (a_contract_breached.lua).
        "a_contract_breached": part_access["crossbowdagger"],
        "a_pact_sundered": part_access["magicwand"],
        "a_vow_forsworn": part_access["flailbomb"],
        # The four "buy 5 augments" quests aren't checks: they need beast blood from several Beast fights.
        "hammer_time": item(AUGMENT_CRYSTAL, CRYSTALS_FOR_HAMMER_TIME),
        # relics
        "ur2op": reach_any(TIER_3) & tier_3_relics(TIER_3_RELICS_FOR_UR2OP),
        "they_belong_in_a_museum": tier_3_relics(len(TIER_3_RELICS)),
        "reliquary_carry": reach_any(TIER_4) & tier_3_relics(len(TIER_3_RELICS)),
        "second_sight": reach("Whispering Rooms") & relic(SCRIBES_MONOCLE),
        "unerring_daring": weapon("crossbowdagger") | weapon("magicwand"),  # a ranged weapon
        # food (picking food up needs its item)
        "feed_the_friend": food("Dragonfruit"),
        "dentist_delight": at_least("Foods", FOODS_FOR_GOLDEN_FOOD, [food(n) for n in ALL_FOOD], groups),
        "fine_dining": food("Dragonfruit"),
        "overstuffed": all_of(any_of(food(n) for n in tier) for tier in FOOD_TIERS),
        "hale_and_hearty": hale_and_hearty,
        # Hidden board milestones (not checks) that open later quests. prog_X_unlocked completes when X is bought,
        # or in the home base once X is active (prog_*.lua: IsBought, which the plugin ties to X's item).
        "prog_jackpot_junction_unlocked": item(JACKPOT_JUNCTION),
        "prog_orbs_galore_unlocked": item(ORBS_GALORE),
        "prog_shiney_slimey_unlocked": item(SHINEY_SLIMEY),
        "prog_exotic_delicacies_unlocked": item(EXOTIC_DELICACIES),
        "prog_encountered_a_poi": item(POI_UPGRADE),
        "prog_encountered_a_dragonfruit": food("Dragonfruit"),
        # places and enemies
        "mosquito_bite": reach(THE_CRADLE),  # completes on entering The Cradle (user, 2026-12-26)
        "art_critic": reach("Whispering Rooms"),  # living paintings
        "un_parry_leled": reach("Forgotten Library"),  # enemy_fg_possessed_armor
        "grand_cartographer": floors_reachable(len(FLOORS)),  # a POI on every floor
        "the_bestiary": floors_reachable(7),  # 45 different creatures
        # Long counter quests that work on any floor: only once 4 places (the Gatehouse counts, connectors
        # too) are reachable, so a seed never asks for them while only the Gatehouse is open (user, 2026-12-26).
        **{q: floors_reachable(GRIND_FLOORS) for q in GRIND_ANYWHERE_QUESTS},
        # Coin quests (live test 2026-12-26: the seed asked for Cleared Out with only the Gatehouse open).
        # Coins pile up over several floors; a shop holds too few items for four without the restock.
        "big_spender": floors_reachable(GRIND_FLOORS),  # acquire 4 shop items in one delve
        "deep_pockets": floors_reachable(GRIND_FLOORS),  # hold 250 coins at once
        "cleared_out": item(BUSINESS_SENSELESS) & floors_reachable(GRIND_FLOORS),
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

    def quest_rule(quest: str) -> Rule:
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
                rules.append(all_of(item(n) for n in QUEST_UPGRADES[q]))
            todo += QUEST_AFTER.get(q, [])
        return all_of(rules)

    # ---------- NPC talks ----------
    # The weapon talks follow the parts being complete; whether they also wait for the weapon to be usable
    # isn't known, so they ask for both.
    talk: dict[str, Rule] = {
        "blacksmith:crossbow": part_access["crossbowdagger"] & weapons_up_to("crossbowdagger"),
        "blacksmith:tome": part_access["magicwand"] & weapons_up_to("magicwand"),
        "blacksmith:flail": part_access["flailbomb"] & weapons_up_to("flailbomb"),
        "blacksmith:augmentcrystals": item(AUGMENT_CRYSTAL),
    }

    def put(location, rule: Rule) -> None:
        if rule.op == "true":
            return
        add_rule(location, rule.fn)
        world.rule_texts[location.name] = rule.text

    for location in world.get_locations():
        data = LOCATION_DATA.get(location.name)
        if data is None:
            continue
        category, key = data["category"], data["key"]
        if category == "quest":
            put(location, quest_rule(key))
        elif category == "talk":
            if key in talk:
                put(location, talk[key])
        elif category == "weapon_part":
            put(location, part_access[key.split(":")[0]])
        elif category == "augment_slot":
            put(location, slots(key.split(":")[0]))
        elif category == "augment":
            # A shared augment (Viscous Coating) can be bought in any of its shops; buying one needs a slot.
            put(location, any_of(slots(c) for c in data["shops"]) if "shops" in data else slots(key.split("_")[1]))
        elif category == "poi":
            put(location, item(POI_UPGRADE))
        elif category == "bestiary":
            if key.startswith(("poi_", "enemy_poi_")):  # creatures of a point of interest
                put(location, item(POI_UPGRADE))
            elif key == "enemy_slime_golden":
                put(location, item(SHINEY_SLIMEY))
        elif category == "relic":
            needs = RELIC_NEEDS.get(ITEM_NAME_OF_RELIC.get(key, ""))
            rules = [any_of(item(n) for n in needs)] if needs else []
            if key in RELIC_AFTER_QUEST:
                rules.append(quest_rule(RELIC_AFTER_QUEST[key]))
            if rules:
                put(location, all_of(rules))
        elif category == "crystal" and key in CRYSTAL_UPGRADES:
            put(location, item(CRYSTAL_UPGRADES[key]))
        elif category == "insight_upgrade" and location.name in EARLY_BOARD:
            # The first two purchases on the board: enough insight for all five (the plugin makes the player
            # buy these before anything deeper). Deeper ones have no rule: they hold filler only (locations.py).
            counted = item(INSIGHT_COUNT, EARLY_BOARD_INSIGHT)  # written "Insight" rather than the state key
            put(location, Rule(counted.fn, f"Insight>={EARLY_BOARD_INSIGHT}"))

    world.multiworld.completion_condition[p] = lambda state: state.has(VICTORY, p)
