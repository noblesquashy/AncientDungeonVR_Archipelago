"""First-pass list: which candidate checks/items are available before the first Beast win.

    py tools/beast_availability.py      # writes data/beast_availability.csv

User scope (2026-12-26): the only goal is beating The Beast once, so anything that needs a Beast win
first is out. This builds one row per candidate (floors, bosses, relics, quests, bestiary, POIs, NPC
talks, crystals, augment slots, augments, weapon parts, food, gold keys) with a pre-filled guess,
"Prior to Beast win" or "After Beast win", and the reason, for the group to check in the shared sheet
(tab "Beast Win").

Rules (from the game's own files; reasons are written into each row):
- Quests: After if the quest script completes on a won run (onRunComplete), counts wins (TotalWins),
  needs Hard Mode or New Game+, or is the Hunter's trail (it ends after a won run and unlocks NG+);
  also After if any predecessor quest is After. "What lies below" (mosquito_bite) completes on first
  entering The Cradle, before the fight, so quests that only need it are still Prior.
- Relics: After if the quest that unlocks them is After; otherwise Prior.
- Everything else: by hand below, with a confidence of Sure or Unsure.
Inputs: data/game_catalog.json, data/relic_list.csv, data/quest_list.csv and the game's gamedata.
"""
import csv
import json
import re
from pathlib import Path

from advr_common import GAME

ROOT = Path(__file__).resolve().parent.parent
DATA = ROOT / "data"
GAMEDATA = GAME / "Ancient_Dungeon_Data" / "StreamingAssets" / "gamedata"
PRIOR, AFTER = "Prior to Beast win", "After Beast win"
FIRST_PASS = {"Floors", "Bosses", "Relics", "Quests", "Bestiary", "POIs", "NPC talks", "Augment crystals",
              "Augment slots", "Augments", "Weapon parts", "Food", "Other"}

rows = []


def add(cat, id_, name, guess, sure, how, first_pass=None):
    fp = first_pass if first_pass is not None else ("Yes" if cat in FIRST_PASS else "No")
    rows.append({"Category": cat, "ID": id_, "Name": name, "Beast win": guess,
                 "Confidence": "Sure" if sure else "Unsure", "In first pass": fp,
                 "How it becomes available (Claude's first pass)": how, "Notes / discussion": ""})


cat = json.loads((DATA / "game_catalog.json").read_text(encoding="utf-8"))
quest_rows = {r["Quest ID"]: r for r in csv.DictReader(open(DATA / "quest_list.csv", encoding="utf-8-sig"))}
quest_by_name = {r["Name"].strip().lower(): qid for qid, r in quest_rows.items()}

# ---------- floors and bosses ----------
FLOORS = [("OVERGROWN_GATEHOUSE", "Overgrown Gatehouse", "start floor", True),
          ("ENTANGLED_THICKET", "Entangled Thicket", "connector", False),
          ("MAGGOT_CAVES", "Maggot Caves", "connector", False),
          ("SUNKEN_COURTYARD", "Sunken Courtyard", "alternative floor", True),
          ("INFESTED_DUNGEON", "Infested Dungeon", "main floor", True),
          ("NOXIOUS_SEWERS", "Noxious Sewers", "alternative floor", True),
          ("FORGOTTEN_LIBRARY", "Forgotten Library", "main floor", True),
          ("SCORCHED_ARCHIVES", "Scorched Archives", "connector (vanilla: two gold keys open its gate)", False),
          ("WHISPERING_ROOMS", "Whispering Rooms", "alternative floor", True),
          ("GLOAMING_MINES", "Gloaming Mines", "main floor", True),
          ("LUMINOUS_DEPTHS", "Luminous Depths", "alternative floor", True),
          ("THE_CRADLE", "The Cradle", "final floor", True)]
for fid, label, kind, boss in FLOORS:
    if fid != "OVERGROWN_GATEHOUSE":
        add("Floors", fid, f"Reach {label}", PRIOR, True, f"{kind.capitalize()}; reached during a normal run.")
    if boss and fid != "THE_CRADLE":
        add("Bosses", fid, f"{label} Boss", PRIOR, True, "Floor boss, met on every run that reaches the floor.")
add("Bosses", "THE_CRADLE", "The Cradle Boss (The Beast)", AFTER, True,
    "Killing The Beast IS the goal, so it is not a separate check.", "No (goal)")

