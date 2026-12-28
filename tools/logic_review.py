"""Logic review tables for the group's Google Sheet ("Logic" tabs), generated from the apworld itself.

    py tools/logic_review.py --ap <Archipelago source folder> --out <folder> [--seeds 20] [--first-seed 1000]

Writes <out>/logic_review.json: one table per tab (rows of cell values, header first), plus run details.
- Rule texts come from the rules the generator uses (apworld logic.py: every rule carries its text). They are
  read from a world with both quest options on, so every quest shows its rule; other options are defaults.
- Regions: each region's minimal item sets, worked out from the route map (regions.EXITS, unlock items,
  hearts needed).
- Samples: --seeds generations with default options, filled like Generate.py does for one player (no
  plando, no progression balancing with one player). For each location: the sphere it was reached in
  (BaseClasses.MultiWorld.get_spheres) and whether it held a progression item.
Needs Archipelago's source checkout with its requirements (as for tools/build_apworld.py), with the apworld
linked into its worlds folder.
"""
from __future__ import annotations

import argparse
import json
import os
import subprocess
import sys
from argparse import Namespace
from datetime import datetime
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
GAME = "Ancient Dungeon VR"
ITEM_KINDS = {"floor": "Floor unlocks", "heart": "Heart Container", "crystal": "Augment Crystal",
              "weapon_part": "Weapon parts", "food": "Food", "relic": "Relics", "filler": "Filler",
              "insight_upgrade": "Insight upgrades", "bestiary_entry": "Bestiary entries",
              "poi_entry": "POI entries", "trap": "Traps", "augment": "Augment unlocks"}


def class_label(cls) -> str:
    """An ItemClassification as the sheet shows it: "filler", "progression (skip balancing)" and so on (str() of
    the flag gives a bare number on Python 3.11+)."""
    v = int(cls)
    base = "progression" if v & 1 else "useful" if v & 2 else "trap" if v & 4 else "filler"
    extra = [name for bit, name in ((2, "useful"), (4, "trap"), (8, "skip balancing"), (16, "deprioritized"))
             if v & bit and name != base]
    return base + (f" ({', '.join(extra)})" if extra else "")


def make_world(options: dict, seed: int):
    from BaseClasses import CollectionState, MultiWorld
    from worlds import AutoWorld
    from worlds.AutoWorld import call_all

    mw = MultiWorld(1)
    mw.game[1] = GAME
    mw.player_name = {1: "Reviewer"}
    mw.set_seed(seed)
    args = Namespace()
    for name, option in AutoWorld.AutoWorldRegister.world_types[GAME].options_dataclass.type_hints.items():
        setattr(args, name, {1: option.from_any(options.get(name, option.default))})
    mw.set_options(args)
    mw.state = CollectionState(mw)
    for step in ("generate_early", "create_regions", "create_items", "set_rules", "connect_entrances",
                 "generate_basic", "pre_fill"):
        call_all(mw, step)
    return mw


def region_access() -> dict[str, list[dict[str, int]]]:
    """Minimal item sets (item -> count) that reach each region, from the route map."""
    from worlds.ancient_dungeon_vr import regions
    from worlds.ancient_dungeon_vr.items import HEART_CONTAINER

    incoming: dict[str, list[str]] = {}
    for source, targets in regions.EXITS.items():
        for t in targets:
            incoming.setdefault(t, []).append(source)

    def merge(a: dict, b: dict) -> dict:
        out = dict(a)
        for k, v in b.items():
            out[k] = max(out.get(k, 0), v)
        return out

    def minimal(sets: list[dict]) -> list[dict]:
        keep = []
        for s in sorted(sets, key=lambda d: (len(d), sorted(d.items()))):
            if not any(all(s.get(k, 0) >= v for k, v in k_.items()) for k_ in keep):
                keep.append(s)
        return keep

    access = {regions.HOME_BASE: [{}], regions.START_FLOOR: [{}]}
    hearts = {f: regions.HEARTS_NEEDED.get(f, 0) for f in regions.FLOORS}  # default options: 5 hearts
    order = list(regions.FLOORS)  # EXITS only point deeper, FLOORS lists the start floor first
    for _ in range(len(order)):  # settle (the graph is acyclic; a few passes are enough)
        for floor in order:
            if floor == regions.START_FLOOR:
                continue
            need = {regions.UNLOCK_ITEM[floor]: 1}
            if hearts[floor]:
                need[HEART_CONTAINER] = hearts[floor]
            sets = [merge(s, need) for src in incoming.get(floor, []) for s in access.get(src, [])]
            access[floor] = minimal(sets)
    return access


