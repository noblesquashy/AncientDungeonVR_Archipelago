"""Builds the apworld's item and location tables from the reviewed sheet data.

    py tools/build_ap_tables.py          # writes apworld/ancient_dungeon_vr/data/{items,locations}.json

Inputs (all in data/):
  beast_win_reviewed.csv  the shared sheet's Beast Win tab: a row is a check when "In first pass" = Yes
  relic_list.csv          relic names and categories (Important relics are "useful" items)
  quest_list.csv          quest tiers (Easy / Difficult) for the two quest options
  insight_upgrades.csv    the Acolyte's 24 insight upgrades (price, chain, effect) and
  poi_insight.csv         each POI's insight: both refreshed from the game files when the game is
                          installed (ADVR_GAME_DIR or this PC's path), otherwise read as they are
  bestiary_insight.json   optional: each creature's insight, written in game by the plugin to
                          <game>/UserData/ADVRArchipelago/scout/ (the enemy registry isn't in the game
                          files); copy it here. Without it bestiary entries get insight null.

The JSON files are the single source of truth for names and ids: the apworld reads them, and the
plugin embeds the same files (plugin/APClient/APClient.csproj), so both sides always agree.
quests.json holds the quest board order (which quest appears after which) for the world's rules.

Ids never change once given out: an existing table is read first and every (category, key) keeps
its id; only new entries get new ids, at the end of their category's block. Never renumber.
  locations: 7_770_000 + block      items: 7_780_000 + block
"""
import csv
import json
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
DATA = REPO / "data"
OUT = REPO / "apworld" / "ancient_dungeon_vr" / "data"

GAMEDATA = Path(__import__("os").environ.get("ADVR_GAME_DIR", r"E:\SteamLibrary\steamapps\common\Ancient Dungeon VR")) \
    / "Ancient_Dungeon_Data" / "StreamingAssets" / "gamedata"

LOCATION_BASE = 7_770_000
ITEM_BASE = 7_780_000

# Same table as plugin/APClient/Floors.cs: index (used in ids), enum name, label, kind, has boss.
FLOORS = [
    (0, "OVERGROWN_GATEHOUSE", "Overgrown Gatehouse", "main", True),
    (1, "ENTANGLED_THICKET", "Entangled Thicket", "connector", False),
    (2, "MAGGOT_CAVES", "Maggot Caves", "connector", False),
    (3, "SUNKEN_COURTYARD", "Sunken Courtyard", "alternative", True),
    (4, "INFESTED_DUNGEON", "Infested Dungeon", "main", True),
    (5, "NOXIOUS_SEWERS", "Noxious Sewers", "alternative", True),
    (6, "FORGOTTEN_LIBRARY", "Forgotten Library", "main", True),
    (7, "SCORCHED_ARCHIVES", "Scorched Archives", "connector", False),
    (8, "WHISPERING_ROOMS", "Whispering Rooms", "alternative", True),
    (9, "GLOAMING_MINES", "Gloaming Mines", "main", True),
    (10, "LUMINOUS_DEPTHS", "Luminous Depths", "alternative", True),
    (11, "THE_CRADLE", "The Cradle", "main", True),
]
LABEL = {e: l for _, e, l, _, _ in FLOORS}
HOME = "Home Base"
START = "Overgrown Gatehouse"

# Bestiary id prefix -> floor (fg = Forgotten Library, bc = The Cradle).
PREFIX_FLOOR = {
    "og": "OVERGROWN_GATEHOUSE", "et": "ENTANGLED_THICKET", "mc": "MAGGOT_CAVES", "sc": "SUNKEN_COURTYARD",
    "id": "INFESTED_DUNGEON", "ns": "NOXIOUS_SEWERS", "fg": "FORGOTTEN_LIBRARY", "sa": "SCORCHED_ARCHIVES",
    "wr": "WHISPERING_ROOMS", "gm": "GLOAMING_MINES", "ld": "LUMINOUS_DEPTHS", "bc": "THE_CRADLE",
}
BOSS_FLOOR = {
    "boss_king_slime": "OVERGROWN_GATEHOUSE", "boss_sc_gardener": "SUNKEN_COURTYARD",
    "boss_doomshroom": "INFESTED_DUNGEON", "boss_fly_hive": "NOXIOUS_SEWERS",
    "boss_rabid_bestiary": "FORGOTTEN_LIBRARY", "boss_wr_cursed_masterpiece": "WHISPERING_ROOMS",
    "boss_elder_skeleton": "GLOAMING_MINES", "boss_crystal_prisom": "LUMINOUS_DEPTHS",
    # the Gatehouse's other boss (first live test 2026-12-26: killed on a fresh AP save, no Beast win needed)
    "boss_deranged_adventurer": "OVERGROWN_GATEHOUSE",
}
# Bestiary entries that can turn up on any floor (shops, chests, insight-upgrade spawns).
ANY_FLOOR_ENEMIES = {"enemy_chest_mimic", "enemy_corrupted_shopkeeper", "enemy_shopkeeper_corrupted_mask",
                     "enemy_slime_golden"}