# ---------- quests ----------
def quest_lua(qid):
    p = GAMEDATA / "achievements" / f"{qid}.lua"
    if not p.exists(): return ""
    # without comments: a TOOLTIP like "This unlocks Hard Mode" is not a requirement
    return "\n".join(l for l in p.read_text(encoding="utf-8", errors="replace").splitlines() if not l.strip().startswith("--"))


quests = {q["id"]: q for q in cat["quests"]}
direct = {}
for qid in quests:
    lua = quest_lua(qid)
    why = []
    if "onRunComplete" in lua: why.append("completes on a won run (onRunComplete)")
    if "TotalWins" in lua: why.append("counts Beast wins")
    if re.search(r"hard ?mode", lua, re.I): why.append("needs Hard Mode (unlocked by wins)")
    if re.search(r"newGamePlus|ngplus", lua, re.I): why.append("needs New Game+")
    if "HunterTrail" in lua: why.append("the Hunter's trail ends after a won run and unlocks New Game+")
    direct[qid] = why

after_reason = {}


def quest_after(qid, seen=()):
    if qid in after_reason: return after_reason[qid]
    if qid in seen or qid not in quests: return None
    r = "; ".join(direct.get(qid, [])) or None
    if not r:  # quests it checks for completion (e.g. The Door counts four Beast-win quests)
        for ref in re.findall(r"achievements\.([A-Z_]+)\)\.IsCompleted", quest_lua(qid)):
            rid = ref.lower()
            if rid != qid and quest_after(rid, seen + (qid,)):
                r = f"needs {quests[rid]['name'] if rid in quests else rid} completed, which is After"
                break
    if not r:
        for p in quests[qid].get("predecessors", []):
            pid = p.lower()
            if quest_after(pid, seen + (qid,)):
                r = f"only appears after {quests[pid]['name'] if pid in quests else pid}, which is After"
                break
    after_reason[qid] = r
    return r


def needs_cradle(qid, seen=()):
    if qid in seen or qid not in quests: return False
    preds = [p.lower() for p in quests[qid].get("predecessors", [])]
    return "mosquito_bite" in preds or any(needs_cradle(p, seen + (qid,)) for p in preds)


for qid, q in sorted(quests.items()):
    sheet = quest_rows.get(qid, {})
    mode, diff = sheet.get("Mode", ""), sheet.get("Difficulty", "")
    a = quest_after(qid)
    how = a[0].upper() + a[1:] + "." if a else ("Can be done before a win" + (" (appears after first entering The Cradle)." if needs_cradle(qid) else "."))
    if qid == "mosquito_bite":
        how = "Completes on first entering The Cradle, before the Beast fight (same moment as Reach The Cradle)."
    # The Quests tab's Difficulty is a tier (Easy / Difficult); needing a win is a separate question
    # (user, 2026-12-26): a Difficult quest can also need a win, and then it is out for now.
    if qid == "mosquito_bite":
        how += " Confirmed by the user (2026-12-26): no win needed, although the Quests tab lists it as after beating the game."
    elif a and diff in ("Easy", "Difficult"):
        how += f" Quests tab tier: {diff}; it also needs a win, so it is out for now (confirmed by the user, 2026-12-26)."
    fp = "Yes" if mode == "Dungeon Mode" else ("No (" + (mode or "not sorted") + ")")
    add("Quests", qid, q["name"], AFTER if a else PRIOR, True, how, fp)

# ---------- relics ----------
for r in csv.DictReader(open(DATA / "relic_list.csv", encoding="utf-8-sig")):
    pools = r["Where it can appear (game pools)"]
    uq = r["Unlocked by quest (vanilla)"].strip()
    if "ARENA" in pools or r["Category"] == "Horde-Only":
        add("Relics", r["Relic ID"], r["Name"], PRIOR, True, "Horde mode curse (arena only).", "No (Horde)")
        continue
    if uq:
        qid = quest_by_name.get(uq.lower())
        a = quest_after(qid) if qid else None
        if a:
            add("Relics", r["Relic ID"], r["Name"], AFTER, True, f"Unlocked by quest {uq}: {a}.")
        else:
            mode = quest_rows.get(qid, {}).get("Mode", "") if qid else ""
            extra = f" That quest is {mode}, not in the first pass: the relic only shows up if AP adds it to the pool." if mode and mode != "Dungeon Mode" else ""
            add("Relics", r["Relic ID"], r["Name"], PRIOR, qid is not None and not extra,
                (f"Unlocked by quest {uq}, which can be done before a win." + extra) if qid else f"Unlocked by {uq} (quest not matched).")
    else:
        add("Relics", r["Relic ID"], r["Name"], PRIOR, True, f"In the base relic pool ({pools or 'no pool listed'}).")

