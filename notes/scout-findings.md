# Scout findings (fresh save)

Living doc: what the game unlocks, finds and records on a brand-new save, from the scout build
(plugin 0.3.x `Scout.cs` → `UserData\ADVRArchipelago\scout\scout_*.log`) and `tools/save_watch.py`
(→ `scout\save_diffs_*.log`). Static lists of everything are in `game-catalog.md`.
Sessions: 2026-12-25, save slot 3 (`Slot_2` folder), run 1 died to The Gardener, run 2 reached the Forgotten Library boss door.

## Save keys and what changes them
| Key | Meaning / when it changes |
|---|---|
| `achievement_completion_status.<quest>` | Quest state. **2** = visible/active, **3** = completed (reward not yet given), **4** = reward collected (good_luck went 2 → 3 in run 1, → 4 after the next home-base visit). Quests appear in batches: after run 1's death 10 new quests went to 2 at once (a_contract_breached, big_spender, crush_capitalism, dentist_delight, journals, orb_some_trio, the_bestiary, the_blacksmiths_anvil, the_gatekeeper). |
| `bestiary.<enemyId>` | Kill count per enemy; 0 → 1 = new bestiary entry. Saved at floor entry and death. 23 entries after two runs (OG 7, ET 1, SC 7 + boss, FL 7). |
| `encounteredRelics` | List of relic ids ever picked up. |
| `specialEventsFound` | `[{id, foundFloor}]`. Cartographer lore pages are ids 3000 (OG) and 3007 (SC); found automatically on first floor entry. |
| `specialEventsFound` (cont.) | The Gambler page 1 was saved as `{id: 1, foundFloor: 100}` when the game closed: special event id 1 = that lore page; foundFloor 100 is not a floor index (maybe "lore room"). |
| `story_crossbow_pickup_count` | 1 after run 1, 2 after run 2: counts per run, not one-time. |
| `achievedProgress` | Acolyte/blacksmith unlocks: `hidden_passages`, `exotic_delicacies`, `orbs_galore` arrived free after the first death (quests `prog_exotic_delicacies_unlocked`, `prog_orbs_galore_unlocked`). |
| `floor_found_<floor>` / `floor_beaten_<floor>` | First visit / first boss kill per floor (connectors included: `floor_found_entangled_thicket`). Good candidates for checks and for "has the player ever been there". |
| `story_*`, `first_weapon_part_story`, `story_crossbow_pickup_count`, `talked_to_scrying_glass(_jammed)` | NPC/story flags. |
| `crystal_augments_found` | Empty list so far. |
| `saved_run_0` | The run in progress (present while a run is saved mid-way, removed at death). |
| `statistics.*` | Counters: FLOORS_COMPLETED, ENEMIES_OF_<FLOOR>_KILLED, CHESTS_OPENED, LOCKS_OPENED, CASH_*, TOTAL_* ... Usable for "kill N enemies"-style checks. |
| `grand_library_coins`, `player_beast_blood`, `player_amount_deaths`, `ach_wanderer_rooms_explored` | Currencies and counters. |

## Events seen in play
- **Horde mode (arena) is locked on a fresh save** (`Bestiary.HasUnlockedArena()` = false). Still locked after 23 bestiary entries.
- **Weapon unlock:** `SpecialEventGraph.GetPotentialWeaponUnlock` offers `crossbow_in_poi` on every floor so far: the crossbow is found in a POI. Not picked up yet in the logged runs (run 1 set `story_crossbow_pickup_count` = 1 during the intro).
- **Lore pages** (`JournalPage.CollectPage`): Cartographer #3000 (OG), #3007 (SC), The Gambler page 1 (FL, lore room `erthu_lore_1`).
- **Special events rolled:** id 1 (LORE) for SC and FL. The `CollectedSpecialEvent` hook never fired although `specialEventsFound` grew, so collection goes another way; use the save key or find the real method.
- **POIs:** placed on every floor (`POIInterpreter.RegisterEventsOfPlacedPOIs`), none "found" yet (`POIDiskRepresentation.SetFound` never fired). SC has wishing-well and drowned-archway POI rooms; WR has `wr_erthu_poi_scribes_annex`.
- **Quests completed:** good_luck (→ relic jade_turtleshell, completes on run start), prog_encountered_a_merchant_room, prog_first_weapon_part_collected (on death), prog_exotic_delicacies_unlocked, prog_orbs_galore_unlocked. `AchievementDiskRepresentation.Unlock` can fire twice for one quest (good_luck); dedupe by id.
- **NPC stories:** acolyte and blacksmith story events end at the home base after each run.
- **Rooms per floor (generator pool):** OG 219 room files (11 secret, 4 lore, 4 locked_loot, 4 challenge_chest, 3 sacrifice, 2 ghost, 2 connector entrances incl. `erthu_connector_entrance_maggot_caves`); SC 75 (6 secret, 5 POI, 2 challenge_chest); FL 134 (7 lore, 7 sealed, 7 secret); WR 81 (4 sealed, 4 locked_loot, 4 challenge_chest).
- **SC after-boss:** the Whispering Rooms hole sits **behind a connector gate** (`ConnectorGate.leadsTo = WHISPERING_ROOMS` at the hole's position); the Forgotten Library hole is open. The plugin sealed both and opened FL on its unlock.

## Not captured yet (fix in the next scout build)
- 8 `EventManager<T>` events with struct parameters can't take a C# listener (purchases, insight upgrades bought, gambling, interacts, buttons, orb effects, broken objects, teleports). Hook the methods that raise them instead.
- `CollectedSpecialEvent` and `POI SetFound` hooks silent (see above).

## AP ideas from this
- Checks: first kill per bestiary entry (104), lore pages (50), quests (104, many give relics), `floor_found_*` / `floor_beaten_*`, POIs, memories, arena waves once horde mode unlocks.
- Items: quest relic rewards (58) and acolyte/blacksmith progress (`achievedProgress`) could be AP items instead of save unlocks.