SPECIAL_ENEMY_FLOOR = {"poi_arcane_rift": "FORGOTTEN_LIBRARY", "poi_clarence": "ENTANGLED_THICKET",
                       "poi_seance_ghost": "WHISPERING_ROOMS", "enemy_id_maggot_jockey": "INFESTED_DUNGEON",
                       # The Bog's three layouts (noxious_sewers/pois/ns_erthu_poi_the_bog*.room); The Bog always spawns
                       "enemy_poi_poison_sentry": "NOXIOUS_SEWERS",
                       # a few room layouts: Infested Dungeon (2), Forgotten Library (1), sealed rooms in GM/LD
                       "enemy_invincibility_tome": "INFESTED_DUNGEON"}
# Only in some room layouts, so a run may not have them (luck, like the aberrant enemies).
FEW_ROOMS_ENEMIES = {"enemy_invincibility_tome"}
# Where or how these spawn isn't known yet. They stay checks (the group kept them), but the world
# never puts anything important there, so a wrong guess can't block a seed.
# 2026-12-27: The Medium (The Seance, user), Noxious Sprig (The Bog), the Invincibility Tome (floor files) and the
# Deranged Adventurer (the Gatehouse's other boss, live test) were found; Healing Tome and Aberrant Glow Slime
# are removed (REMOVED).
UNCERTAIN = {
    "bestiary": set(),
    "quest": set(),
    # Volatile Heart (weight 0, no pool, an ethereal heart) is no longer uncertain: The Savant unlocks it and the
    # world asks for that quest's chain (rules.py RELIC_AFTER_QUEST; user, 2026-12-27).
    "relic": set(),
}
# Grinds that only get done with most of the relic pool unlocked: 500 relics taken in total, 30 in one run.
# Kept as checks (group decision) but never hold anything important.
GRIND = {"quest": {"they_belong_in_a_museum", "reliquary_carry"}}
# Checks that stay but never hold anything important (user, 2026-12-27, logic review), with the reason.
FILLER_ONLY = {
    ("quest", "untouchable_trek"): "needs The Anosmic (a Difficult no-damage quest) done first",
    ("quest", "dentist_delight"): "needs a golden food (very rare)",
    ("quest", "fine_dining"): "needs a golden dragonfruit (very rare)",
    ("quest", "itsy_bitsy"): "needs Dentist's Delight (a golden food) done first",
}
# Augment slots: only the Sword and Crossbow slots can hold anything important (user, 2026-12-27); the plugin
# never refuses a purchase, so crystals spent on Tome/Flail slots first can delay them.
FILLER_ONLY_WEAPONS = {"magicwand": "Tome & Wand slots come after the Sword and Crossbow slots",
                       "flailbomb": "Flail & Bomb slots come after the Sword and Crossbow slots"}
# "Buy at least 5 different augments" for one weapon: only 1-3 augments per weapon cost coins, the rest beast
# blood, which takes Beast fights (5 per win). Not checks (user, 2026-12-27: they need the Beast beaten).
# Seer-ious Work belongs to the Soul Delves, which are out (user, 2026-12-27).
# Healing Tome: only in Arena rooms in the floor files; Aberrant Glow Slime: in no floor file (user, 2026-12-27:
# take both out). Their Bestiary Entry items go with them.
REMOVED = {"quest": {"merciless_killer", "eldritch_mage", "holy_champion", "savage_soldier", "journals"},
           "bestiary": {"enemy_healing_tome", "enemy_bg_slime_rotten_abberrant"}}