# ---------- bestiary ----------
FLOOR_PREFIX = {"og": "Overgrown Gatehouse", "et": "Entangled Thicket", "id": "Infested Dungeon", "mc": "Maggot Caves",
                "sc": "Sunken Courtyard", "ns": "Noxious Sewers", "fg": "Forgotten Library", "wr": "Whispering Rooms",
                "sa": "Scorched Archives", "gm": "Gloaming Mines", "ld": "Luminous Depths", "bc": "The Cradle (Beast fight)"}
SPECIAL = {
    "boss_the_beast_stage3": (AFTER, True, "Killing The Beast is the goal itself.", "No (goal)"),
    "achievement_the": (PRIOR, False, "Odd entry (looks like The Bestiary quest page, not an enemy): check in game.", None),
    "enemy_slime_golden": (PRIOR, True, "Needs the insight upgrade Shiney Slimey (bought with insight, before a win).", None),
    "enemy_chest_mimic": (PRIOR, True, "Mimic chest, can appear on any run.", None),
    "enemy_corrupted_shopkeeper": (PRIOR, True, "Mad Merchant, appears when a shop is attacked.", None),
    "enemy_shopkeeper_corrupted_mask": (PRIOR, True, "Mad Merchant fight.", None),
    "enemy_challenge_ghost": (PRIOR, False, "Restless Soul: challenge/ghost rooms; may belong to Soul Delve (check).", None),
    "enemy_healing_tome": (PRIOR, False, "Unknown where it spawns (maybe Forgotten Library or a challenge): check.", None),
    "enemy_invincibility_tome": (PRIOR, False, "Unknown where it spawns (maybe Forgotten Library or a challenge): check.", None),
    "enemy_bg_slime_rotten_abberrant": (PRIOR, False, "Aberrant Glow Slime; floor unknown (bg = ?): check.", None),
    "enemy_poi_poison_sentry": (PRIOR, True, "Noxious Sprig, in a POI (needs the POI insight upgrades, before a win).", None),
    "poi_arcane_rift": (PRIOR, True, "In the Arcane Rift POI (Forgotten Library).", None),
    "poi_clarence": (PRIOR, True, "In Clarence's Lair POI (Entangled Thicket).", None),
    "poi_seance_ghost": (PRIOR, False, "The Medium: a POI/special event; which one is unknown: check.", None),
    "enemy_id_maggot_jockey": (PRIOR, False, "Special Infested Dungeon enemy; how it spawns is unknown: check.", None),
}
for b in cat["bestiary"]:
    bid, name = b["id"], b["name"]
    if bid in SPECIAL:
        g, s, how, fp = SPECIAL[bid]
        add("Bestiary", bid, name, g, s, how, fp)
        continue
    m = re.match(r"(?:abberrant|enemy|boss)_([a-z]{2})_", bid)
    floor = FLOOR_PREFIX.get(m.group(1)) if m else None
    if bid.startswith("boss_"):
        add("Bestiary", bid, name, PRIOR, True, "Floor boss (killed for the boss check anyway).")
    elif b.get("aberrant") or "abberrant" in bid:
        add("Bestiary", bid, name, PRIOR, False,
            f"Aberrant variant{' (' + floor + ')' if floor else ''}: rare in normal runs, more common in Hard Mode/NG+ (check that it appears before a win).")
    elif floor:
        add("Bestiary", bid, name, PRIOR, True, f"Regular enemy of {floor}.")
    else:
        add("Bestiary", bid, name, PRIOR, False, "Floor not known from its id: check.")

# ---------- POIs ----------
for p in cat["pois"]:
    add("POIs", p["id"], p["name"], PRIOR, True,
        f"{p['floor'].replace('_', ' ').title()}; POIs need the insight upgrade A Point of Interest (before a win); spawn chance {p['probability']}.")