def notation(sets: list[dict[str, int]]) -> str:
    if sets == [{}]:
        return "always"
    parts = [" + ".join(k if v == 1 else f"{k}>={v}" for k, v in sorted(s.items(), key=lambda kv: kv[0]))
             for s in sets]
    return parts[0] if len(parts) == 1 else " | ".join(f"({p})" if " + " in p else p for p in parts)


def holds(data: dict, loc, early_board: list[str]) -> str:
    if data["category"] == "insight_upgrade" and data["name"] not in early_board:
        return "Filler only: deeper than 2 board purchases"
    if data.get("uncertain"):
        return "Filler only: trigger not confirmed"
    if data.get("grind"):
        return "Filler only: relic grind"
    if data.get("filler_only"):
        return "Filler only: " + data["filler_only"]
    if data.get("rare"):
        return "Filler only: luck-based (unless Allow Progression in Rare Checks)"
    return "Anything"


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--ap", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--seeds", type=int, default=20)
    parser.add_argument("--first-seed", type=int, default=1000)
    args = parser.parse_args()

    os.environ["SKIP_REQUIREMENTS_UPDATE"] = "1"
    sys.path.insert(0, str(args.ap.resolve()))
    os.chdir(args.ap)
    import worlds  # noqa: F401  (registers the worlds)
    from worlds.ancient_dungeon_vr import items as advr_items
    from worlds.ancient_dungeon_vr import regions as regions_mod
    from worlds.ancient_dungeon_vr.locations import _GROUP_NAMES, EARLY_BOARD, LOCATIONS
    from worlds.ancient_dungeon_vr.world import WORLD_VERSION

    # ---------- rules, from a world with every location ----------
    every = make_world({"easy_quests": True, "difficult_quests": True}, args.first_seed)
    world = every.worlds[1]
    texts, groups = world.rule_texts, world.rule_groups
    made = {loc.name: loc for loc in every.get_locations(1)}

    locations = [["ID", "Location", "Category", "Region", "Rule", "Option needed", "Can hold"]]
    for data in LOCATIONS:
        option = {"easy": "Easy Quests", "difficult": "Difficult Quests"}.get(data.get("tier"), "") \
            if data["category"] == "quest" else ""
        locations.append([data["id"], data["name"], _GROUP_NAMES[data["category"]], data["region"],
                          texts.get(data["name"], "always"), option, holds(data, made.get(data["name"]), EARLY_BOARD)])
    locations.append([None, "Defeat The Beast (goal)", "Goal", "The Cradle", "always", "", "Victory"])

    # ---------- regions ----------
    access = region_access()
    incoming: dict[str, list[str]] = {}
    for source, targets in regions_mod.EXITS.items():
        for t in targets:
            incoming.setdefault(t, []).append(source)
    region_rows = [["Region", "Unlock item", "Hearts needed", "Entered from", "Entrance rule", "Minimal item sets"]]
    for name in [regions_mod.HOME_BASE, *regions_mod.FLOORS]:
        if name == regions_mod.HOME_BASE:
            region_rows.append([name, "", 0, "", "always", "always"])
            continue
        entered = ", ".join(incoming.get(name, [regions_mod.HOME_BASE]))
        rule = "always" if name == regions_mod.START_FLOOR else \
            texts.get(f"{incoming[name][0]} to {name}", "always")
        region_rows.append([name, regions_mod.UNLOCK_ITEM.get(name, ""), regions_mod.HEARTS_NEEDED.get(name, 0),
                            entered, rule, notation(access[name])])

    # ---------- items, from a default world ----------
    default = make_world({}, args.first_seed)
    pool: dict[str, list] = {}
    for it in default.itempool:
        pool.setdefault(it.name, []).append(it)
    item_rows = [["Item", "ID", "Category", "Classification", "Copies in pool", "Insight paid"]]
    for e in advr_items.ITEMS:
        copies = pool.get(e["name"], [])
        if copies:
            cls = ", ".join(sorted({class_label(c.classification) for c in copies}))
        else:
            cls = class_label(advr_items.classification_for(default.worlds[1], e["name"]))
        item_rows.append([e["name"], e["id"], ITEM_KINDS[e["category"]], cls, len(copies),
                          advr_items.INSIGHT_ITEMS.get(e["name"], 0)])

    group_rows = [["Group", "Member", "Member rule"]]
    for gname, members in groups.items():
        for m in members:
            group_rows.append([gname, m.split(" + ")[0].strip("[]"), m])
    group_rows.append(["Insight", "Counted insight",
                       "Insight paid by the items made to count in logic: the 10 Insight items first, then the "
                       "entries that pay most, until 58 (items.count_early_board_insight)"])

    # ---------- samples: default options, filled ----------
    from Fill import distribute_items_restrictive
    from worlds.AutoWorld import call_all
    order = [row[1] for row in locations[1:]]
    sphere_of = {n: [None] * args.seeds for n in order}
    prog_of = {n: [None] * args.seeds for n in order}
    for i in range(args.seeds):
        mw = make_world({}, args.first_seed + i)
        distribute_items_restrictive(mw)
        call_all(mw, "post_fill")
        for depth, sphere in enumerate(mw.get_spheres()):
            for loc in sphere:
                name = "Defeat The Beast (goal)" if loc.name == "Defeat The Beast" else loc.name
                if name in sphere_of:
                    sphere_of[name][i] = depth
                    prog_of[name][i] = int(bool(loc.item and loc.item.advancement))
        print(f"seed {args.first_seed + i} filled", flush=True)
    sample_rows = [["Location", *(f"Sphere, seed {i + 1}" for i in range(args.seeds)),
                    *(f"Progression, seed {i + 1}" for i in range(args.seeds))]]
    for n in order:
        sample_rows.append([n, *sphere_of[n], *prog_of[n]])

    commit = subprocess.run(["git", "-C", str(REPO), "rev-parse", "--short", "HEAD"],
                            capture_output=True, text=True).stdout.strip()
    dirty = bool(subprocess.run(["git", "-C", str(REPO), "status", "--porcelain", "apworld"],
                                capture_output=True, text=True).stdout.strip())
    out = {
        "run": {"apworld": WORLD_VERSION, "commit": commit + (" (with uncommitted changes)" if dirty else ""),
                "date": datetime.now().strftime("%Y-%m-%d %H:%M"), "seeds": args.seeds,
                "first_seed": args.first_seed},
        "locations": locations, "regions": region_rows, "items": item_rows, "groups": group_rows,
        "samples": sample_rows,
    }
    args.out.mkdir(parents=True, exist_ok=True)
    (args.out / "logic_review.json").write_text(json.dumps(out, ensure_ascii=False), encoding="utf-8")
    print(f"wrote {args.out / 'logic_review.json'}: {len(locations) - 1} locations, {len(region_rows) - 1} regions, "
          f"{len(item_rows) - 1} items, {len(group_rows) - 1} group rows, {args.seeds} seeds")


if __name__ == "__main__":
    main()