# Ids given out before and no longer used: never hand them out again.
RETIRED_LOCATION_IDS = {
    7776009: "Talk: Hunter - Entangled Thicket", 7776010: "Talk: Hunter - Maggot Caves",
    7776011: "Talk: Hunter - Whispering Rooms",  # apworld 0.1.0
    7773017: "Quest: Eldritch Mage", 7773028: "Quest: Holy Champion", 7773034: "Quest: Merciless Killer",
    7773042: "Quest: Savage Soldier", 7773032: "Quest: Seer-ious Work",  # apworld 0.2.0
    7774019: "Bestiary: Aberrant Glow Slime", 7774037: "Bestiary: Healing Tome",  # apworld 0.2.0
    7779001: "Augment: Crossbow & Dagger - Viscous Coating",
    7779005: "Augment: Flail & Bomb - Viscous Coating",  # apworld 0.3.x, merged into one in 0.4.0
}
# Augments sold in several shops share one progress id, and the game counts one purchase for all of them
# (third live test 2026-12-27: buying Viscous Coating for Sword & Knife marked it bought in the Crossbow and
# Flail shops too). One location for all, keyed "any:<id>", keeping the id of the shop named here.
SHARED_AUGMENTS = {"viscous_coating": "blacksmith_swordknife_primary"}
RETIRED_ITEM_IDS = {
    7781019: "Bestiary Entry: Aberrant Glow Slime", 7781037: "Bestiary Entry: Healing Tome",  # apworld 0.2.0
}
# Creatures that only live in a point of interest that doesn't always spawn: as luck-based as their POI.
POI_ONLY_CREATURES = {"poi_arcane_rift", "poi_clarence"}

CRYSTAL_EVENT_NAMES = {
    "ChallengeChestCompleted": "Finish a Challenge Chest",
    "KilledMadMerchant": "Kill a Mad Merchant",
    "WonJackpot": "Win a Bandit Box Jackpot",
    "DestroyedGoldenPot": "Break a Golden Pot",
    "KilledChestMimic": "Kill a Mimic",
    "PitFriend": "Pit Friend",
    "RodentCache": "Rodent Cache",
    "DestroyedCrate": "Break a Crate",
    "DestroyedPot": "Break a Pot",
}

WEAPONS = [  # combo id, label, parts, save key stem
    ("swordknife", "Sword & Knife", 0, None),
    ("crossbowdagger", "Crossbow & Dagger", 3, "crossbow"),
    ("magicwand", "Tome & Wand", 4, "tome"),
    ("flailbomb", "Flail & Bomb", 6, "flail"),
]
WEAPON_LABEL = {w: l for w, l, _, _ in WEAPONS}
SLOTS_PER_WEAPON = 4

FOODS = ["APPLE", "POTATO", "STEAK", "DRAGONFRUIT", "YAM", "BEET", "PLUM", "PEAR", "ORANGE", "CHICKEN",
         "ACAI", "CHEESE"]  # ItemFood.FOOD_TYPE order

# Location id blocks (offset from LOCATION_BASE). Floors/bosses keep the plugin 0.1-0.3 scheme.
LOC_BLOCK = {"floor": 0, "boss": 0, "relic": 2000, "quest": 3000, "bestiary": 4000, "poi": 5000, "talk": 6000,
             "crystal": 7000, "weapon_part": 8000, "augment_slot": 8500, "augment": 9000, "insight_upgrade": 9500}
# Coin augment unlock items (user, 2026-12-27): buying one is its check, attaching it needs its item.
# Item id blocks (offset from ITEM_BASE). 101 (Key) and 1, 11-13 are retired: never reuse them.
ITEM_BLOCK = {"filler": 100, "trap": 110, "floor": 200, "heart": 300, "crystal": 301, "weapon_part": 310,
              "food": 400, "insight_upgrade": 500, "augment": 600, "bestiary_entry": 1000, "poi_entry": 1500,
              "relic": 10000}


def title_words(s: str) -> str:
    small = {"a", "an", "the", "of", "to", "in", "on", "and"}
    words = s.split()
    return " ".join(w if (i and w in small) else w[:1].upper() + w[1:] for i, w in enumerate(words))


def bestiary_name(raw: str) -> str:
    """'(Aberrant) Tome of Wizardry' -> 'Tome of Wizardry (Aberrant)'; no doubled tag."""
    m = re.match(r"^\((\w+)\)\s*(.*)$", raw)
    if not m:
        return raw
    tag, rest = m.groups()
    return rest if tag.lower() in rest.lower() else f"{rest} ({tag})"