# ---------- NPC talks (arrowed home-base story beats, plus the Hunter) ----------
TALKS = [
    ("acolyte:introduction", "Acolyte: introduction", PRIOR, True, "First talk at the start of the home base."),
    ("acolyte:insightshop", "Acolyte: insight shop", PRIOR, True, "Opens the insight shop; early."),
    ("acolyte:hardmode", "Acolyte: hard mode", AFTER, True, "Unlocks Hard Mode, which comes from Beast wins (seen after a win, 2026-12-26)."),
    ("acolyte:arena", "Acolyte: arena", PRIOR, False, "Unlocks Arena (Horde) mode; the quest The Bestiary unlocks the arena and can be done before a win. Horde is not in the first pass.", "No (Horde)"),
    ("blacksmith:anvilunlock", "Blacksmith: anvil repair", PRIOR, True, "Repair the anvil for 90 coins (also the quest The Blacksmith's Anvil)."),
    ("blacksmith:introduction", "Blacksmith: introduction", PRIOR, True, "First talk with the Blacksmith."),
    ("blacksmith:weaponpart", "Blacksmith: weapon parts", PRIOR, True, "After the first weapon part is found."),
    ("blacksmith:crossbow", "Blacksmith: crossbow", PRIOR, True, "After all Crossbow & Dagger parts are found."),
    ("blacksmith:tome", "Blacksmith: tome", PRIOR, True, "After all Tome & Wand parts are found."),
    ("blacksmith:flail", "Blacksmith: flail", PRIOR, True, "After all Flail & Bomb parts are found."),
    ("blacksmith:augmentcrystals", "Blacksmith: augment crystals", PRIOR, True, "After the first augment crystal is found."),
    ("blacksmith:augmentshop", "Blacksmith: augment shop", PRIOR, False, "Opens the beast-blood augment shop; seen after a win (2026-12-26), but may only need beast blood (also earned by damaging The Beast and dying): check."),
    ("blacksmith:accessories", "Blacksmith: accessories", PRIOR, False, "Opens the accessory (gem) shop; trigger unknown, likely beast blood like the augment shop: check."),
    ("seer:seer_intro", "Seer: introduction", PRIOR, False, "The Seer gives crystal hints and Soul Delves; when the Seer arrives is unknown: check."),
    ("hunter:entangled_thicket", "Hunter: Entangled Thicket", PRIOR, False, "Part of the Hunter's trail (appears after first entering The Cradle?): check."),
    ("hunter:maggot_caves", "Hunter: Maggot Caves", PRIOR, False, "Part of the Hunter's trail: check."),
    ("hunter:whispering_rooms", "Hunter: Whispering Rooms", PRIOR, False, "Part of the Hunter's trail: check."),
    ("hunter:scorched_archives", "Hunter: Scorched Archives gate", PRIOR, True, "Waits at the Scorched Archives gate and uses the gold keys (seen 2026-12-26)."),
    ("hunter:won_run", "Hunter: after the won run", AFTER, True, "Met at the end of a won run (2026-12-26)."),
]
for t in TALKS:
    add("NPC talks", t[0], t[1], t[2], t[3], t[4], t[5] if len(t) > 5 else None)

# ---------- augment crystals ----------
CRYSTAL_EVENTS = {"ChallengeChestCompleted": "Finish a challenge chest", "KilledMadMerchant": "Kill a Mad Merchant",
                  "WonJackpot": "Win a Bandit Box jackpot (needs Jackpot Junction)", "DestroyedGoldenPot": "Break a golden pot (needs Precious Pottery)",
                  "KilledChestMimic": "Kill a mimic", "PitFriend": "Pit friend event", "RodentCache": "Rodent cache event",
                  "DestroyedCrate": "Break a crate", "DestroyedPot": "Break a pot"}
FLOOR_CRYSTALS = ["OvergrownGatehouse", "InfestedDungeon", "NoxiousSewers", "ForgottenLibrary", "LuminousDepths",
                  "GloamingMines", "SunkenCourtyard", "WhisperingRooms"]
for f in FLOOR_CRYSTALS:
    for n in (1, 2):
        add("Augment crystals", f"{f}{n}", f"{re.sub(r'(?<!^)([A-Z])', r' \1', f)} crystal {n}", PRIOR, True,
            "Floor crystal, can spawn on a normal run (random; the user found them rare).")
for cid, how in CRYSTAL_EVENTS.items():
    add("Augment crystals", cid, how, PRIOR, cid in ("ChallengeChestCompleted", "KilledMadMerchant", "KilledChestMimic"),
        how + "; one-time crystal." + ("" if cid in ("ChallengeChestCompleted",) else " Not seen yet."))
for d in ["Alchemist", "Ascetic", "Beserker", "Biologist", "Cartographer", "Gambler", "Hunter", "Pentitent"]:
    add("Augment crystals", f"{d}Delve", f"{d} Delve crystal", PRIOR, False, "Soul Delve reward (section disabled).", "No (Soul Delve)")
