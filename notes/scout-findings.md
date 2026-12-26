# Scout findings (fresh save)

Living doc: what the game unlocks, finds and records on a brand-new save, from the scout build
(plugin 0.3.x `Scout.cs` → `UserData\ADVRArchipelago\scout\scout_*.log`) and `tools/save_watch.py`
(→ `scout\save_diffs_*.log`). Static lists of everything are in `data/game-catalog.md`.
Sessions: 2026-12-25, save slot 3 (`Slot_2` folder), run 1 died to The Gardener, run 2 reached the Forgotten Library boss door, run 2 resumed in the evening (plugin 0.3.3, probe on) and beat The Beast without the console.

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

## Evening run, 2026-12-25 (FL → GM → The Cradle, Beast beaten, console off)
- **Weapon parts:** found in a scrying glass ("prop_scrying_glass_weapon_parts", spawned by `ScryingGlassItem.SpawnItems` + `WeaponUnlockItem.TrySpawnWeaponParts(pos, parent, floor)`). Grabbing one fires **`WeaponUnlockItem.OnPickedUp`** (+ `ScryingGlassItem.RpcPickedUp`): the check hook. Which part it is shows in `GetPotentialWeaponUnlock` (`crossbow_in_poi`, `tome_in_poi`) and in the save (`story_crossbow`, `story_<weapon>_pickup_count`). FL gave a crossbow part and a tome-and-wand part; GM spawned two more part spots (not taken). Back at base, talking to the blacksmith unlocked the crossbow (`NPC_STORY_ENDED blacksmith`).
- **Crystals (augment crystals, the ones for weapon augment slots):** `SpecialEventGraph.TrySpawnCrystal(id, pos, ...)` was *called* for `GloamingMines1`/`GloamingMines2` (at a scrying-glass spot) and `DestroyedCrate` (twice, broken crates), and `SpawnAugmentCrystal.Start` ran in The Cradle after the Beast, but the user saw no crystal: these are attempts, most likely refused (requirement not met). The probe logs calls, not results. Pickup hook (`AugmentCrystalItem.OnPickedUp` / `CollectCrystal`) still unconfirmed.
- **All 36 crystal ids** (`AugmentCrystalId` enum): two per floor (OvergrownGatehouse1/2, SunkenCourtyard1/2, InfestedDungeon1/2, NoxiousSewers1/2, ForgottenLibrary1/2, WhisperingRooms1/2, GloamingMines1/2, LuminousDepths1/2); deeds (ChallengeChestCompleted, KilledMadMerchant, WonJackpot, DestroyedGoldenPot, KilledChestMimic, PitFriend, RodentCache, DestroyedCrate, DestroyedPot); one per delve (Alchemist, Ascetic, Berseker, Biologist, Cartographer, Gambler, Hunter, Pentitent); NewGamePlusOne/Two/Three; ArenaVeteran. A ready-made list of crystal checks.
- **Lore pages:** `JournalPage.CollectPage` works (scout `LORE_PAGE`). The Cartographer gives one page per floor on entry (#3002 FL, #3003 GM, #3004 Cradle); The Scholar #2001 appears after the Beast (`BossBeastStage3.PlaceMainStoryPageAroundPlayerInDungeon`). In `specialEventsFound`, `foundFloor` looks like a floor code (FL 100, GM 1000, Cradle 10000), not a floor index.
- **POIs:** none found; `POIFoundArea` never ran and every `POI_PLACED` had `configured=null`. The save already had `a_point_of_interest` (insight upgrade that lets POIs spawn) at the first save of this run; after the run the user bought the next one, `another_interesting_point`. POIs should appear from the next run.
- **Base visit after the win (saved on quit):** insight upgrades bought (109 → 4 insight): `another_interesting_point`, `jackpot_junction`, `marvellous_marks`, `the_boss_stash`. Rewards collected (quest state 3 → 4): a_battle_won, a_contract_breached, big_spender, mosquito_bite. 15 quests became visible (state 2), incl. the_hunter, the_door, acquiring_blood, quick_like_a_bunny, empty_belly. Blacksmith talk set `story_crossbow_dialogue` (crossbow unlocked). The save has no per-part keys: weapon progress is `story_<weapon>`, `story_<weapon>_pickup_count`, `story_<weapon>_dialogue`.
- **The Beast:** `BossRoom.BossDeathEvent` does **not** fire for it. Order: `BossBeastStage1._lb_DeathEvent` ×4, `BossBeastStage2_DeathEvent` ×1, `BossBeastStage3_DeathEvent` ×1 → goal (worked, plugin 0.3.3). Then `RUN_COMPLETE`, the Scholar page, `RUN_WON` in WON_RUN_AREA.
- **Beast blood:** 5 for the win, saved as `player_beast_blood` when the results screen ends (`GameOverUI.CalculateBeastBloodGained`).
- **Quests:** `mosquito_bite` ("What lies below") completes when The Cradle is generated (on the GM boss kill), not on the Beast kill. The Beast kill completed `a_battle_won` (with the Mercenary weapon) and `a_contract_breached` (all Assassin parts, counted at run end). `big_spender` fired twice again (dedupe by id).
- **The Hunter** (user): not at the end of this first win; the quest "The Hunter" appears after "What lies below", so expect him on later runs.
- Other: `player_amount_wins` 1; donations to scrying glasses raise `grand_library_coins`.

## Late run, 2026-12-25 (new run: OG → Maggot Caves → NS → WR → LD → The Cradle, Beast beaten again)
- **Barriers on new paths all worked:** Infested Dungeon hole, Maggot Caves side opening, NS → Whispering Rooms hole (behind its connector gate: gate opened with the unlock), WR → Luminous Depths hole. NS and WR each had two separate holes, one sealed, one open. 39/56 checks.
- **Arrowed conversations (check hook found):** the game queues a story beat (`NpcStoryData.EnqueueEvent("arena")` at run end), the NPC gets the arrow, the talk shows dialog ids prefixed with the beat (`arena_dialog1`...), and closing it fires **`HomeBaseStoryHandler.StoryEventEnded(npcId, bubble)`**; the save gets `story_<beat>` = true (`story_arena`). Plain chat (`rand_2`) and Kickstarter-NPC chat (Morrigan, `interaction1_*`, save `morrigan_dialog_index`) don't fire StoryEventEnded. So the check = StoryEventEnded, named by NPC + beat.
- **The Hunter:** behind a wall in the Maggot Caves; his talk is a speech bubble with dialog ids `startled_*`; save key `hunter_visits_maggot_caves` = 1 (likely one key per floor he visits).
- **Horde mode unlocked mid-run** (`Bestiary.HasUnlockedArena` turned true in NS, 32 new bestiary entries this run), then the Acolyte's "arena" story beat after the run. Quest "The Bestiary" (45 creatures) completed at run end.
- **Anvil:** not repaired yet. `grand_library_coins` (coins put into the after-boss donation scrying glasses) went 39 → 88; if that is the anvil fund, the repair is 2 coins away.
- **Crystals:** every `TrySpawnCrystal` returned **false** (NoxiousSewers1/2, DestroyedPot, DestroyedCrate): refused, which fits "needs the anvil". `SpawnAugmentCrystal.Start` ran after the Beast again.
- **POIs:** configured this run: OG `og_erthu_poi_hidden_room_below_ground`, ET `og_erthu_poi_clarence`, FL `fl_erthu_poi_arcane_rift`, GM `gm_erthu_poi_miner_rest_area`. In OG `POIFoundArea.Start` ran and quest `prog_encountered_a_poi` completed, but neither `POIFoundArea.OnTriggerEnter` nor `POIDiskRepresentation.SetFound` fired and no `poi_*` save key changed. Next lead: `PlayerLiving.CheckEnterRoom` (it filters POIs).
- **Weapon parts:** two tome parts (`MagicBookToFindInPOI(Clone)`, NS and WR), `story_tome_pickup_count` 1 → 3.
- **Bandit boxes** (`ShopGimmick.GiveReward`, one per floor): KeyForCoins, CoinsForMarkCharge, CoinsForHealth, RandomStuffForCoins.
- **`specialEventsFound.foundFloor`** = 10^(tier-1) + variant: OG 1, NS 11, FL 100, WR 102, GM 1000, LD 1001, Cradle 10000.
- Quests: the_gatekeeper, a_contract_completed (Beast with the Assassin's crossbow), the_road_less_traveled, the_bestiary. After the run: insight upgrades a_walk_in_the_park, gourmet_selections, super_size_me; 6 quests became visible. Beast blood 10 (unspent).
- Unidentified: a **gold key that is one of a pair** (user); nothing in the logs names it.

## Anvil runs, 2026-12-25/26 (OG → ID death; donate, repair; OG → ID → FL)
- **Anvil repaired:** `ProgressShopBeastBlood.RepairAnvilForCoins` (the check hook) took the 90 donated coins (`coinsDonated` 95 → 5) and completed quest `the_blacksmiths_anvil`. The donation glasses after each boss are the anvil fund. Then `NpcStoryData.EnqueueEvent("anvilunlock")`: the Blacksmith's beat (`anvilunlock_dialog1`, `anvilunlock_end`) was played **three times** and **`StoryEventEnded` never fired**, and no `story_anvilunlock` key was saved. User: the arrow did not stay after the first talk, and the conversation "was bugged tbh". So this may be a game bug rather than a different kind of beat; the Acolyte had no arrow after the run.
- **Augment slots and augments:** the anvil repair **gave 2 free augment crystals** (user). Each crystal opened a slot (`OpenSlotBuyForCrystals` ×2), then beast blood bought the augment in it (`BuyAugment` ×2): crossbow-and-dagger combo, `crossbowdagger_augment_slots` = boomerang_bolt, porous_grooving; beast blood 10 → 0; quest `hammer_time`. Save key `augment_crystals` = crystals owned (0 after using both). The grant of the 2 free crystals itself fired no hook we watch (not `CollectCrystal`); only the counter shows it.
- **Crystals still refused after the repair** (`SpawnCrystals`/`TrySpawnCrystal` → false for pots, crates, OvergrownGatehouse1/2). So the anvil is not the (only) gate. Lead: the Acolyte's next beat **`augmentshop`**, queued at the end of this run and not heard yet.
- **POI found (check hook):** walking into the Jail POI in the Infested Dungeon fired **`POIDiskRepresentation.SetFound`** (scout `POI_FOUND_FIRST id_erthu_poi_the_jail insight=5`), room type `poi`, save key **`poi_<id>` = true**. `POIFoundArea.OnTriggerEnter` never fires (not the hook). Last run's Gatehouse POI simply wasn't entered. POIs that didn't fit (`didNotFit=True`) don't spawn.
- Kickstarter NPC Baisley talked (`interaction1_*`, save `baisley_dialog_index`); Craven random chat. Lore pages: Biologist #3, Gambler #10, Alchemist #11.

## Not captured yet (fix in the next scout build)
- 8 `EventManager<T>` events with struct parameters can't take a C# listener (purchases, insight upgrades bought, gambling, interacts, buttons, orb effects, broken objects, teleports). Hook the methods that raise them instead.
- `CollectedSpecialEvent` and `POI SetFound` hooks silent (see above). Lore pages are covered by `JournalPage.CollectPage` instead.
- Crystal pickup and POI discovery: not seen in play yet (nothing picked up / found).

## AP ideas from this
- Checks: first kill per bestiary entry (104), lore pages (50), quests (104, many give relics), `floor_found_*` / `floor_beaten_*`, POIs, memories, arena waves once horde mode unlocks.
- Items: quest relic rewards (58) and acolyte/blacksmith progress (`achievedProgress`) could be AP items instead of save unlocks.