def floor_of_bestiary(eid: str) -> str:
    if eid in BOSS_FLOOR:
        return BOSS_FLOOR[eid]
    if eid in SPECIAL_ENEMY_FLOOR:
        return SPECIAL_ENEMY_FLOOR[eid]
    if eid in ANY_FLOOR_ENEMIES:
        return "OVERGROWN_GATEHOUSE"
    parts = eid.split("_")
    for p in parts[1:3]:
        if p in PREFIX_FLOOR:
            return PREFIX_FLOOR[p]
    return "OVERGROWN_GATEHOUSE"


def refresh_game_facts() -> None:
    """Re-reads the insight upgrades and POI insight from the game files into data/ (when installed)."""
    shop = GAMEDATA / "progress_shops" / "acolyte"
    if not shop.exists():
        print("game files not found: using data/insight_upgrades.csv and data/poi_insight.csv as they are")
        return
    lang = {}
    for line in (GAMEDATA / "language" / "english.csv").read_text(encoding="utf-8-sig").splitlines():
        k, _, v = line.partition(";")
        lang[k] = v
    rows = []
    for f in sorted(shop.glob("*.lua")):
        text = f.read_text(encoding="utf-8-sig")
        price = int(re.search(r"progress\.price\s*=\s*(\d+)", text).group(1))
        pred = re.search(r'progress\.predecessor\s*=\s*"([^"]*)"', text)
        rows.append({"Upgrade ID": f.stem, "Name": lang.get(f"progress_{f.stem}_name", f.stem), "Price": price,
                     "After": pred.group(1) if pred else "", "Effect": lang.get(f"progress_{f.stem}_desc", "")})
    with open(DATA / "insight_upgrades.csv", "w", encoding="utf-8", newline="") as out:
        w = csv.DictWriter(out, fieldnames=list(rows[0]))
        w.writeheader()
        w.writerows(rows)
    pois = []
    for f in sorted((GAMEDATA / "world").glob("*/pois/*.lua")):
        m = re.search(r"poi\.insightOnFind\s*=\s*(\d+)", f.read_text(encoding="utf-8-sig"))
        if m:
            pois.append({"POI ID": f.stem, "Insight": int(m.group(1))})
    with open(DATA / "poi_insight.csv", "w", encoding="utf-8", newline="") as out:
        w = csv.DictWriter(out, fieldnames=["POI ID", "Insight"])
        w.writeheader()
        w.writerows(pois)


def load_existing(path: Path) -> dict:
    if not path.exists():
        return {}
    return {(e["category"], e["key"]): e["id"] for e in json.loads(path.read_text(encoding="utf-8"))}


class Ids:
    """Hands out ids per category: existing ones first, then the next free number in the block."""

    def __init__(self, base: int, blocks: dict, existing: dict):
        self.base, self.blocks, self.existing = base, blocks, existing
        self.used = set(existing.values())

    def get(self, category: str, key: str, fixed: int | None = None) -> int:
        if (category, key) in self.existing:
            return self.existing[(category, key)]
        if fixed is not None:
            i = fixed
        else:
            i = self.base + self.blocks[category]
            while i in self.used:
                i += 1
        if i in self.used:
            sys.exit(f"id clash: {category}:{key} -> {i}")
        self.used.add(i)
        self.existing[(category, key)] = i
        return i