for n in ("One", "Two", "Three"):
    add("Augment crystals", f"NewGamePlus{n}", f"New Game+ {n} crystal", AFTER, True, "New Game+ needs a win (the Hunter's trail).")
add("Augment crystals", "ArenaVeteran", "Arena Veteran crystal", PRIOR, False, "Horde mode reward.", "No (Horde)")

# ---------- augment slots and augments ----------
WEAPONS = {"swordknife": "Sword & Knife", "crossbowdagger": "Crossbow & Dagger", "flailbomb": "Flail & Bomb", "magicwand": "Tome & Wand"}
for w, wn in WEAPONS.items():
    for n in (1, 2, 3):
        add("Augment slots", f"{w}_slot_{n}", f"{wn} augment slot {n}", PRIOR, n == 1 or w == "swordknife",
            "Forged with augment crystals at the anvil; 3 slots per weapon seen in the save (Sword & Knife)."
            + ("" if w == "swordknife" else " Needs that weapon assembled first."))
for p in cat["progress"]:
    if not p["shop"].startswith("blacksmith_"): continue
    cur = "beast blood" if "beastblood" in json.dumps(p.get("extra", {})) else "coins"
    wkey = p["shop"].split("_")[1]
    wn = WEAPONS.get(wkey, "Accessories" if wkey == "accessories" else wkey)
    if cur == "coins":
        add("Augments", f"{p['shop']}:{p['id']}", f"{wn}: {p['name']}", PRIOR, True, f"Bought at the anvil for {p['price']} coins.")
    else:
        add("Augments", f"{p['shop']}:{p['id']}", f"{wn}: {p['name']}", PRIOR, False,
            f"Costs {p['price']} beast blood. Beast blood is earned from damage to The Beast, also on a death (game-over screen 'Beast Damage'), so possible before a win but slow; the shop's opening talk was only seen after a win.")

# ---------- weapon parts ----------
PART_HOW = {"crossbowdagger": "Crossbow found in a POI (crossbow_in_poi).", "magicwand": "Tome parts found in scrying glasses (seen on Noxious Sewers and Whispering Rooms).",
            "flailbomb": "Flail found in a POI (flail_in_poi, Luminous Depths seen)."}
for w, wn in WEAPONS.items():
    if w == "swordknife": continue
    add("Weapon parts", f"{w}_parts", f"{wn}: each part (count to confirm)", PRIOR, True, PART_HOW[w])
    add("Weapon parts", f"{w}_assembled", f"{wn}: weapon assembled", PRIOR, True, "Built by the Blacksmith once all parts are in (quest A ... Breached/Sundered/Forsworn).")

# ---------- food ----------
FOOD = ["APPLE", "POTATO", "STEAK", "DRAGONFRUIT", "YAM", "BEET", "PLUM", "PEAR", "ORANGE", "CHICKEN", "ACAI", "CHEESE"]
for f in FOOD:
    how = ("Seen in normal runs (2026-12-26)." if f in ("APPLE", "POTATO", "PEAR", "YAM", "BEET") else
           "Dragonfruit needs Exotic Delicacies (insight upgrade, before a win)." if f == "DRAGONFRUIT" else
           "Maybe needs Exotic Delicacies or Gourmet Selections (insight upgrades, before a win): check.")
    add("Food", f.lower(), f.title(), PRIOR, f in ("APPLE", "POTATO", "PEAR", "YAM", "BEET", "DRAGONFRUIT"),
        how + " AP item: unlock to grab/eat it (ghost until then); check type still open.")

# ---------- other ----------
add("Other", "gold_key_noxious_sewers", "Gold key (Noxious Sewers)", PRIOR, True, "Opens one lock of the Scorched Archives gate.")
add("Other", "gold_key_sunken_courtyard", "Gold key (Sunken Courtyard)", PRIOR, True, "Opens the other lock of the Scorched Archives gate.")

out = DATA / "beast_availability.csv"
with open(out, "w", newline="", encoding="utf-8") as fh:
    w = csv.DictWriter(fh, fieldnames=list(rows[0]))
    w.writeheader()
    w.writerows(rows)
from collections import Counter
print(f"wrote {out}: {len(rows)} rows")
print(Counter((r["Category"], r["Beast win"]) for r in rows))
print("unsure:", sum(r["Confidence"] == "Unsure" for r in rows))