def main() -> None:
    refresh_game_facts()
    upgrades = list(csv.DictReader(open(DATA / "insight_upgrades.csv", encoding="utf-8")))
    poi_insight = {r["POI ID"]: int(r["Insight"]) for r in csv.DictReader(open(DATA / "poi_insight.csv", encoding="utf-8"))}
    bestiary_file = DATA / "bestiary_insight.json"
    bestiary_insight = ({k: v["insight"] for k, v in json.loads(bestiary_file.read_text(encoding="utf-8")).items()}
                        if bestiary_file.exists() else {})
    rows = list(csv.DictReader(open(DATA / "beast_win_reviewed.csv", encoding="utf-8")))
    relics = {r["Relic ID"]: r for r in csv.DictReader(open(DATA / "relic_list.csv", encoding="utf-8"))}
    quests = {r["Quest ID"]: r for r in csv.DictReader(open(DATA / "quest_list.csv", encoding="utf-8"))}
    how_col = next(k for k in rows[0] if k.startswith("How it becomes available"))
    yes = [r for r in rows if r["In first pass"] == "Yes"]

    OUT.mkdir(parents=True, exist_ok=True)
    loc_ids = Ids(LOCATION_BASE, LOC_BLOCK, load_existing(OUT / "locations.json"))
    loc_ids.used |= set(RETIRED_LOCATION_IDS)
    item_ids = Ids(ITEM_BASE, ITEM_BLOCK, load_existing(OUT / "items.json"))
    item_ids.used |= set(RETIRED_ITEM_IDS)
    locations: list[dict] = []

    def add_loc(cat, key, name, region, fixed=None, **extra):
        if key in REMOVED.get(cat, ()):
            return
        extra.setdefault("filler_only", FILLER_ONLY.get((cat, key)))
        entry = {"id": loc_ids.get(cat, key, fixed), "name": name, "category": cat, "key": key, "region": region}
        entry.update({k: v for k, v in extra.items() if v})
        locations.append(entry)

    index = {e: i for i, e, _, _, _ in FLOORS}
    # Weapon rows in the game's own order (sword, crossbow, tome, flail), slots by number; the rest as in the
    # sheet. Only matters for ids given out for the first time.
    weapon_order = {w: n for n, (w, _, _, _) in enumerate(WEAPONS)}

    def row_order(r):
        m = re.match(r"(\w+?)_(?:slot_(\d)|parts)$", r["ID"])
        if r["Category"] in ("Augment slots", "Weapon parts") and m:
            return (r["Category"], weapon_order[m.group(1)], int(m.group(2) or 0))
        return (r["Category"], 0, 0)

    order = {id(r): n for n, r in enumerate(yes)}
    yes.sort(key=lambda r: (row_order(r)[0], row_order(r)[1:], order[id(r)]))
    for r in yes:
        cat, rid, name = r["Category"], r["ID"], r["Name"]
        if cat == "Floors":
            add_loc("floor", rid, f"Reach {LABEL[rid]}", LABEL[rid], fixed=LOCATION_BASE + index[rid] * 100)
        elif cat == "Bosses":
            add_loc("boss", rid, f"{LABEL[rid]} Boss", LABEL[rid], fixed=LOCATION_BASE + index[rid] * 100 + 1)
        elif cat == "Relics":
            add_loc("relic", rid, f"Relic: {relics[rid]['Name']}",
                    "Whispering Rooms" if rid == "scribes_monocle" else START, rare=True,
                    uncertain=rid in UNCERTAIN["relic"])
        elif cat == "Quests":
            diff = quests[rid]["Difficulty"]
            tier = "difficult" if diff == "Difficult" else "easy"  # mosquito_bite: needs no win (user)
            add_loc("quest", rid, f"Quest: {name}", HOME, tier=tier, uncertain=rid in UNCERTAIN["quest"],
                    grind=rid in GRIND["quest"])
        elif cat == "Bestiary":
            add_loc("bestiary", rid, f"Bestiary: {bestiary_name(name)}", LABEL[floor_of_bestiary(rid)],
                    # Mimics are common (user, 2026-12-27); the Golden Slime is luck even with its upgrade.
                    # The Medium is "(Special)" but lives in The Seance, which always spawns (user, 2026-12-27).
                    rare=(rid.startswith("abberrant") or "(Special)" in name or "(Aberrant)" in name
                          or rid == "enemy_slime_golden" or rid in POI_ONLY_CREATURES or rid in FEW_ROOMS_ENEMIES)
                    and rid != "poi_seance_ghost",
                    uncertain=rid in UNCERTAIN["bestiary"])
        elif cat == "POIs":
            floor_label = r[how_col].split(";")[0].strip()
            chance = float(re.search(r"spawn chance ([0-9]+(?:\.[0-9]+)?)", r[how_col]).group(1))
            add_loc("poi", rid, f"POI: {name}", floor_label, rare=chance < 1.0)
        elif cat == "NPC talks":
            npc, event = rid.split(":")
            if npc == "hunter":
                # Out for now (user, 2026-12-26, live test): HunterTrail.Visits went up for Maggot Caves right
                # after the Gatehouse boss, with no talk, so the check fired by itself. Needs a real talk hook.
                continue
            npc_label, what = (s.strip() for s in name.split(":", 1))
            add_loc("talk", rid, f"Talk: {npc_label} - {title_words(what)}", HOME)
        elif cat == "Augment crystals":
            if rid in CRYSTAL_EVENT_NAMES:
                add_loc("crystal", rid, f"Crystal: {CRYSTAL_EVENT_NAMES[rid]}", START, rare=True)
            else:
                m = re.match(r"([A-Za-z]+?)(\d)$", rid)
                floor_enum = re.sub(r"(?<!^)(?=[A-Z])", "_", m.group(1)).upper()
                add_loc("crystal", rid, f"Crystal: {LABEL[floor_enum]} {m.group(2)}", LABEL[floor_enum], rare=True)
        elif cat == "Augment slots":
            w, n = re.match(r"(\w+)_slot_(\d)", rid).groups()
            add_loc("augment_slot", f"{w}:{n}", f"Augment Slot: {WEAPON_LABEL[w]} {n}", HOME,
                    filler_only=FILLER_ONLY_WEAPONS.get(w))
        elif cat == "Augments":
            shop, aug = rid.split(":")
            w = shop.split("_")[1]
            aug_name = name.split(":", 1)[1].strip()
            if aug in SHARED_AUGMENTS:
                shops = sorted({x["ID"].split(":")[0].split("_")[1] for x in yes
                                if x["Category"] == "Augments" and x["ID"].endswith(":" + aug)})
                if shop != SHARED_AUGMENTS[aug]:
                    continue
                fixed = loc_ids.existing.pop(("augment", rid), None)  # first build after the merge: keep its id
                if fixed is not None:
                    loc_ids.used.discard(fixed)
                add_loc("augment", f"any:{aug}", f"Augment: {aug_name}", HOME, fixed=fixed, shops=shops)
                continue
            add_loc("augment", rid, f"Augment: {WEAPON_LABEL[w]} - {aug_name}", HOME,
                    filler_only=FILLER_ONLY_WEAPONS.get(w))  # an augment sits in a slot of its weapon
        elif cat == "Weapon parts":
            m = re.match(r"(\w+)_parts$", rid)
            if not m:
                continue
            w = m.group(1)
            parts = next(p for c, _, p, _ in WEAPONS if c == w)
            for n in range(1, parts + 1):
                add_loc("weapon_part", f"{w}:{n}", f"Weapon Part: {WEAPON_LABEL[w]} {n}", START)
        else:
            sys.exit(f"unhandled first-pass row: {cat} {rid}")

    # The Acolyte's insight board (user, 2026-12-26): buying an upgrade is a check, at its normal price, once
    # the upgrade before it in its chain was bought. Not in the sheet: read from the game files.
    for u in upgrades:
        add_loc("insight_upgrade", u["Upgrade ID"], f"Insight Board: {u['Name']}", HOME, after=u["After"],
                price=int(u["Price"]))

    names = [e["name"] for e in locations]
    dupes = {n for n in names if names.count(n) > 1}
    if dupes:
        sys.exit(f"duplicate location names: {sorted(dupes)}")
    locations.sort(key=lambda e: e["id"])

    # ---------- items ----------
    items: list[dict] = []

    def add_item(cat, key, name, cls, count=1, fixed=None, **extra):
        items.append({"id": item_ids.get(cat, key, fixed), "name": name, "category": cat, "key": key,
                      "classification": cls, "count": count, **extra})

    for i, e, label, kind, _ in FLOORS:
        if e == "OVERGROWN_GATEHOUSE":
            continue
        add_item("floor", e, f"{label} {'Connector' if kind == 'connector' else 'Floor'}", "progression",
                 fixed=ITEM_BASE + 200 + i)
    add_item("heart", "heart_container", "Heart Container", "progression", count=5, fixed=ITEM_BASE + 300)
    crystal_checks = sum(1 for e in locations if e["category"] == "crystal")
    add_item("crystal", "augment_crystal", "Augment Crystal", "progression", count=crystal_checks,
             fixed=ITEM_BASE + 301)
    for n, (w, label, parts, _) in enumerate(w for w in WEAPONS if w[2]):
        add_item("weapon_part", w, f"{label} Part", "progression", count=parts, fixed=ITEM_BASE + 310 + n)
    for n, f in enumerate(FOODS):
        add_item("food", f, f.capitalize() if f != "ACAI" else "Acai", "useful", fixed=ITEM_BASE + 400 + n)
    first_pass_relics = sorted(e["key"] for e in locations if e["category"] == "relic")
    for rid in first_pass_relics:
        cls = "useful" if relics[rid]["Category"] == "Important" else "filler"
        add_item("relic", rid, relics[rid]["Name"], cls)
        items[-1]["tier"] = int(relics[rid]["Tier"])
        pools = relics[rid]["Where it can appear (game pools)"]
        items[-1]["pools"] = [x.strip() for x in pools.split(",") if x.strip()]
    add_item("filler", "coins", "10 Coins", "filler", count=0, fixed=ITEM_BASE + 100)
    add_item("filler", "heal", "Heal", "filler", count=0, fixed=ITEM_BASE + 102)
    add_item("filler", "insight", "10 Insight", "filler", count=0, fixed=ITEM_BASE + 103, insight=10)
    add_item("filler", "insight25", "25 Insight", "filler", count=0, fixed=ITEM_BASE + 104, insight=25)
    # Coins for the home base donation glasses (anvil repair, coin augments): the plugin adds them at home base.
    # How many is a YAML option (user, 2026-12-27: "We FOR SURE need to inject +20 home base coins"; named
    # "20 Coin Donation").
    add_item("filler", "coin_donation", "20 Coin Donation", "filler", count=0, fixed=ITEM_BASE + 105)
    # Insight only ever comes from items (user, 2026-12-26): doing a bestiary or POI check in game pays none,
    # receiving its entry pays the game's own amount. Bestiary amounts live in the game's enemy registry (not
    # in the game files): null until read in game (the plugin logs them to scout\bestiary_insight.json).
    for u in upgrades:
        add_item("insight_upgrade", u["Upgrade ID"], f"Insight Upgrade: {u['Name']}", "useful")
    # One unlock item per coin augment (user, 2026-12-27): the augment can be attached once it arrives.
    for e in locations:
        if e["category"] == "augment":
            aug = e["key"].split(":")[1]
            add_item("augment", aug, "Augment Unlock: " + e["name"].split(" - ")[-1].split(": ", 1)[-1], "useful")
    for e in locations:
        if e["category"] == "bestiary":
            add_item("bestiary_entry", e["key"], "Bestiary Entry: " + e["name"].split(": ", 1)[1], "filler",
                     insight=bestiary_insight.get(e["key"]))
        elif e["category"] == "poi":
            add_item("poi_entry", e["key"], "POI Entry: " + e["name"].split(": ", 1)[1], "filler",
                     insight=poi_insight[e["key"]])
    add_item("trap", "damage", "Damage Trap", "trap", count=0, fixed=ITEM_BASE + 110)
    add_item("trap", "slow", "Slow Trap", "trap", count=0, fixed=ITEM_BASE + 111)

    inames = [e["name"] for e in items]
    dupes = {n for n in inames if inames.count(n) > 1}
    if dupes:
        sys.exit(f"duplicate item names: {sorted(dupes)}")
    items.sort(key=lambda e: e["id"])

    def dump(path, data):
        text = "[\n" + ",\n".join("  " + json.dumps(e, ensure_ascii=False) for e in data) + "\n]\n"
        path.write_text(text, encoding="utf-8")

    dump(OUT / "locations.json", locations)
    dump(OUT / "items.json", items)

    # Quest board order: a quest only shows up once all its predecessors are done (achievement.predecessors in
    # gamedata/achievements/*.lua, the "Appears after" column), so its logic includes theirs. Every quest is
    # listed, also the ones that aren't checks, because they can still sit in a check's chain.
    by_name = {q["Name"].lower(): qid for qid, q in quests.items()}
    chain = []
    for qid, q in quests.items():
        after = []
        for a in (x.strip() for x in q["Appears after"].split(";")):
            if a:
                after.append(a if a in quests else by_name[a.lower()])
        chain.append({"key": qid, "mode": q["Mode"], "after": after})
    dump(OUT / "quests.json", chain)

    from collections import Counter
    print("locations:", len(locations), dict(Counter(e["category"] for e in locations)))
    print("  rare:", sum(1 for e in locations if e.get("rare")), " uncertain:",
          sum(1 for e in locations if e.get("uncertain")))
    print("items (kinds):", len(items), " placed copies:", sum(e["count"] for e in items))


if __name__ == "__main__":
    main()
