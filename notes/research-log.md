# Research log

## 2026-08-01
- Kicked off project. Confirmed test rig: Quest 3 via Steam Link/SteamVR to PC (PCVR mods path applies).
- Surveyed ADVR modding hub and Archipelago repo structure. Findings written into `advr-modding.md` and `archipelago.md`.
- Fandom wiki full-page fetches failed (HTTP 402) in this environment; relied on WebSearch snippets. Full pages still need manual review — see `open-questions.md` access notes.
- `erthu.de/modding_docu.html` full reference not yet extracted (JS app, needs manual browsing).
- Identified two open questions that block later design work: Lua sandbox I/O capability, and exact meaning of "multiplayer" for this project. See `open-questions.md`.
- Decided: user will create the GitHub repo and push themselves; this session only does local `git init` + scaffold commit.

## 2026-08-01 (cont'd) — fandom pages folded in
- WebFetch/curl are both blocked by the fandom wiki (402/403) even directly, confirmed not fixable from this environment. User manually saved 11 pages via browser "Save Page As" into `fandomdownload/`.
- Extracted clean article text with a local BeautifulSoup script (stripped nav/scripts, kept body) and read all of them in full. Rewrote `advr-modding.md` and added `lua-callbacks-reference.md` with the complete callback table.
- Key new findings: ADVR's Lua runs on **MoonSharp**; no file/socket APIs are exposed anywhere in the modding surface, which now strongly (not just plausibly) points to the file-polling bridge pattern for the AP client — see updated `open-questions.md`. Multiplayer netcode is very likely **Photon Fusion** (`NetworkObject`, `stateAuthority`, `isMasterClient()`/`isProxy()`). Confirmed exact `mod.modinfo` JSON schema, exact content-type folder names, and that mods must be delivered as `.zip` as of ea1.8.0. Corrected the mods install path for Steam (`AppData\LocalLow\Erthu\Ancient_Dungeon\ADVR_Mods`, not the previously guessed `StreamingAssets/mods`).
- `fandomdownload/` is ~39MB of raw HTML+assets, added to `.gitignore` — the useful content now lives in the notes files instead.

## 2026-08-01 (cont'd) — Archipelago docs read in full
- Pulled `adding games.md`, `world api.md`, `apworld_dev_faq.md`, and `network protocol.md` as raw markdown from GitHub (no fetch issues here, unlike fandom) and read all four in full. Rewrote `archipelago.md` with the client/world dev sequence, packet cheat-sheet, and recommended build order (client PoC before World, per the dev FAQ).
- Big finding: AP has built-in same-slot coop for "remote-items" games — multiple clients on one slot all get all items, and see each other's checks via `RoomUpdate`. This resolves the multiplayer-scope open question (see `open-questions.md`) — recommend building fully remote-items from the start, which gets ADVR's native co-op mapped onto AP coop for free. Still want a quick user confirm before treating it as locked in.
- User clarified: currently researching/planning on Mac, but primary dev/test machine will be Windows 11 (that's where SteamVR + ADVR actually run). Updated `CLAUDE.md` and `roadmap.md` to default future setup guidance to Windows.
- Reordered the roadmap to match the AP FAQ's recommended sequence: client proof-of-concept before the World skeleton (previously had these swapped).

## 2026-08-01 (cont'd) — multiplayer design confirmed
- User confirmed: build the client fully remote-items from the start, accepting no offline-solo-without-server as a tradeoff. Moved this from "scope-critical open question" to "resolved decision" in `open-questions.md` and updated `roadmap.md` accordingly (dropped the separate "confirm with user" step, added a same-slot-coop test step after solo end-to-end works).

## 2026-12-24 — step 2 started on the Windows rig; new release checked
- First session on the Windows 11 machine. ADVR installed at `E:\SteamLibrary\steamapps\common\Ancient Dungeon VR`, version **ea0.1.11.2**. VS Code was already there; installed the ADVR Modding Tools extension (v1.110.0, matches ea0.1.11.0) + sumneko.lua via `code --install-extension`.
- New big release (ea0.1.11.0) changes that matter: the Lua runtime is **WattleScript** (MoonSharp fork); the game is **IL2CPP** (no `Managed/ADVR.dll`, so dnSpy is out); script functions are `ADVR.`-prefixed; relic text comes from `language/english.csv`; new `onPrePickupTaken` event; `mods_in_development` was fixed in ea0.1.10.1. Full list in `advr-modding.md` → "Current game version".
- Old notes' "ea1.8.0" was a misreading of **ea0.1.8.0**.
- `global-metadata.dat` holds the strings `ADVR_Mods`, `ADVR_Mods/` and `mods/mods_in_development`; which base folder the dev folder hangs off is unknown, so the test covers both candidates.
- Built `mods/ap_hello` (a relic that logs `[APHELLO:<id>]` lines and probes which Lua globals exist) and `tools/deploy_mod.py`. `loadtest` mode deployed three renamed copies: `ADVR_Mods/ap_hello_zip.zip`, `ADVR_Mods/mods_in_development/ap_hello_dev/`, `mods/mods_in_development/ap_hello_dev2/`. Waiting on the user's in-VR test; results get read from `Player.log`.
- **In-VR test results (same day):** only the zip in `ADVR_Mods` loads; all four unzipped `mods_in_development` candidates failed. First probe crashed because ADVR binds C# `Type` to the global `type`. After the fix: `io`/`require`/`load`/`dofile` are nil and `os` only has `time`, so **no file or network I/O from Lua**. `applyupgrade ap_hello` in the home base made `RegisterItem` throw; inside a run it worked. Once owned, the relic got `onGlobalTick` plus `onPrePickupTaken`/`onPickupTaken` for a `gold_chime` pickup. Before it was owned, it got no global events.
- Consequence: the file-polling bridge can't be done from pure Lua. Outbound via tailing `Player.log` works. Inbound is a new open question; options are a C# loader plugin or abusing `RoomCreator.ReadAllRoomFilesFromDisk`. The console is opened with Trigger + Grip on both controllers, not `c`.
- **MelonLoader test (same day):** MelonLoader 0.7.5 works on ea0.1.11.2 / Unity 6000.2.13f1. Cpp2IL + Il2CppInterop generated the game's assemblies in about 30 s on first launch (output in `<game>\MelonLoader\Il2CppAssemblies\`). The game ran normally with the loader and our Lua mod side by side, and Player.log had 0 errors. The game's code is in **`Il2CppADVR.dll`**. `Il2CppWattleScript.dll`, `Il2Cppunity-websocket-sharp.dll` and the `Il2CppFusion.*` assemblies are also there, so a C# plugin can reach the game, its Lua engine and a websocket library.
- ArcadeMovement 1.0.1 loaded but every Harmony patch failed with `Could not load file or assembly 'Assembly-CSharp'`. It was built when the game's code lived in `Assembly-CSharp`; it now lives in `ADVR`, and the Fusion.Runtime version changed too. **The mod is outdated; MelonLoader itself is fine.** Sprint didn't work because of this.
- .NET SDKs 6.0.428 and 8.0.x are installed, enough to build our own MelonLoader plugin.
- **Own MelonLoader plugin works (same day):** `plugin/APClient` (net6.0, builds against `<game>\MelonLoader\Il2CppAssemblies\*.dll` and `MelonLoader\net6\*.dll`, auto-copies to `<game>\Mods`). In-game it logged load + scene change, read `GameHandler.INSTANCE.playerLiving` (`CurrentCash`/`CurrentKeys`/`Health`/`MaxHealth`) and its Harmony postfix on `PlayerLiving.OnCurrentCashChanged` fired on a coin pickup (`cash=1`). No errors.
- API notes: `GameHandler.GetLocalPlayer()` returns a Fusion `PlayerRef`, not the object; use `GameHandler.INSTANCE.playerLiving` for the local player (that is Lua's `player`). Game types are in namespace `Il2Cpp`. Plugin attribute: `[assembly: MelonGame("ErThu", "Ancient_Dungeon")]`.

## 2026-12-25 — offline AP test build (plugin 0.1.0), first multi-step test
- Built a file-based stand-in for the AP server (`<game>\UserData\ADVRArchipelago\inbox.jsonl` for received items, `checks.jsonl` for sent checks; `tools/ap_send.py` to send items/status/reset) and real in-game logic: 56 locations (Reach floor, floor Boss, first 3 relics per floor), item grants (relic via the relic's Lua `onPickup`, coins/keys/heal via `PlayerLiving`), barriers, and probe hooks logging every transition/gate method.
- Game API learned: `ShowMessageInWorld(text, dur)` shows popups; `ItemUpgrade.PickUpUpgrade` = a relic pickup; `BossRoom.BossDeathEvent` = boss kill; `RunRouteSession.RecordFloorEntered(floor)` = floor reached. After a boss: `RpcGenerateNextDungeons` → `AttachNextDungeonAndGenerate(main)` + `SideOpeningTransitionBarrier.Spawn(→MAGGOT_CAVES)` + `AttachBySide(MAGGOT_CAVES)` + a `CollapsedTransitionMultiplayerHelper` for the main descent. The Entangled Thicket gate is attached at run start (`AttachBySide(ENTANGLED_THICKET)`). `ConnectorGate.ALL_BROKEN` is -1. **Touching a closed gate calls `ConnectorGate.Refuse(pos)`, not OpenPiece/TryKey.** `SideOpeningTransitionBarrier.SetBlocked(false)` is called every frame.
- **Worked:** received coins + Gold Chime on run start; 3 relic checks; boss check; main descent sealed by holding `ToggleBlockers(true)`, unsealed when Progressive Depth arrived (auto-sent by a log watcher), "Reach Infested Dungeon" check; no barrier breaches.
- **Didn't:** connector gates stayed shut (by the game's own logic, since `IsGateUnlockedInSave` returned false) but no "sealed" message showed, because I only hooked the open functions, and the watcher waited on that message, so the Entangled Thicket key was never sent. Messages overlapped (3 s gap, 4 s duration) and sat at the game's popup spot. Maggot Caves messages were spammed from the SetBlocked hook. Stale descent helpers from floors above were being re-sealed.
- Fixes in 0.1.1: own queued TextMeshPro feed 45° up; message on `Refuse`; no message from SetBlocked; descent helpers tracked by spawn floor; message on boss kill when the descent is sealed.
- Build note: the game locks `Mods\ADVRArchipelago.dll` while running; close it before building (the copy step now only warns).
- End of session 2026-12-25: built `tools/game_mode.py` (vanilla ↔ AP switch; the user still plays vanilla) and **left the game in vanilla mode**. Plugin 0.1.1 is deployed in `<game>\Mods` but untested; the test inbox was reset and holds Coins x10, Relic: gold_chime and Key. Noted that AP runs use the real save slot (open question). Roadmap rewritten around the plugin architecture.
- User decision: AP runs counting toward their normal save progress is fine (achievements are blocked by the console anyway). The save-slot open question is closed.

## 2026-12-25 — ea0.1.11 modding changelog; dev's web room editor
- The user added `notes/modding_changelog_ea_1_11.txt`. All of it is in the ea0.1.11.0 section of the extension's `CHANGELOG.md` (checked line by line), and the game is still ea0.1.11.2 (Player.log), so it isn't a newer update. Its AP-relevant entries are now summarized in `advr-modding.md` → "ea0.1.11 modding changelog".
- Main finding: in some runs the game generates a run start room, then the Overgrown Gatehouse **and** the Sunken Courtyard below it. The Sunken Courtyard can therefore be a first-floor choice, which our `Floors.cs` model (tier-2 alternative only) misses. This was added to the connectors-vs-floors open question.
- Other useful hooks: `onPrePickupTaken` + `WitherAway` + `GetRelicsInRoom` (relic → AP item), `onPreRunWon` (goal), `onPreRunSave`/`onPostRunSave`, player join/leave events, and translation overrides.
- The user pointed out the dev's site https://erthu.de/index.html and the web room editor https://erthu.de/roommodder/ (noted in `advr-modding.md` → Room modding; not needed yet).

## 2026-12-25 — floors vs connectors decided; plugin 0.2.0
- The user explained the flow: connectors have no boss and add paths that skip a boss or lead to other bosses (Gatehouse → Thicket gate → drop into the Sunken Courtyard; after the Gatehouse boss: drop to the Infested Dungeon or the Maggot Caves side opening to the Sewers). In the 0.1.0 test, blocked connectors and the blocked depth both held. **Decision: one AP unlock item per floor and per connector** ("Infested Dungeon Floor", "Entangled Thicket Connector"), no Progressive Depth.
- `world_graph.json` confirms the flow and lists all exits (route map in `archipelago.md`). It also has a 15% rule moving the Maggot Caves entrance inside the Gatehouse **without a gate** when the save has that gate open. It reads `WorldGraphUnlockState.gatesOpen`, which is passed to `RunRouteSession.StartNewRun`, so 0.2.0 rewrites that set from the AP unlocks.
- Read the IL2CPP proxy assembly with Mono.Cecil from PowerShell (`MelonLoader\net6\Mono.Cecil.dll` on `Il2CppADVR.dll`) to list members; there are no method bodies. `CollapsedTransitionMultiplayerHelper` has no target-floor field. `SideOpeningTransitionBarrier._targetFloor` and `ConnectorGate.leadsTo` do. Also found `SealWayToWhisperingRooms()`, `Objects.CONNECTOR_GATE_WHISPERING_ROOMS`, `WorldGeneratorEvolved.LeaveConnector/WatchConnectorEnd/TryGetResolvedTransitionTarget/attachedFrom`, `FloorTable.AfterBossExits`.
- Plugin 0.2.0 (built, deployed, untested): unlock items replace depth/keys; every gate checks its target floor; descents use the current floor's drop targets (two-target floors only seal when both are locked, logged `PARTIAL`); new probes on connector ends, arena holes and gate targets. `ap_send.py --list` prints item names.

## 2026-12-25 — plugin 0.2.0 test (Gatehouse → Thicket → back → Infested Dungeon boss)
- **Worked:** starter coins + Gold Chime; Entangled Thicket gate refused then opened on "Entangled Thicket Connector"; run start set `gatesOpen` to [] (early Maggot Caves shortcut off); Maggot Caves side gate blocked; Gatehouse descent sealed until "Infested Dungeon Floor" (the helper sent it 25 s after the boss; it only looked immediate to the user); relic, boss and reach checks.
- **Bugs:** (1) the drop at the Thicket's end said "Needs Infested Dungeon Floor": the game never enters a connector, so `currentFloor` stayed OVERGROWN_GATEHOUSE and the plugin used the Gatehouse's drop target. (2) The helper script had no rule for the Infested Dungeon boss, so "Forgotten Library Floor" was sent by hand. (3) User feedback on messages: the custom TextMeshPro feed must go; use the game's own popup look (font, background), and put it 30° up, not 45°.
- **New facts:**
  - **Connectors are not floors to the game:** no `RecordFloorEntered`, and `GameHandler.currentFloor` stays the parent floor inside the Thicket. Relics found there count toward the Gatehouse, and "Reach Entangled Thicket" never fired.
  - **The floor after a connector is generated when the player reaches the connector's end** (`LeaveConnectorFromHost(ENTANGLED_THICKET)` → `AttachNextDungeonAndGenerate(SUNKEN_COURTYARD)`), not at run start. Its drop is a normal `CollapsedTransitionMultiplayerHelper`, spawned about 40 s later.
  - `SealWayToWhisperingRooms()` runs every time a descent helper spawns, on every floor.
  - Useful game functions found (Mono.Cecil dump): `WorldGeneratorEvolved.WayDownTargetAt(Vector3)` gives the floor a hole leads to. `GetGeneratorAtRealPos(AndHeight)(Vector3)` (static) gives the floor or connector at a position. `IsInRoomBounds(pos, room)`. `GameHandler.worldMessagePopup` is the game's popup prefab (`WorldMessagePopup.InitPopup(text, position, forward, time, popupSpeed, color, scale, startDelay, richText)`).
  - After the Infested Dungeon boss only the Forgotten Library is reachable (graph), which is why the Whispering Rooms weren't offered.
- **Plugin 0.2.1** (built; the background helper installs it when the game closes): each hole asks the game for its own target (`WayDownTargetAt`) and is sealed on its own; connector entry is detected by player position (its Reach check and relic checks now count for the connector); messages use `ShowMessageInWorld` with a prefix on `InitPopup` that raises the game's chosen position to `MessageAngle` (30°); seal messages name the target floor. The helper script now sends any refused floor's unlock after 10 s, except Whispering Rooms Floor (held back to test one way open, one shut).
- Same session, continued: the Forgotten Library boss gave a Gloaming Mines hole and a Scorched Archives side opening with a `ConnectorGate` (leadsTo SCORCHED_ARCHIVES), and both stayed locked as intended. The user confirmed the two ways down after the Sunken Courtyard boss are two separate holes. "Scorched Archives Connector" was sent mid-run to test a side-opening gate opening (never tested before).
- User feedback: the "Archipelago: Needs Scorched Archives Connector" text on the side opening was hidden behind the connector gate.
- **Bug: after "Scorched Archives Connector" arrived the gate opened, but the red side-opening barrier stayed and the user couldn't get in.** While its gate is closed, the game calls `SideOpeningTransitionBarrier.SetBlocked(false)` several times a second (the gate does the blocking), and the plugin flipped every call to `true`. When the gate opened, the game stopped calling `SetBlocked`, so the forced state stuck. Fixed in 0.2.1: a side opening that has a `_connectorGate` is left to the gate (no forced barrier, so no hidden red wall or text either). A forced barrier, only used where there is no gate, is released with `SetBlocked(false)` once the floor is unlocked.
- Same session, end: Gloaming Mines unlocked mid-run and worked (reach, 3 relics, boss; its hole to The Cradle sealed until "The Cradle Floor"). "Reach The Cradle" fired. The user died to The Beast in phase 2: back to the home base cleanly, no errors, AP progress kept (6/11 unlocked, 20/56 checks). **`BossRoom.OnBossSpawnedNetwork` never fired for The Beast**, even though phase 2 was reached, unlike every other boss, so `BossRoom.BossDeathEvent` (our goal hook) may not fire either. The Beast has its own classes (`BossBeastStage1/2/3`, `BossBeastTeleportToOutsideRoom` ...). Candidate goal hooks: the game's `onPreRunWon` event, or a Beast stage-3 death method. The goal test is postponed (the user can't beat The Beast yet, even with `player invincible true` offered).
- The user picks up 6-9 relics per floor, but only the first 3 count as checks: room for more relic locations later.

## 2026-12-25 — scout build (plugin 0.3.0) for a fresh-save session
- User plan: play on a **new save slot** (Slot_1 or Slot_2 were empty; the main save is Slot_0, ~90% progress) to see every lock and first-time unlock: bestiary, POIs, lore, horde mode (arena), weapon unlocks and more.
- **Static catalogue** (`tools/catalog_gamedata.py` → `notes/game-catalog.md` + `data/game_catalog.json`): 104 quests, 8 memories, 50 lore pages, 180 relics, 15 orbs, 74 insight/blacksmith upgrades, 6 weapon combos, 17 POIs, 8 run modifiers, 104 bestiary entries, 27 speech bubbles, room types per floor. Key finding: **58 quests unlock a relic** (`achievement.unlocksItem`), 10 give coins, 5 cosmetics, 3 insight, so relics are unlocked through quests in the normal game. Room types include `secret`, `lore`, `sealed`, `locked_loot`, `challenge_chest`, `sacrifice`, `shop`, `wall_space`; the only room-level `unlockReq` is `progress_devilish_deals` (3 sacrifice rooms).
- **API dump**: `tools/dump_api.ps1` writes every type/property/method of `Il2CppADVR.dll` to one text file (~38k lines) for grepping.
- Systems found: `GameHandler` has ~90 `EventManager` fields (the event bus Lua uses, e.g. `RoomEnteredEvent`, `ObjectCollectedEvent`, `BoughtProgressEvent`, `ArenaWaveClearedEvent`, `PlayerEnteredNewGamePlusEvent`, `PreRunWonEvent`); listeners can be added from C# with `DelegateSupport.ConvertDelegate`. Hooks: `Bestiary.RecordKill(enemyId)` (first kill = new bestiary entry), `Bestiary.HasUnlockedArena()` (horde mode is unlocked through the bestiary), `AchievementDiskRepresentation.Unlock()`, `JournalPage.CollectPage(floor)`, `POIDiskRepresentation.SetFound()`, `SpecialEventGraph.CollectedSpecialEvent(id, floor)` (types LORE, GHOST, MAIN_STORY, WEAPON_UNLOCK), `SpecialEventGraph.CollectCrystal(AugmentCrystalId)`, `ChallengeDiskRepresentation.CompleteChallenge()`, `ArenaManager.RpcWaveCleared()`, `HomeBaseStoryHandler.AddNewNpc(id)`. `GameHandler.GetCurrentGameMode()`: RegularDungeon / Arena / Challenge.
- The save (`Slot_N/AncientSave_<version>.es3`) is almost-JSON: inside dictionaries ES3 writes `"__type" : "int"42`. Fixing that (regex adds `,"value":`) parses all 151 keys (`bestiary`, `specialEventsFound`, `achievement_completion_status`, `poi_*`, `story_*`, `crystal_augments_found`, `statistics` ...).
- **Plugin 0.3.0** adds `Scout.cs`: writes `<game>\UserData\ADVRArchipelago\scout\scout_<time>.log` (event listeners + the hooks above, throttled, counts at each home-base return). **`tools/save_watch.py`** logs key-level save diffs to `scout\save_diffs_<time>.log` and keeps first/latest snapshots. Both run during the session; the AP barriers and unlock helper stay on.
- Fresh-save session: the user saw AP messages still overlap the game popup spot (0.3.0). The popup log line showed it moved 1.6 m within a second: `WorldMessagePopup` re-places itself every frame, so the one-time raise in the `InitPopup` prefix does not stick. 0.3.1 re-raises our popups every frame in `OnLateUpdate`, keeping the same distance/compass direction from the head and turning the rotation by the same amount; it installs when the game closes. Also: 8 `EventManager<T>` events whose T is a struct holding references (`InteractObjectParams`, `ButtonPressParams`, `ProgressBoughtParams`, `ItemBoughtParams`, `ShopGimmickUsedParams`, `PotionAppliedParams`, `RoomObjectBrokenParams`, `PlayerTeleportParams`) cannot get a C# listener ("non-blittable struct" from Il2CppInterop); they need another hook. The user had the in-game console on for the first fresh-save run, which disables unlocks and saving for that run.
- Fresh-save run 1 (console on, died to The Gardener): 0.2.1 fixes confirmed: the drop at the Thicket end resolved to SUNKEN_COURTYARD via `WayDownTargetAt`, sealed, and opened on "Sunken Courtyard Floor"; "Reach Entangled Thicket" fired by position. Scout caught 7 new bestiary entries, lore page Cartographer #3007, quests (good_luck → jade_turtleshell, prog_encountered_a_merchant_room, prog_first_weapon_part_collected, prog_exotic_delicacies_unlocked, prog_orbs_galore_unlocked), NPC story ends (acolyte, blacksmith). Bug: relics taken in the Thicket counted as Gatehouse relics (the relic transform reads as the parent floor); 0.3.1 uses the player position.
- 0.3.1 made the popup "freak out" when moving the head: turning it relative to its own rotation every frame stacked up (the game does not reset the rotation each frame). 0.3.2 owns the placement completely in `OnLateUpdate`: MessageAngle up, at the distance the game first chose, lazy-following head yaw (snap past 70°), facing the head with the facing convention read from the game once per popup. Installs when the game closes.
- Fresh-save runs 1-2 analysed into `notes/scout-findings.md`: quest states 2/3/4 (visible/completed/collected), bestiary kill counts, `floor_found_*`/`floor_beaten_*` flags, Cartographer pages auto-found on floor entry, arena locked on a fresh save, crossbow offered as a POI weapon unlock on every floor, the WR hole after SC is behind a connector gate. Run 1 saved its progress although the console was switched on in settings (maybe it only blocks once summoned). 0.3.1 confirmed: Thicket relic counted as "Entangled Thicket Relic 1". `CollectedSpecialEvent` and `POI SetFound` hooks never fired.
- End of day 2026-12-25: background helpers stopped, game switched back to VANILLA (`game_mode.py status`). Save slot 3 (`Slot_2`) keeps the AP test progress; the AP offline state (13/56 checks, 3 unlocks) stays in `UserData\ADVRArchipelago`.
- Relic list for categorising: `data/relic_list.csv` → Google Sheet "ADVR Archipelago - Relic Categories" (link in `archipelago.md`). Categories Progressive / Important / Filler / Horde-Only; the 16 arena curses are pre-filled Horde-Only. Crystals: picked up in the dungeon like weapon parts (user).
- Relic rankings from the group: 13 Important (front 50% of the seed), 151 Filler, 16 Horde-Only, no Progressive. Copied into `data/relic_list.csv`. In the sheet, the columns after "Mark relic" (vanilla quest, old Category, Notes) were left out of a sort and no longer line up with their relics (123 rows); the ranking column is correct.
- The user deleted the misaligned columns; the sheet now has Relic ID, Archipelago Ranking, Name, Effect, Tier, Mark relic (180 rows) and its rankings match `data/relic_list.csv`, which keeps the full data (price, pools, vanilla quest).
- Added a **Quests** tab to the shared sheet (now titled "ADVR Archipelago") via the Google Sheets connector: 104 quests with a suggested Archipelago Tier dropdown (Easy Quest / Difficult Quest / Not a Check / Soul Delve / Horde), description, vanilla reward, predecessor. Source: `data/quest_list.csv`.
- Quests tab: the single tier column was split into **Mode** (B) and **Difficulty** (C) at the user's request.
- Quests tab: added Difficulty option "Happens after beating game at least once" (user). Not applied to rows, since the group had already edited difficulties; candidates (Beast kill / escape / Hard Mode / appear after What lies below): ~25 quests, listed to the user.
- Applied "Happens after beating game at least once" to 24 Dungeon Mode quests in the Quests tab (user approved): the Beast-kill, escape, Hard Mode and after-What-lies-below quests. The Caretaker left as Difficult (borderline).
- Read back the sheet after the group finished: Relics unchanged (13 Important / 151 Filler / 16 Horde). Quests: Dungeon Mode 39 Easy, 27 Difficult, 23 "after beating the game"; Soul Delve 3; Horde 2; Not a Check 10. Saved to `data/quest_list.csv` (columns Mode, Difficulty).

## 2026-12-25 — code cleanup, plugin 0.3.3 (built, not yet played)
- Plugin: the method probe is now opt-in (`Probe = true` in MelonPreferences.cfg); it used to patch ~40 game methods on every launch. Object tables in Gates are cleared at each run start (a native pointer reused by a new object could inherit an old hole's target). Removed the finished 0.3.0/0.3.1 message-placement diagnostics and the gate-spawn log. Item names live in `APData` only. No intended behaviour change for checks, items or barriers.
- Tools: shared paths and item names in `tools/advr_common.py` (`ADVR_GAME_DIR` overrides the game folder). `deploy_mod.py` is down to zip/clean. The auto-unlock test helper moved from the scratchpad into `tools/auto_unlock.py` (floors to hold back are now arguments).

## 2026-12-25 — notes reorganised, Lua route retired, test run prepared
- User approved: README rewritten as a front page; `roadmap.md` = where we are + next; `open-questions.md` = unanswered only (settled items moved to the section below); the generated catalogue moved to `data/game-catalog.md`; short method comments in the plugin.
- Deleted (user: "delete them, unless they are needed"): the Lua test mod `mods/ap_hello`, `tools/deploy_mod.py`, `notes/lua-callbacks-reference.md`, and `ap_hello.zip` from the game's `ADVR_Mods_disabled`. `game_mode.py` now only switches MelonLoader. All are in git history; a Lua mod might come back only to reach the 8 struct-parameter events.
- For the evening run: `BeastDeathHook` (`BossBeastStage3.BossBeastStage3_DeathEvent`) sends the goal; the probe (on for this run) watches candidate methods for POIs found, crystals, weapon parts, lore pages, beast blood and the Beast's death order. Removed the unused `HudAngle`/`HudDistance`/`HudFontSize` settings from MelonPreferences.cfg (backup in the session scratchpad).

## 2026-12-25 — evening run on plugin 0.3.3: The Beast beaten, goal hook works
- The user resumed save slot 3's run in the Forgotten Library, without the console: FL → Gloaming Mines → The Cradle, Beast beaten. Holes to GM and The Cradle were sealed and opened 10 s later by `tools/auto_unlock.py`; 9 new checks (22/56).
- **Goal works:** `BeastDeathHook` (`BossBeastStage3.BossBeastStage3_DeathEvent`) sent "The Cradle Boss" and "GOAL COMPLETE". `BossRoom.BossDeathEvent` never fires for The Beast, so the stage-3 hook is the goal hook.
- **Message box** (0.3.2 placement, first play): user says good, but 5° lower. Default `MessageAngle` now 25.
- **Weapon-part pickup hook found:** `WeaponUnlockItem.OnPickedUp`. Lore pages: `JournalPage.CollectPage` works. Crystal spawn *attempts* seen (`TrySpawnCrystal`) but no crystal appeared (user); the `AugmentCrystalId` enum lists all 36 crystals. No POIs. Beast blood: 5, given at the results screen. Details in `scout-findings.md` → "Evening run".
- After the session: MelonPreferences.cfg set to MessageAngle 25 and Probe false, 0.3.3 (25° default) installed, game back in VANILLA mode, helpers stopped.

## 2026-12-25 — next test prepared (anvil, crystals, POIs, conversations)
- User decisions: **every arrowed conversation is a check** (not just the first talk per NPC); **repairing the Blacksmith's anvil is a check**. User's guess: crystals don't appear until the anvil is repaired.
- Probe retargeted: `ProgressShopBeastBlood.RepairAnvilForCoins` / `OpenSlotBuyForCrystals`, augment slot and augment buy buttons, `AnvilForge.Begin`, donations, crystal spawn/pickup, POI areas, `ExclamationMarkNPC`, `SpeechbubbleNew`, `HomeBaseStoryHandler`, `NpcStoryData`, `KickstarterNpc`. It now logs the object each call ran on (component + GameObject name) and return values, 25 calls per method before throttling.

## 2026-12-25 — late run: new paths, arrowed-conversation hook, Hunter
- New run OG → Maggot Caves → NS → WR → LD → The Cradle, Beast beaten again (no repeat goal). Every new barrier sealed and opened on its unlock (auto_unlock): ID hole, MC side opening, WR hole behind its connector gate, LD hole. 39/56 checks.
- **Arrowed conversations:** `HomeBaseStoryHandler.StoryEventEnded(npcId, bubble)` fires only for story beats (e.g. the Acolyte's "arena" beat, save `story_arena`), not for random chat: that's the check hook. The Hunter was behind a Maggot Caves wall (`startled_*` dialog, save `hunter_visits_maggot_caves`). Horde mode unlocked mid-run.
- User ideas noted in `archipelago.md`: checks for bandit boxes and orbs; Death Link sub-option for quitting a run.
- Anvil still unrepaired (88 coins in the donation glasses); crystals all refused. POI "found" hook still unknown. Details: `scout-findings.md` → "Late run". After the session: probe off, game back in VANILLA mode, helpers stopped.

## 2026-12-25 — user answers after the late run
- **Message box: 25° is "perfect"** (closed). The donation glasses are the anvil fund: 88/90 coins; the user is doing a short Gatehouse run to donate the last 2 (probe on, watching `RepairAnvilForCoins`).
- Gold key: stored in an arm holster, two needed; what it opens is unknown (user: "just a guess for now" that it is connector doors). The user didn't notice a POI on the late run, although the Gatehouse rolled one (a hidden room below ground).

## 2026-12-26 — anvil repaired, POI hook found
- Anvil repair hook: `ProgressShopBeastBlood.RepairAnvilForCoins` (90 coins from the donation glasses). POI found hook: `POIDiskRepresentation.SetFound` (Jail POI, save `poi_<id>`). Beast-blood augment purchases: `BuyAugment` / `OpenSlotBuyForCrystals`.
- Crystals still refused after the repair; the Blacksmith's `anvilunlock` beat repeated without `StoryEventEnded`. User: the gold key's purpose is "just a guess for now". Details: `scout-findings.md` → "Anvil runs". After the session: probe off, game back in VANILLA mode, save watcher stopped.

## 2026-12-25 — decided items moved here from open-questions.md
`open-questions.md` now holds only unanswered questions. What it said about settled topics, kept as it was:

### Design decisions (as of the 0.3.x tests)
**Floors and connectors: decided 2026-12-25 (user explanation), built in plugin 0.2.0, untested.**
- How the game flows (user, matches `gamedata/world/world_graph.json`): **connectors have no boss**. They are extra paths that sometimes skip a boss or lead to other bosses. You start in the Overgrown Gatehouse. Its Entangled Thicket gate leads through the Thicket to a drop into the Sunken Courtyard, skipping the Gatehouse boss. You can visit the Thicket without going on to the Courtyard. If you skip the Thicket, you fight the Gatehouse boss, then either drop to the Infested Dungeon or take the Maggot Caves side opening to the Noxious Sewers.
- **Unlock items (user decision): one per floor and one per connector, no Progressive Depth.** E.g. "Entangled Thicket Connector" and "Infested Dungeon Floor". The start floor has none: 8 floor items + 3 connector items. Item id = `7_780_000 + 200 + floorIndex`; the ids of Progressive Depth (1) and Connector Keys (11-13) are retired.
- The full route map and the apworld logic it implies are in `archipelago.md` → "ADVR route map and region logic".
- This also explains the changelog's "start room + Gatehouse + Sunken Courtyard" generation: the Courtyard is built at run start because the Thicket (inside the Gatehouse) leads to it. It is not a separate starting choice.

**User answers 2026-12-25:**
1. **You can walk back from the Entangled Thicket into the Gatehouse.** A locked Sunken Courtyard can't trap the player.
2. **After the Sunken Courtyard/Sewers boss, both the Forgotten Library and the Whispering Rooms are available** (as the graph says). 0.2.1 asks the game which floor each hole leads to (`WorldGeneratorEvolved.WayDownTargetAt`) and seals each hole on its own. The user confirmed (2026-12-25) that these are **two separate holes**. Untested: whether there are two helpers (one per hole), and whether `ToggleBlockers` on one shuts only its own hole. The next test holds back Whispering Rooms Floor to check this.
3. **Every floor entry is a drop**, including a connector's end into the next floor. 0.2.0 seals a descent helper spawned on the connector when the target is locked. If no helper spawns at a connector end, the BREACH log will show it.

**In-headset messages (user feedback 2026-12-25, updated):** AP text must look like the game's own messages (**same font, text style and background; never other fonts**). It must not sit at the game's popup spot, must be queued (no overlap), and goes **30° above normal gaze** (45° was too high). 0.2.1 uses the game's `ShowMessageInWorld` popup, raised by a prefix on `WorldMessagePopup.InitPopup`. `MessageAngle` is in `<game>\UserData\MelonPreferences.cfg`; the old `HudAngle`/`HudDistance`/`HudFontSize` entries are unused. Untested: whether the game's popup stays where it is put (the log line "message popup placed at ... moved X m" tells).

**Save slot: AP runs may use the user's normal save. Decided by the user 2026-12-25.** AP play advancing their regular progress (quests, unlocks, insight) is fine with them. Achievements are already blocked whenever the in-game console is on. No separate save slot is needed. The plugin's own AP state still lives separately in `<game>\UserData\ADVRArchipelago\`.

**Vanilla play must stay easy (user requirement 2026-12-25).** `py tools/game_mode.py vanilla|ap|status` turns MelonLoader on/off by renaming `winhttp.dll` and moves the AP Lua mod in/out of `ADVR_Mods`. Setting `Enabled = false` in `[ADVRArchipelago]` of `<game>\UserData\MelonPreferences.cfg` makes the plugin inert, but MelonLoader and the probe hooks still load, so vanilla mode is the clean option. The plugin itself has no in-game toggle: ADVR's mods panel only lists Lua mods. A real release needs a friendlier switch, e.g. an in-game toggle or a launcher option.

**Relic checks: decided 2026-12-25**, see `archipelago.md` → Check and item design (first appearance of each relic = AP logo check; relic unlock items; ghost relics until unlocked). Still open: the exact primary relic list; which hook catches dungeon crystal pickups; how to swap a relic's model for an AP logo and show hover text.

**Goal / end conditions (user, 2026-12-25):** the first goal is beating The Beast in The Cradle, not tested yet (the user died in phase 2). The plugin's goal hook (`BossRoom.BossDeathEvent` → "The Cradle Boss") is suspect: `BossRoom.OnBossSpawnedNetwork` never fired for The Beast (see research-log). Use `onPreRunWon` or a Beast-specific death hook instead, and test it with the in-game console (`player invincible true`). **New Game+ should become a selectable end condition later** (user wants it, "we will get to that"). Note that `onPreRunWon` fires before NG+ is entered, unlike `onRunComplete`.

### Resolved decisions
**Inbound channel / client architecture: MelonLoader C# plugin (2026-12-24).** The user proceeded with this after the plugin proof of concept. Rejected alternatives: a companion process with a file bridge (impossible, since Lua has no I/O) and abusing `RoomCreator.ReadAllRoomFilesFromDisk` (untested hack). Cost accepted: players install MelonLoader. History of the decision:
> **How does the AP client get data INTO the game?** (opened 2026-12-24, replaces the sandbox question)
> The sandbox test showed Lua has no file or network access (see Resolved decisions). Data going OUT is solved: the mod writes tagged lines with `logging.Log(...)` and a companion process tails `Player.log`. Data coming IN (received items, checked locations, connection state) has no obvious path. Options to research, roughly in order:
> 1. **C# plugin through a mod loader** (MelonLoader or BepInEx 6, IL2CPP build, Unity 6000.2). A plugin could talk to the AP server directly. The game already ships `websocket-sharp.dll` and `Newtonsoft.Json.dll`. It could also call into Lua or the game's C# objects to grant items. This is the most capable option, but the most work to install and maintain. Need to check: loader support for Unity 6000.2 IL2CPP, whether ADVR has any anti-tamper, and whether players accept a loader install.
>    **Precedent found 2026-12-24:** ADVR already has a small MelonLoader 0.7.x scene on Thunderstore (the r2modman and Gale mod managers both support the game). The best examples are **ArcadeMovement** (adds sprint/dash and two relics to the item pool from C#; ~830 downloads; source: https://github.com/JarrettOneSource/ArcadeMovement) and **ItemRarityColors** (visual only; source: https://github.com/JarrettOneSource/ItemRarityColors), both by GenericMods and last updated around 2025. **Tested 2026-12-24: MelonLoader 0.7.5 itself works on ea0.1.11.2.** ArcadeMovement fails only because it targets the old `Assembly-CSharp`; the game's code is now `ADVR.dll`. Option 1 is viable. **Our own plugin (`plugin/APClient`) works:** it reads player state and Harmony-hooks game methods in-game. **Recommendation: build the AP client as a MelonLoader C# plugin** that talks to the AP server directly, with Lua only where it's handy. That makes the companion process unnecessary. Waiting on the user to confirm the cost: players must install MelonLoader. No existing ADVR mod does networking, chat integration or randomizing, and there is no ADVR Archipelago project anywhere. Other AP randomizers for Unity games (Nine Sols, Lunacid, ULTRAKILL) are C# loader plugins, the usual pattern.
> 2. **Lua-callable game functions that read disk.** `RoomCreator.ReadAllRoomFilesFromDisk(folderName)` is exposed to Lua. If the folder is arbitrary, the companion could write data shaped like a room file and the mod could poll it. This is a hack, but needs no loader. Test it next.
> 3. Anything else in `lua-definitions/library/` that reads mod files at runtime (language CSVs are only read on reload, so not useful mid-run).


**Lua sandbox: no file or network I/O. Confirmed in-game 2026-12-24** (ea0.1.11.2, WattleScript). `io`, `require`, `load`, `loadfile`, `dofile` and `loadstring` are all nil. `os` exists but only has `os.time` (`getenv`/`execute` are nil). `string`, `table`, `math`, `coroutine`, `bit32`, `json`, `package`, `print` and `_G` exist. Note that **`type` is NOT Lua's `type()`**: ADVR binds the C# `Type` class to that name, and calling it errors. The extension's API definitions show no HTTP, socket or file API. So a file-polling bridge cannot be written from pure Lua. See the new open question above.

**Multiplayer design — confirmed 2026-08-01.** The client will be built fully **remote-items** from the start (never locally-implement item placement). Archipelago's built-in same-slot coop (see `archipelago.md`) then covers both target scenarios for free:
- Standard AP multiworld: each ADVR instance = its own slot/client.
- ADVR's native co-op: each physical co-op player runs their own client bridge, all connected to the same AP slot; the server syncs items/checks between them automatically via `ReceivedItems` and `RoomUpdate → checked_locations`.
Tradeoff accepted: no offline solo play without an AP server connection — user confirmed this is fine, not a requirement.

### Access notes (friction, not blockers)
- `ancient-dungeon-vr.fandom.com` returns HTTP 402 via the WebFetch tool in this environment — full-page fetches fail. WebSearch snippets work as a partial substitute. Full pages need manual browser review.
- `erthu.de/modding_docu.html` is a JS single-page app — WebFetch only sees the nav shell. Needs manual browsing to extract the class/function/event reference.

## 2026-12-26 (afternoon): ghost test build, relic names, AP logo art
User is playing vanilla with friends, so nothing was installed: MelonLoader stays off and the game's
`Mods\` folder still holds 0.3.3. Plugin **0.3.4** is built in `plugin/APClient/bin/Release`.
- **Relic name on grab** (user request): the relic pickup hook now shows "Grabbed relic: <name> (<id>)"
  before the floor check message, so a test can tell which relic sent "Infested Dungeon Relic 2".
- **Ghost test** (user request, `Ghosts.cs`): every potato and ~50% of relic ids (decided per launch,
  logged) become see-through and ungrabbable. Relic models are made by `ItemCreator` (fields `sprite`,
  `sourceMaterialTransparent`, `_isTransparent`; method `SetTransparent(bool, alpha)`), which extrudes
  the relic's sprite into a mesh; food has no ItemCreator, so its materials go through
  `ScryingGlassItem.SetMaterialTransparent`. Blocking: `isGrabbable`/`canBePutInInventory` = false plus
  prefixes on `ItemUpgrade.OnGripStart/OnUseStart/PickUpUpgrade`, `ItemBase.OnGripStart`,
  `BaseInteract.GripStartAfterAuthorityGained` and `ItemFood.Eat`; the grab outline getters return
  false. A blocked grab shows "Locked: ..." and logs which hook stopped it. Untested.
- **Food types** (`ItemFood.FOOD_TYPE`): APPLE, POTATO, STEAK, DRAGONFRUIT, YAM, BEET, PLUM, PEAR,
  ORANGE, CHICKEN, ACAI, CHEESE. User idea: food unlocks as AP items, ghost food until unlocked.
- **AP logo art:** no repo of 3D or voxel Archipelago logos was found (web search, and the main repo's
  file tree has no model files). What exists in https://github.com/ArchipelagoMW/Archipelago:
  `data/icon.png` (512 px six-circle icon, CC BY-NC 4.0, © 2022 Krista Corkos and Christopher Wilson),
  `worlds/factorio/data/mod/graphics/icons/ap.png` (128 px shaded version), and game-specific pixel
  versions (`worlds/lufia2ac/basepatch/ap_logo/`, `worlds/cv64/data/ap_icons.bin`, both CC BY-NC
  derivatives). The website wordmark (`WebHostLib/static/static/branding/`) is all rights reserved.
  ADVR relic sprites are 23x23 (179 of 198 item PNGs) and `ItemCreator` extrudes them into blocks,
  so a pixel logo should give the blocky 3D relic for free.
- **No generated art (user, same day).** A script-drawn 23x23 logo was made and then deleted at the
  user's request: use only human-made art, i.e. the AP project's own logo files, and credit them in
  the release readme.
- Build switch: `-p:Deploy=false` skips copying the DLL to the game.

## 2026-12-26 (later): 2D AP logo on relics, 0.3.5 installed
- **User decision:** use the official 2D AP icon in place of a 3D logo for now; no generated art.
  `Logos.cs` hides the relic's MeshRenderers (under `ItemCreator`) and adds a child "AP Logo" with a
  SpriteRenderer (icon loaded from the embedded PNG via `ImageConversion.LoadImage`, 0.22 m wide),
  turned to face `Camera.main` every LateUpdate. The relic stays grabbable. The game uses URP
  (`Unity.RenderPipelines.Universal.Runtime`); if the default sprite material is unsupported, the code
  falls back to `Sprite-Unlit-Default` / `Sprites/Default` and logs the shader used.
- Relic looks per id per launch: ghost 33%, logo 33%, normal the rest (`Ghosts.RelicLook`).
- **Installed for testing** (user allowed it): `game_mode.py ap`, plugin 0.3.5 copied to `Mods\`.

## 2026-12-26 (test of 0.3.5, user in headset)
- **Worked:** ghost relics (Bloodshot Eye, Gambler's Mark on a boss pedestal, Heartstring Harp): see-through
  and can't be taken; the block that fired was `ItemUpgrade.OnUseStart`. Normal relics fine. **2D AP
  logo works** (`Sprites/Default` shader, 512x512 icon): visible, grabbable, also bought in a shop
  (Jade Turtleshell). Potatoes see-through and ungrabbable; no "Locked" text for them because
  `isGrabbable = false` stops the grab before any hooked method runs (real AP play will want the
  message: find an earlier hook). Relics can repeat in a run (Beloved Keepsake twice); looks are per id.
- **Bug, fixed in 0.3.6 (not yet tested):** a ghost relic in a shop could be paid for (coins taken)
  but not taken. Buying goes through the counter's `BuyItem.TriggerPressed_BuyItem` (VR) /
  `TryBuyFromMockController` (flat), which charge before the relic's own code runs; 0.3.6 blocks both
  for ghosts.
- **User feedback:** no relic ids in in-game messages (0.3.6 shows names only; ids stay in the log).
- **Gold keys answered:** they open the **Scorched Archives gate** (`ConnectorGate`): lock 0 takes the
  Noxious Sewers gold key, lock 1 the Sunken Courtyard one. **The Hunter** (`DiggingAdventurer`, an NPC
  you talk to) waits there and uses carried keys on dialogue end (`gate.UseCarriedKeys()`;
  `gamedata/speechbubbles/speechbubble_hunter_scorched_archives.lua`). He also has bubbles in the
  Entangled Thicket, Maggot Caves and Whispering Rooms; following him is the quest `the_hunter`
  (`player.HunterTrailProgress/HunterTrailGoal`, unlocks NG+). The AP connector item opened the gate
  without keys (`ApplySaved(ALL_BROKEN)`), via auto_unlock.py, as designed.
- **Crystal pickup answered:** an augment crystal from a challenge chest (Luminous Depths) fired
  `SpecialEventGraph.CollectCrystal(AugmentCrystalId id, bool duplicateAllowed)` with
  `ChallengeChestCompleted`, duplicateAllowed=False (scout line `AUGMENT_CRYSTAL`). **Every crystal has a
  fixed `AugmentCrystalId`**, so each can be its own check: 16 floor crystals (`<Floor>1`/`<Floor>2` for
  OG, ID, NS, SC, FL, WR, GM, LD); 9 event crystals (ChallengeChestCompleted, KilledMadMerchant,
  WonJackpot, DestroyedGoldenPot, KilledChestMimic, PitFriend, RodentCache, DestroyedCrate,
  DestroyedPot); 8 delve crystals (`<Name>Delve`, Soul Delve section, disabled); NewGamePlusOne/Two/Three
  (after the goal); ArenaVeteran (horde).
- **Bug, fix in 0.3.6 (untested):** Catgut Mesh came out of a **locked (key) chest** in the challenge
  room, which the user opened by accident with an arrow during the challenge (not the challenge chest,
  which gave the crystal; user correction). It was ghosted (ungrabbable, "Locked" shown) but stayed
  opaque. Guess: the chest's relic reveal left `ItemCreator._isTransparent` set on a solid model, so
  `MakeGhost` skipped `SetTransparent`. 0.3.6
  remembers the material it applied (pointer + renderQueue) and re-applies when either changes,
  logging the material and queue ("ghost look re-applied ...").
- **POI:** Hot Springs (Luminous Depths) logged as `POI_FOUND_FIRST ld_erthu_poi_hot_springs insight=8`.
- **End of session:** beat The Beast again (`BossBeastStage3` death hook fired; goal already done), then
  `RUN_COMPLETE`/`RUN_WON`. The Hunter waits at the end of the run (talked to; no scout line, his
  bubbles aren't hooked). Back home: talking to the Acolyte unlocked **hard mode** (`NPC_STORY_ENDED
  acolyte`; the unlock itself isn't logged, probably a save flag; idea: hard mode as an AP option or
  goal). The augment slot purchase and a beast-blood knife augment aren't in the scout log (no hooks
  on `ProgressShopBeastBlood.OpenSlotBuyForCrystals` / `..._ButtonEquipAugment.BuyAugment`; the
  Probe found those earlier) but **the save shows them** (Slot_2, session start `.bac` vs end):
  `swordknife_augment_slots` null -> 3 slots, slot 3 `isBought: true` with augment `double_edged`;
  `achievedProgress` + double_edged, introspecd, magnetic_aesthetic, business_senseless;
  `player_beast_blood` 0 -> 2; `crystal_augments_found` [] -> [1] (1 = `ChallengeChestCompleted`, the
  chest crystal; so this key records crystal ids, a second way to detect them); `augment_crystals`
  0 -> 0 (picked up, then spent on the slot). Story flags set this session: story_hardmode (Acolyte),
  story_augmentshop, story_blacksmith_augment_crystal_introduction, first_augment_crystal_story,
  story_tome, story_tome_dialogue; 3 `NPC_STORY_ENDED blacksmith` lines match the Blacksmith's arrowed
  talks around the slot purchase. Next scout build: add hooks for the slot and augment purchases.
- Afterwards 0.3.6 was installed to `Mods\` and the game switched back to vanilla.

## 2026-12-26 (evening): first-pass scope decided
User decisions, written into `archipelago.md` → "First pass scope": goal Beat The Beast once; nothing
gated behind a Beast win counts; fresh save slot per seed (replaces "AP may use the normal save");
first apworld = floors, bosses, relics, quests, POIs, NPC talks, weapons/crystals, bestiary, food (no
lore pages); start with 1 heart container, up to 5 permanent ones as items. Next: a "Beast win" tab in
the shared sheet, one row per candidate check, pre-filled Prior to / After Beast win.

## 2026-12-26 (night): "Beast Win" tab in the shared sheet
`tools/beast_availability.py` reads the game's quest/relic/bestiary/POI data plus hand-made rows and
writes `data/beast_availability.csv` (563 rows). Uploaded as tab **Beast Win** (sheetId 3001) of the
"ADVR Archipelago" sheet: Category, ID, Name, **Beast win** dropdown (Prior to / After Beast win,
pre-filled), Confidence dropdown (Sure / Unsure), In first pass, reasoning, Notes column for the group.
Counts: 518 Prior / 45 After; 94 rows Unsure (mostly beast-blood augments, aberrant
enemies, crystal events, late NPC talks, Exotic foods). Quest rule: After if the quest lua uses
onRunComplete / TotalWins / hard mode / NG+ / HunterTrail, or needs an After quest first.
Confirmed with the user: mosquito_bite ("What lies below") needs no win (it fires on entering
The Cradle; the Quests tab had it as after-beating-the-game); The Rift is After. The Quests tab's
Difficulty is a tier, separate from needing a win: the_caretaker and the_road_less_traveled are
Difficult AND need a win (onRunComplete), so they are out for now. Heart containers are items, not rows. If the tab and the CSV
drift, the tab (group-edited) wins; regenerate the CSV only for new game data.

## 2026-12-26 (night): Soul Delves blocked (plugin 0.3.7, untested)
User: Soul Delves are complicated, so players get no access to them in the first pass. How delves
work: 8 challenges in `gamedata/challenges/*_delve/*.lua` (ChallengeDiskRepresentation: insight
reward, allowed weapon, crystalAward). They start only from the Seer's run screen `SeerUI` (its own
UIPrepareBase; normal runs use another screen). During one, `GameHandler.GetCurrentGameMode()` is
`GameMode.Challenge` (also `GameHandler.IN_CHALLENGE_RUN`). Completing one sets `Completed`, which the
quests Lost Soul / Laid to Rest / Unsealed Souls count in the home base. `SoulDelves.cs` (on whenever AP
mode is on): skips SeerUI.StartRun, SeerUI.SetSelectedChallenge, ChallengeUIEntry.OnClick,
ChallengeInterpreter.RegisterSelectedChallenge (non-null), CompleteChallenge and TryAwardCrystal; shows
the Seer screen's own locked panel (`lockedMultiplayerBackground`/`Text`) with "Soul Delves are disabled
in Archipelago."; and if a delve run is active anyway (co-op host, old save) `Checks.Send` ignores all
checks until it ends. Built and copied to Mods; not yet seen in game.

## 2026-12-26 (late night): group review of the Beast Win tab done
The user went through all 94 Unsure rows: all now Sure; 57 rows moved to After Beast win to keep them
out of the first pass even where they don't truly need a win (all beast-blood augments and gems, the
blacksmith augment-shop talk, Seer intro talk, the 8 delve crystals, delve quests Lost Soul / Laid to
Rest, the 3 relics from Horde/delve quests, Restless Soul). Claude then rebuilt "In first pass": Yes /
No (after Beast win) / No (left out for now: the group's moves, also noted in column H) / No (goal) /
No (Horde) / No (Soul Delve) / No (Not a Check), as a dropdown; rows not in the first pass are greyed.
Result: 431 rows Yes (relics 148, bestiary 102, quests 65, crystals 25, POIs 17, NPC talks 14, augment
slots 12, food 12, floors 11, coin augments 9, bosses 8, weapon parts 6, gold keys 2). Snapshot of
the reviewed tab: `data/beast_win_reviewed.csv` (source for the apworld's location list; the generated
`data/beast_availability.csv` is only the pre-review first pass).
Open: "Blacksmith: accessories" talk is still Yes although every gem is out; Seer-ious Work (unlocks
the Seer, before a win) stays a quest check while the Seer intro talk is out.

## 2026-12-26 (late night): some Horde (arena) checks in the first pass
User: include the Arena Veteran crystal, beating arena mode, and unlocking arena mode; not the 750-score
quest (too hard). Sheet (In first pass = "Yes (Horde)", a new dropdown value): Mock the Cradle ("Survive
the Arena until the Beast's Cradle" = beating arena mode, `game.IsInArenaMode()` and currentFloor ==
THE_CRADLE on room entry) and its relic Jousting Lance (back to Prior), the Acolyte's arena talk, and
ArenaVeteran (`ArenaManager.TrySpawnArenaVeteranCrystal(bool pLeadsToNewGamePlus)` after enough waves).
The arena itself comes from The Bestiary quest (45 unique kills), already a check. Still out: Ride the
Waves (arena score 750), the 16 arena curse relics. 435 rows now in the first pass.
Code: arena mode moves game.currentFloor along with the waves, so `Checks.Send` now ignores every check
while `GameHandler.GetCurrentGameMode() == GameMode.Arena` (floor/boss/relic/goal must not fire there);
arena checks will be let through by name once they have hooks. Built (0.3.7), not yet seen in game;
Gates (floor barriers) in the arena still unchecked.

## 2026-12-26 (night): first full build (apworld 0.1.0, plugin 0.4.0), not yet played
Built after the user's go-ahead ("make these new things and checks ... Nothing ever gets deleted
progress wise"). Design and file map: `archipelago.md` → "First build".
- **Sheet judgment calls while building** (to confirm with the group): `grand_hunt` and
  `achievement_the` left out (not real first-pass quests); "Blacksmith: accessories" talk left out
  (every gem is out); augment slot 4 of each weapon added (the game has 4 per weapon: 16 slots);
  the Hunter's Scorched Archives talk skipped (option A bypasses the gold-key route).
- **Quest scripts read** (`gamedata/achievements/*.lua`) for the rules: Un-Parry-Leled needs the
  Forgotten Library's possessed armor; Overstuffed = one food of each of 4 tiers in one delve; Hale and
  Hearty = MaxHealth ≥ 10; Dentist's Delight / Fine Dining = golden food / golden dragonfruit; Itsy Bitsy
  = scale < 0.75 (Contracting Orb); UR2OP = 3 tier-3 relics in one delve; Reliquary Carry = 30 pickups
  in a run; They Belong in a Museum = 500 relics; Second Sight = Scribe's Annex + Scribe's Monocle;
  Grand Cartographer = a POI on every floor; predecessor chains from `achievement.predecessors`.
  Max-health relics: Charm of a First Love (+1), Dowry Chest (+2), Heavy Yoke (x2).
- **Client library:** Archipelago.MultiClient.Net needs Newtonsoft.Json, which clashes with the game's
  own copy under MelonLoader, so the plugin has its own small client (`ClientWebSocket` + System.Text.Json).
  Tested against a local AP 0.6.7 server with a console harness (scratchpad `nettest`): connect, data
  package, items (11, then 399 after the goal's auto-collect), LocationChecks, StatusUpdate goal,
  reconnect with the full item list again. The server asked for compression: permessage-deflate on.
- **Game facts found:** `PlayerLiving.Insight` has no setter (so "10 Insight" stays out of the pool);
  progress (augment) ids in the save are plain (`achievedProgress: ["tethered_bolt", ...]`) and
  "viscous_coating" exists in three shops; `NPC_STORY_ENDED` gives the npc ids `acolyte`/`blacksmith`
  (the talk keys match); `GameMode` = Unknown / RegularDungeon / Arena / Challenge.
- **Weapon parts:** the plugin no longer writes weapon state; `WeaponComboDiskRepresentation.IsUnlocked`
  follows the part items, while the save's pickup counts stay vanilla so parts keep spawning. Logic
  changed to match: part pickups need floors only, using a weapon needs its items.
- **Checks:** apworld tests (48) and AP's general tests pass (only the sparse checkout's missing
  WebHostLib file fails); item links needed `logic_items` computed lazily (group worlds skip
  generate_early). 20-30 seeds each for default / Hard / Short / an edge YAML, and 5-player mixes.
- Plugin 0.4.0 copied to `Mods\` (game left in vanilla mode).

## 2026-12-26 (night): floor logic audit, grind quests, insight
- User asked whether floor-specific checks follow the route there. They do: bestiary, POI, floor crystal,
  boss and Hunter checks sit in their floor's region, which needs its unlock, a full route of unlocks and
  the hearts for that depth. New tests cover it (Forgotten Library example; nothing past the Gatehouse is
  reachable with no items). Relics stay in the Gatehouse: every relic pool (shop, pedestal, chest, boss,
  SPECIAL = sacrifice statues and secret rooms) exists from the first floor; the 6 Heart relics need
  Acolyte insight upgrades (Willful Hearts after Devilish Deals; Volatile Heart via Honeypot / Dilemmatic
  Pedestals) or the Scribe's heart table, and stay rare (excluded by default).
- **Decision (user):** the 10 long counter quests that work on any floor (Ceramic Panic, Master of
  Unlocking, Wanderlust, Grand Spammed, Double or Nothing, Attics Anonymous, Errant Entrances, Surprise!
  Teeth!, Shiney Slimey, Mind If We Pop In?) need 4 reachable places (Gatehouse and connectors count).
- **Insight in vanilla:** paid on the game-over screen (death or win) for what was new that run: journal
  pages, relics taken for the first time, bestiary entries, POIs (3-8 each, `poi.insightOnFind`), weapon
  parts; plus quest rewards "insight:N" (A Modest Offering 10, Mosquito Bite 25, The Door 25). Saved as
  `player_insight`. AP items never give insight; see open-questions for the relic timing and "10 Insight".

## 2026-12-26 (night): insight from items only, insight board both ways
User: killing a creature sends its check but pays no insight; insight comes when its entry is received.
"Doing things in game for the player never gain the player insight in the vanilla way. All insight given
should come from checks given, whether that is something like POI: xxx or Bestiary: xxx or extra checks we
add in like +10 Insight injections. The Insights board will have checks on it. Not readable until they are
normally able to be seen in game." Board purchases cost their normal price; the next opens after buying the
one before. Design and code: `archipelago.md` → "First build" → Insight. Found on the way:
- The Acolyte's 24 upgrades (`progress_shops/acolyte/*.lua`) gate a lot on a fresh save: POIs need A Point of
  Interest (the sheet said so; the logic had missed it), orbs (Orbs Galore removes orbs from every drop table
  and zeroes Alchemist's Mark otherwise), steak and dragonfruit (Exotic Delicacies; otherwise they spawn as
  potatoes), the other foods (Gourmet Selections), golden slimes, golden pots, slot machines, statues, secret
  rooms, the Heart relics. Hidden milestones `prog_X_unlocked` complete on buying X or in the home base when
  `IsBought` (prog_jackpot_junction_unlocked.lua) and open quests like Jackpot! → You Have a Problem →
  Double or Nothing.
- Insight sits in the save as `player_insight`; `CachedSaveValue.Get` re-parses when the raw value changes.
  Bestiary amounts are `EnemyRegistryEntry.insightOnFind` (runtime only; `GameHandler.enemyRegistry`).
- Volatile Heart (no pool, an ethereal-heart variant) marked uncertain.
- Tests 64 + AP general green; default/Hard/Short/edge/no-quest seeds and 5-player mixes generate. The
  no-quest pool fits its insight with 20 × "25 Insight" + 8 × "10 Insight".
- User then: board checks within the first 1-2 purchases may hold anything, deeper ones filler. Done with
  a counted-insight rule (58) and a plugin purchase guard (archipelago.md → Insight). 65 tests green.

## 2026-12-26 (late): first live test (apworld 0.1.0, plugin 0.4.0 → 0.4.1)
Local server from the user's own AP 0.6.7 install (apworld in `custom_worlds`, seed
80459008995873049984, slot "ADVR", defaults), empty save slot 2. Seed, server save and spoiler kept in
`<game>\UserData\ADVRArchipelago\test_server_2026-12-26\` (slot 2 is bound to it). Items sent on demand
with `tools/ap_send.py --server` (admin `/send`). 53 checks done. Worked:
- Binding (backup, "belongs to this seed"), connect (wss refused → ws), scouting, 1 heart at start, 2
  after a Heart Container (also +1 mid-run), talk checks, bestiary, quests, weapon parts, logo relic
  grab, ghost relics, unlocked potatoes, relic re-roll keeps the logo, floor barrier blocked, crystals,
  coins/heal/both traps mid-run, received insight items, board purchases → checks, early-board guard
  (never needed to refuse), "Received X (+N insight)" messages.
- Shop logo relics (0.4.1): paying works, unaffordable refused by the counter, then ghost.
Found and changed:
- **Insight isn't stored:** `PlayerLiving.Insight` = insight earned from discoveries - prices of
  upgrades whose `IsBought` is true; `player_insight` in the save is never read (board showed 22 - 3 =
  19 while the save said 49; slot menu -73 = 22 - 95). Plugin now answers the getter (no more save
  writes), but the board still shows its own number: see `open-questions.md`.
- Hover "???": `IsUnlocked` asked outside raw mode (fixed). Insight board check text and logo relic
  names show the check's item (user request; Scouts.cs).
- User decisions: shop AP relics cost their price; logo first even when owned; Hunter checks out for now
  (false trigger); a "+20 home base coins" item later; enemy insight: 1 each, bosses 5, Beast 15 (now
  in `data/bestiary_insight.json`, 144 in all).
- The vanilla Acolyte opens the board after the first run (talk "Insight Shop").

## 2026-12-27: second live test (plugin 0.4.1), then plugin 0.5.0 / apworld 0.2.0
Slot 2 on the kept seed, server restarted mid-run for the reconnect test. 90 checks done in all. Worked:
- Insight board (0.4.1 takeover): number, hover, purchases → checks ("insight board worked perfect").
- Reconnect: server stopped, POI: Abandoned Storage done offline, server back → the plugin reconnected by
  itself (~1 min: back-off cap 60 s, now 20 s), sent the kept check, the item arrived. Nothing lost.
- POIs spawn (Abandoned Storage, The Breach); floor reach checks (Maggot Caves, Noxious Sewers); logo
  relics in the dungeon (grab → check, leave or take); shop logo relics cost coins and send the check.
- **Broken:** the weapon lock. After the vanilla third crossbow pickup and the Blacksmith's crossbow talk,
  Crossbow & Dagger was selectable and played with 0/3 part items: the prep screen doesn't ask the patched
  `WeaponComboDiskRepresentation.IsUnlocked`. 0.5.0: the button refuses (`RunPreparationUI_ButtonSelectWeapon`)
  and a locked combo is swapped for Sword & Knife where a run applies it.
- Buying an owned logo relic in a shop sent the check and then took the relic with the same press. 0.5.0:
  1 s pause after a logo is found, a second grab takes it.
User decisions:
- Text: dungeon checks say only whose item ("Bob's item"); home base ones (board, coin augments) name whose
  item, with the item as description; no progression/useful/trap words.
- Bestiary and POI entries pay 4 × the game's amount (948 in all, more than the board's 673).
- "10 Insight" and "20 Coin Donation" (first called "20 Home Base Coins"): YAML counts, 0-10 each (0 turns
  them off), default 5; not in the random filler. Slow Trap 30 s (was 15). Test traps next.
- Cleared Out needs Business Sense(less) + 4 places; Big Spender and Deep Pockets 4 places.
Tests 67 green; 57 solo seeds (default, Short, Hard, no quests, edge, insight/coins 3/10, 10/3 and 0/0)
and 5 multiplayer seeds generate, no warnings.

## 2026-12-27: logic review sheet (not reviewed yet)
- Rules now carry their own text: `apworld/ancient_dungeon_vr/logic.py` defines `Rule` (function + text,
  combined with `+` and `|`); `rules.py` and `regions.py` build every rule from it and the world keeps
  `rule_texts` / `rule_groups`. Same spoilers as before on seeds 900-902 in 5 configs; 67 tests green.
- The early insight board rule reads `Insight>=58`: 58 is the total price of the five board checks in
  the first two purchases. Counted insight = "10 Insight" items first, then the best-paying entries.
- `tools/logic_review.py --ap <AP source> --out <folder> [--seeds 20] [--first-seed 1000]` (run with
  the AP venv's Python) writes `logic_review.json`: locations, regions with minimal item sets (DNF),
  items, groups, and each check's sphere / progression flag in each seed.
- The shared sheet got six Logic tabs from it (seeds 1000-1019, default options). Health checks all 0
  (no filler-only check held progression, every item a rule names is progression, every progression
  item is used). Goal sphere mean 6.3 (2-15); deepest: Quest: Reliquary Carry 12.1, augment slots and
  augments about 9; 191 checks open at sphere 0. Difficult Quest rows have no samples (option off by
  default). **The user still has to review it** (Review columns); nothing marked yet.

## 2026-12-27: logic review answers → apworld 0.3.0, plugin 0.5.1 (built, not played)
The user found the sheet too much to go through ("on a glance things looked correct"), so Claude listed
the rules it doubted and the user answered:
- **Golden food is very rare:** Dentist's Delight, Fine Dining and Itsy Bitsy (Easy, but it only shows
  after Dentist's Delight) are filler only.
- **Easy quests behind a Difficult one:** Untouchable Trek (after The Anosmic, no-damage Sewers) is filler
  only. Scan of the board order: the others are fine (Hale and Hearty after Feed the Friend needs only
  items, user: keep; A Pact Sundered / A Vow Forsworn after A Contract Breached is just part pickups).
- **Mimics are common** (Surprise! Teeth! stays; the Mimic bestiary check is no longer "rare").
  **Mad Merchants are easy to get** (Crush Capitalism stays normal).
- **Hearts:** floor 3 needs no Heart Container, Mines/Luminous 1 (2 hearts), The Cradle 2 (3 hearts).
- **"Buy 5 augments" quests** (Merciless Killer, Eldritch Mage, Holy Champion, Savage Soldier) removed:
  only 9 augments cost coins (Crossbow 3, Flail 3, Sword 2, Tome 1), the rest beast blood (cheapest:
  Crossbow 4, Flail 6, Sword 8, Tome 11 blood; a win gives 5), so they need the Beast beaten.
- **Augment slots:** the user disliked the 22-crystal rule. Sword and Crossbow slots (and their 5 coin
  augments) can hold anything with 10 crystals; Tome and Flail slots and their 4 coin augments are filler
  only. New plugin hook `Slots.cs` (prefix on `ProgressShopBeastBlood.OpenSlotBuyForCrystals`) refuses a
  Tome/Flail slot that would leave fewer crystals than the unbought Sword/Crossbow slots cost.
- **Bestiary Clarence and Arcane Rift** are POI-only creatures of POIs that don't always spawn: now rare.
- User confident that buying a logo relic counts for Big Spender. Quest checks go out when the game marks
  the quest done (`AchievementDiskRepresentation.Unlock`, usually mid-run), not at the board.
- Found while doing it: removing the Hunter talks had freed ids 7776009-7776011 (used in the 0.1.0 seed).
  `build_ap_tables.py` now keeps `RETIRED_LOCATION_IDS` (those three and the four removed quests) out of
  reuse; `REMOVED` and `FILLER_ONLY` hold the new decisions.
- Result (before the next entry): 440 locations; 69 apworld tests green; 20 seeds (1000-1019) fill. Mean spheres: Sword slot 1
  3.1 (was ~9), Crossbow slot 4 6.7, Library 3.9, Mines 4.8, Cradle 6.1. The six Logic tabs in the shared
  sheet still show the 0.2.0 rules. Plugin 0.5.1 also accepts 0.2.0 seeds.

## 2026-12-27: more answers, weapon parts from the game files
- **Weapon parts don't need the POI upgrade.** The parts come from a scrying-glass event
  (`SpecialEventGraph.GetPotentialWeaponUnlock`, object entries `crossbow_in_poi`, `tome_in_poi`,
  `flail_in_poi`, `accessories_in_poi`: "in_poi" is only a name). On a fresh save with no insight
  upgrades (scout 2026-12-25 17:21) the game offered `crossbow_in_poi` in the Gatehouse and it was picked
  up. Scout logs, offers per floor: crossbow OG, SC, FL; tome FL, NS, WR, ID; flail LD. One weapon at a
  time (the tome was offered only after the crossbow's 3 parts). Each weapon has `AllowedFloors`
  (`WeaponPartSpawnData`, built in code); int arrays of floor values in global-metadata.dat suggest
  [ID, OG, NS, SC, FL, WR] (crossbow?), [FL, WR, ID, NS, SC] (tome?), [ID, NS, SC, GM, LD] or [SC, WR, LD]
  (flail?). The logic only uses floors seen, so it's safe; plugin 0.5.1 logs the real table once.
  DUNGEON_FLOOR values: OG 1, SC 2, ET 3, ID 10, NS 11, MC 12, FL 100, Sealed Apocrypha 101, WR 102,
  SA 103, GM 1000, LD 1001, Cradle 10000.
- User answers: side openings (Gatehouse → Maggot Caves, Library → Scorched Archives) are always there;
  Jackpot! is medium, fine; Orb Some Trio very easy, Insistent Demands a bit harder, both fine; The
  Gatekeeper/Delver/Librarian stay as they are; Talk: Blacksmith - Augment Crystals may hold anything.
- **Seer-ious Work** removed (it belongs to the Soul Delves; user). **The Medium** is in The Séance (user;
  the POI always spawns): a normal check now. Found in the floor files: **Noxious Sprig** in The Bog (all
  three layouts; The Bog always spawns): Noxious Sewers, normal. **Invincibility Tome**: a few room
  layouts in Infested Dungeon, Forgotten Library and sealed rooms of GM/LD: Infested Dungeon, rare.
- Arena-only scan of every bestiary check against the floor files (`*.roomdump`, POI `.room`): the only
  creatures missing outside Arena rooms that the game doesn't spawn in code are the Healing Tome (Arena
  rooms only) and the Deranged Adventurer (Arena encounters only; a boss, so maybe picked in code too).
  Both stay filler only until the user says whether they've seen them outside the Arena.
- 439 locations; 69 tests green; plugin rebuilt with the new table.
- Follow-up: the **Deranged Adventurer** is the Gatehouse's second boss (sound `BOSS_OG_DERANGED_ADVENTURER_*`;
  first live test 2026-12-26: King Slime at 22:38, the Deranged Adventurer at 22:50 on the fresh AP save, no
  Beast win). Now a normal check. **Healing Tome** and **Aberrant Glow Slime** removed (user), with their
  Bestiary Entry items; ids retired (`RETIRED_LOCATION_IDS`, new `RETIRED_ITEM_IDS`). Volatile Heart stays
  (user: blocked by The Savant). 437 locations, 323 item kinds; 69 tests green.
- **Volatile Heart** no longer uncertain (user): its rule asks for The Savant's chain (`rules.py`
  `RELIC_AFTER_QUEST`; the_savant.lua `achievement.unlocksItem`). Still luck-based like every relic find.
  How it spawns stays unknown (no pool, weight 0, `RegisterEtherealHeart`; Willful Hearts' reroll list
  names only the five other hearts). Nothing is marked uncertain any more. 70 tests green.
- **Shared sheet updated** (user asked): Beast Win (augment quests, Seer-ious Work, Hunter talks, Healing
  Tome, Aberrant Glow Slime → No; notes on Volatile Heart, Deranged Adventurer, Invincibility Tome,
  Noxious Sprig, The Medium), Quests notes (filler only, removed), the six Logic tabs from apworld 0.3.0
  (7 rows and 2 items gone, 44 rule/holds cells, 6 regions, new 20-seed samples; the Guide's counts match
  a local recount: 438 rows, goal mean sphere 5.6, 0 filler-only checks with progression).
  `data/beast_win_reviewed.csv` refreshed to match (tables unchanged, 437 checks).

## 2026-12-27 (evening): third live test (plugin 0.5.1 → 0.5.2, apworld 0.3.0 → 0.3.1)
Two seeds on the local server, save slot 3 (`Slot_2`), files in
`<game>\UserData\ADVRArchipelago\test_server_2026-12-27\`: seed 69990047568167113118 (apworld 0.3.0,
trap_chance 20, DeathLink; an unplayed seed without DeathLink in `unused_seed_no_deathlink\`) and
`seed2\` 78166249777933726650 (apworld 0.3.1, the same plus Give Up Counts off). Saves backed up in
`save_backups\manual_2026-12-27_*`. Items and deaths sent with `tools/ap_send.py --server` and the new
`tools/deathlink.py` (send / watch; watch logs to `UserData\ADVRArchipelago\deathlink_watch.log`).
- **Worked:** binding message; traps (Slow 30 s, Damage half a heart; a second Slow restarts the 30 s,
  doesn't stack); ×4 entry insight; coin donations (home base); shop price signs and the board's "Your
  item" text; coin augment text; logo relics (first grab only checks, second takes); relic and food items
  unlocking the ghost at once (Hummingbird Feather, Apple); weapon lock at run start ("(locked: 0/3
  parts)"; user: not the prettiest, fine); POIs only after "A Point of Interest" (none in seed 2's runs);
  insight counts (all from items); Blacksmith talks mostly fine.
- **DeathLink:** received in a run (message, death, no echo); ignored at home base; real death and Give
  Up both sent. User then (all built in 0.5.2 and played on seed 2): home base shows the message, "(Not in
  a run: you live.)"; the player is told their death was sent; Give Up can be turned off (apworld 0.3.1
  `death_link_give_up`, default on) and was not sent with it off (`Inventory.EndRun`/`ConfirmEndRun`
  hooks; the first try with a `[HarmonyPatch]` attribute on a nested class never fired); closing the game
  mid-run never sends one.
- **User changes, built in 0.5.2:** trap messages twice as long (8 s); all AP messages 5° lower
  (MessageAngle 20); no purchase is ever refused (insight early-board reserve and the Tome/Flail slot
  reserve removed; checks and rules unchanged; `Slots.cs` deleted); the anvil's coin count redraws when
  donation coins or crystals change (`ProgressShopBeastBlood.UpdateCurrencyAmounts`); the check counter
  uses the seed's own total (413); Slow Trap end logged.
- **Bugs found:** an owned logo relic on a choose-one pedestal (`PodestChooseOne`) couldn't be taken
  after its check (Sharpened Eagle Talon; the other relic withered): 0.5.2 gives it on the next grab and
  logs the pedestal's calls, not played yet. Viscous Coating is one progress id for all three blacksmith
  shops: buying it for Sword & Knife sent only that check, but the save scan on the next start sent the
  Crossbow and Flail ones too → merge into one check (roadmap). The Blacksmith's anvil repair talk played
  three times (`open-questions.md`).
- **User decisions:** coin augments get unlock items (7, with Viscous Coating merged); a weapon's slots
  and augments at the anvil stay locked until its part items arrive (the crossbow showed up there after
  the 3rd part pickup); Augment Crystal injections option; donation coins should show in a run too; first
  run: only the tutorial rooms repeat (relics and layout differ between fresh saves, from the logs), a
  "skip the tutorial start" option maybe later. All in `roadmap.md` → Next.
- End of session: server and watcher stopped, game in VANILLA mode, apworld 0.3.1 in
  `E:\Archipelago\custom_worlds`, plugin 0.5.2 in `Mods\`.

## 2026-12-27 (night): apworld 0.4.0, plugin 0.6.0: the third test's build list and the save slot menu
The user asked for the whole build list except a nicer-looking weapon lock ("let's make everything work
first"), plus the save slot menu built from the game's own menu pieces. Built and deployed; none of it has
run in the game yet. Test list: `open-questions.md` → "Still to see in the game".
- **New research tools** (`advr-modding.md` → "Reading the game's scene and code"): Cpp2IL's ISIL output
  (method bodies with resolved calls and strings; MelonLoader ships Cpp2IL) and UnityPy reading scene
  `level0` with type trees from Cpp2IL stubs (`tools/scene_dump.py`). Together they answered questions
  that had needed live logging so far.
- **Anvil talk repeats: a game bug.** "anvilunlock"'s speech bubble Lua has no `onDialogFinished`
  handler, so `StoryEventEnded` never runs and the talk stays the Blacksmith's current event until a
  reload (the third test: three plays, then the user reloaded). 0.6.0 ends it after its last page
  (`SpeechbubbleNew.TriggerPressed`, page `anvilunlock_end`), which also lets a queued talk follow.
- **The anvil's 2 free crystals were never counted** (0.4.0-0.5.2): the quest check used `Unlocked`, which
  reads false at CompletedButNotClaimed (the log's crystal line said `anvil 0`). Now `Checks.QuestDone`
  (Unlocked or status >= CompletedButNotClaimed), used by the quest scan too.
- **Donation coins:** `PlayerLiving.GrandLibraryCoins` is the save value itself (ES3 load/save each get/set,
  GameHandler's settings), no run copy, so coins can be added inside a run directly (0.6.0).
- **Tutorial room:** `GameHandler.ShouldSpawnTutorialRoom` reads each player's `CompletedTutorialRoom`, the
  save bool `completed_tutorial_room` (set on leaving the start room). Option `skip_tutorial_rooms` sets it.
- **Main menu layout** (`advr-modding.md` → "Main menu"): positions, sizes, colours and button calls of the
  save slot window, the delete confirmation and the multiplayer join window's keyboard. Start =
  `CloseMainMenu`, Continue = `ContinueLastRun`; both set `_enteredOnceThisSession`; picking a slot only
  reloads the game into it.
- **apworld 0.4.0** (80 tests; a seed generates with the installed AP 0.6.7): 7 "Augment Unlock: X" items
  (ids 7780600-606); "Augment: Viscous Coating" one location (id 7779008; 7779001 and 7779005 retired; 435
  checks); options `augment_crystal_injections` (0-10, default 0) and `skip_tutorial_rooms` (default off).
- **Plugin 0.6.0:** `SlotGate` + `ApMenu` (the save slot menu: question, connect window, connects in the
  game; MelonPreferences only keeps the last used settings; server "offline" for test mode), `Anvil`
  (weapon pick, slot and augment purchases refused while the weapon's part items are missing; a bought
  augment refused attaching until its unlock item, seeds 0.4.0+; the anvil talk end), donation coins in
  runs, the crystal gift fix, Skip Tutorial Rooms. `SaveGuard`: per-slot choice each launch, verdicts
  NotChosen and Declined.
- Not built (user): a nicer weapon lock look. Also left for later: an offline "play anyway" button when a
  bound save's server is down.
- **Disconnects** (user asked what happens): checked the code; play goes on, checks and items catch up on
  reconnect. Two gaps fixed (user: yes): a "connection lost" message (none before), and a death while
  disconnected said "sent" though nothing was sent; now "not sent, not connected". Left: a room back on
  another address needs a game restart (`archipelago.md` → "Disconnects").
- **Shared sheet updated** (user asked): Logic tabs from apworld 0.4.0 (Items: 7 Augment Unlock rows
  inserted; Locations and Samples: two Viscous Coating rows deleted, one renamed, changed sample rows
  rewritten), Guide text (slot reserve sentence out, notes on the new options and unlock items), Beast Win
  notes on Viscous Coating; the Guide's formulas match a local recount. `tools/logic_review.py`: the
  "augment" item kind, and readable classification labels (str() of the flag printed a number).
- End of session: game in VANILLA mode, apworld 0.4.0 in `E:\Archipelago\custom_worlds`, plugin 0.6.0 in
  `Mods\`. Committed and pushed (user asked).

## 2026-12-28: fourth live test set up (plugin 0.6.0, apworld 0.4.0)
Seed 57338450526542436052 (apworld 0.4.0: trap_chance 20, augment_crystal_injections 3,
skip_tutorial_rooms on, DeathLink with Give Up counting), slot "ADVR", local server on port 38281; files in
`<game>\UserData\ADVRArchipelago\test_server_2026-12-28\` (yaml, zip, spoiler, `admin_password.txt`,
`server.log`). All three save slots were in use (Slot_0 the user's vanilla save; Slot_1 and Slot_2 the
first and third tests' saves): both test saves copied to `save_backups\Slot_N_20261228_manual_before-test4`
first; the test frees a slot with the game's own delete (the plugin backs it up again). Game in AP mode.
- **Save slot menu, first look (user: "this looks really good"):** question → Yes → connect window;
  wrong slot name refused (`InvalidSlot`), wrong port "can't reach", right details connected and bound
  slot 2 (`Slot_1`; the game's delete backed it up first). **Bug:** one connect hung on "Connecting..."
  though the log said connected (12:22:56). Not the password: a server without a password accepts any.
  A race: `APConnection.Start` → `Stop` set Off and the loop sets Connecting only once its task runs; the
  window's `Tick` saw Off first and stopped watching. Plugin **0.6.1** (built, not deployed while the game
  runs): Start sets Connecting itself, and a stopped loop's late state writes are dropped (`Dropped`).
  The status message showed twice on binding (two "slot chosen" calls; cosmetic, left).
- **Played and worked (0.6.0):** Skip Tutorial Rooms (`tutorial rooms skipped`, normal start room);
  donation coins inside a run (5 sent by admin, each added at once, 0 → 100); the anvil talk ended once
  (`anvil talk heard: ending it`); the anvil's 2 free crystals (`anvil 2`); Viscous Coating one check
  (bought at Sword & Knife, id 7779008); attaching it refused without its unlock item. **Disconnect:** server
  stopped with `/save` + `/exit` (admin): "connection lost" once; 7 checks made offline; death → "DeathLink:
  not sent, not connected"; server restarted from the seed zip (it finds the .apsave; given the .apsave
  itself it fails, "Incompatible multidata"): "Reconnected to Archipelago: checks sent, items caught up",
  each offline check's item arrived once. The home base status said "connecting...." (double dots): now
  "not connected, retrying" (0.6.1).
- **To ask:** in a merchant room three logo relics (Beloved Keepsake, Broken Shield, Miner's Mark) were all
  "bought" within 4 ms (12:38:45), by the backup scan of `BuyItem.IsBought`. One purchase, or a game rule
  that frees the whole shop?
- **User notes after the run, built in plugin 0.6.1** (not deployed while the game runs):
  - Blocked, error and system messages straight ahead like the game's own, "so they don't get ignored as
    another check": `Messages.Notice` (`archipelago.md` → "Messages"); 24 calls moved, the home base status
    only when not connected.
  - **Crossbow "Locked" on the prep screen** after the 3 part items arrived (2 parts picked up; the anvil took
    it and its upgrades): `RunPreparationUI_ButtonSelectWeapon.ApplyWeaponInfos` runs the combo's Lua
    `isUnlocked` (`game.LoadBool("story_crossbow")`, set by the pickups) instead of the patched C#
    `IsUnlocked`; only those two call it (ISIL). Fix: `GameHandler.LoadBool` answers the three story flags from
    the part items while ApplyWeaponInfos runs. The anvil's crossbow model showed 2 of 3 parts: the pickups,
    most likely (cosmetic, left).
  - The anvil refusal of the crossbow wasn't seen (3 part items sent before the 3rd pickup).
  - Viscous Coating attached once its unlock item arrived (user: worked).
  - **Merchant:** the user hit the shopkeeper, which makes the whole shop free (vanilla): `Shopkeeper` calls
    `BuyItem.RpcFreeItem`, which calls `MarkBought` like a purchase (`RpcOnBuyItem`), so all three logo relics
    were checked at once. User: grab the checks you want, then the relics under them; "not a big deal". 0.6.1:
    a `RpcFreeItem` prefix marks the item freed; `AfterBuy` and the scan skip freed items, which stay logo
    relics found by a grab.
- **Save-safety bug (found in the log, fixed in 0.6.1):** the user deleted slot 3 while slot 2 was active;
  the game reloaded into the fresh slot 3, but the verdict stayed Bound (nothing re-checked until Start), so
  for 6 s the plugin wrote donation coins (100), the crystal balance and `completed_tutorial_room` into it.
  Harmless here (the user then bound slot 3 to the same seed); with "No" a vanilla save would have been
  changed. Now `Subscribe` (every frame) calls `SaveGuard.OnGameReloaded` on a new GameHandler: an active
  save is evaluated again at once; deleting a slot forgets its "Archipelago" choice.
- **Same seed on a fresh save** (user test: slot 3 bound to the seed slot 2 plays): checks and items carry
  over (per-seed state), but the save starts like a new game: intro talks, insight board locked, quests
  fresh. User asked how to support it; options in `open-questions.md`.
- **End of the fourth test (user):** crossbow selectable and usable (0.6.1), 6 hearts at run start, the
  anvil refused the Tome & Wand with its part items missing, and the menu list after the restart (wrong
  room, vanilla save, No, offline) all good. Merchant fix played (13:13: freed items, each logo relic checked
  by its own grab). The choose-one pedestal is off the test list (user). The user chose option A for the
  same seed on a fresh save (restore on bind, `roadmap.md` → Next), to start when they say.
- **Follow-ups from the session's fixes (built into 0.6.1, not played):** `APConnection.Start` drops the last
  connection's unhandled packets and a stopped loop enqueues none (the same stale-state class as the race);
  the home base status shows once (it came twice per load); `Anvil.Say` uses Notice's repeat filter.
  `tools/ap_send.py` runs server commands (`/save /exit`), replacing a scratchpad script. Checked and left
  as they are: the weapon talks and "collect all parts" quests still read the pickup flags (the LoadBool
  answer is scoped to the prep screen), so `rules.py` needs no change for the crossbow fix.
- **Weapon part table** (logged by the plugin): crossbow ID, OG, NS, SC, FL, WR; tome FL, WR, ID, NS, SC;
  flail ID, NS, SC, GM, LD; accessories SC, WR, LD. `rules.py` part_access is stricter (tome without SC,
  flail needs LD): safe; loosening is a roadmap proposal.
- **Slot menu insight solved:** the game's slot menu now shows the AP balance (slot 2: 46, slot 3: 154),
  not the vanilla count.
- **Sheet** (user asked): Logic Guide B61 got the weapon sentence; no rule changed.
- **Save & quit mid-run, then Continue** (user, end of session): worked well ("very happy with that").
  Then the user gave the go-ahead for restore on bind.

## 2026-12-28 (later): restore on bind and co-op catch-up (plugin 0.7.0, not played)
User chose option A, "both from the start" (a save already playing also catches up), and no question
before restoring. Save keys found (ISIL + gamedata Lua): talks are save flags set by the speech bubbles'
end handlers (`HomeBaseStoryHandler.SetCurrentEvents` enqueues a talk while its flag is false;
story_introduction covers both intros; insightshop also sets `PlayerController.networkHasUnlockedInsightShop`;
`ApplyEvents` shows the board from story_insightshop); quests are `achievement_completion_status` (a
dictionary of CompletionStatusEnum: Locked, UnlockedNotSeenOnBoard, UnlockedSeenOnBoard,
CompletedButNotClaimed, CompletedAndClaimed), and `Unlock()` also sets the Steam achievement; bestiary
`Bestiary.SetKillCount` + `SaveKillCounts` ("bestiary"); POIs save bool `poi_<id>`; crystals
`SpecialEventGraph.FoundCrystals` + `SaveFoundCrystals` ("crystal_augments_found"); weapon part pickups
`story_X_pickup_count`, and `story_X` from GameHandler's table (crossbow 3 → a_contract_breached, tome 4,
flail 6); augment slots `AugmentSlotInfo.IsSlotBought` (SlotSaveData); progress purchases
"achievedProgress" via `ProgressDiskRepresentation.OnBuy` (only marvellous_marks has a Lua onBuy).
Built as `Restore.cs` (`archipelago.md` → "Restore on bind"); `tools/save_watch.py` running for the test.
- **Restore, first test (0.7.0, slot 3 deleted and rebound):** it wrote 3 augment slots, 1 augment, 29
  bestiary entries, 2 crystals, 6 quests, 4 talks, 1 weapon part; quests claimable, crossbow augments
  usable at once (user). Two problems: (1) it waited until both intro talks were heard:
  `IsStoryEventHappening` is true while a talk is merely queued; (2) the insight board stayed hidden until the
  next home base load and none of its purchases came back (the restore skipped the board, assuming it follows
  items; the board shows real purchases), so the user re-bought nodes, spending insight with no checks.
  Fixed (not played): wait only while a `SpeechbubbleNew.IsOpen`; after writing talk flags clear the NPCs'
  queues (`NpcStoryData.Clear`) and `RefreshEvents` (SetCurrentEvents only adds); show the board like the
  talk's Lua (`insightShopUI` scale 1, `networkHasUnlockedInsightShop`); board purchases restored by `OnBuy`.
- **Restore, catch-up test (still the first 0.7.0 build, game not restarted; slots 1 and 2):** slot 1 got
  "1 talks" = story_augmentshop (its anvil was repaired on another save); slot 2 then got "1 bestiary
  entries" = Azure Bloom (Aberrant), the run's one bestiary check. Both right for that build: the run's other
  checks were 4 relics (nothing restored then) and insight board purchases (the board fix wasn't installed).
  Added: relic checks write ES3 "encounteredRelics" (what `PickupDiskRepresentation.RegisterItem` adds on a
  pickup; read by `HasFoundItem`: compendium, relic names). Not played.
- **Restore retest (0.7.0 with the fixes, menu slot 3 deleted and rejoined; then menu slot 2):** user: all
  good. Log: the fresh save got 3 augment slots, 1 augment, 30 bestiary, 2 crystals, 14 board purchases,
  6 quests, 23 relics, 5 talks, 1 weapon part at once, with no intro talks; slot 2 then caught up 1 augment
  slot, 4 board purchases, 24 relics. Also passed: the 0.6.1 save re-check after a game reload (`-> NoSave`
  right after the reload, nothing written before the slot check). Findings: (1) the anvil still looked
  broken and was repaired again for coins (anvilunlock talk, grand_library_coins spent): the anvil draws
  itself once in `ProgressShopBeastBlood.SetupShop` (AnvilRepaired = the_blacksmiths_anvil status 3 or 4);
  fixed: SetupShop + RefreshRacks after the restore repairs it (not played). (2) Relics picked up in an AP
  run aren't added to encounteredRelics by the game (RegisterItem writes it only when `IsVanillaRun`), so
  the restore adds them back at the home base ("4 relics" on the same save): fine. (3) The fresh save's
  insight balance: received 224 - spent 343, shown as 0: board purchases made on several saves before the
  restore existed each spent the whole pool; now the saves share purchases, so it adds up seed-wide.

## 2026-12-28 (night): two-slot seed on archipelago.gg (plugin 0.7.0 + fixes)
Seed 69420301104437812131 (ADVR1 + ADVR2, `multi_test_2026-12-28\`), uploaded by the user to
archipelago.gg (room port 56719). **The secure connection works**: `wss://archipelago.gg:56719/` opened at
once and ADVR1 connected; items ADVR1 found for ADVR2 were announced by the server ("ADVR1 sent X to ADVR2").
User notes from ADVR1, and what was done (built, not played):
- "Progress restored: 5 relics" after a run on the seed's only save: the game doesn't add relics picked up
  in an AP run to encounteredRelics, so the restore wrote them each time. Relics alone are now restored
  quietly (logged only).
- One message per check: "Check: X" was followed by the server's "ADVR1 sent Y to ADVR2 (X)" or by
  "Received Y". Now, connected, the check is silent and the answer is the message; our own item reads
  "Found Y (X)". Offline or disconnected the check still says "Check: X".
- Notices (system, errors, DeathLink, locked items) take priority: the AP message queue waits while one is
  waiting or on screen.
- Choose-one ("dilemmatic") pedestals without the Dilemmatic Pedestals upgrade: vanilla. The upgrade
  (`dilemmatic_pedestals.lua`) turns 40% of ordinary pedestals into choose-one ones, but some rooms have
  fixed `item_podest_choose_one` pedestals (roomdumps: overgrown_dungeon 3, generic_rooms 2, forgotten
  library, noxious sewers and sunken courtyard 1 each) and some after-boss rooms
  `item_podest_choose_one_for_every_player`. The log showed the board still unbought (IsBought false).
- **Bug (fixed in 0.7.1, not played): checks leaked from ADVR1 to ADVR2.** Switching saves in one game
  launch (ADVR1 on menu slot 3, then a fresh menu slot 2 connected as ADVR2), the fresh ADVR2 session
  merged `_serverChecked`, still holding ADVR1's 32 checked locations from the earlier connection (same game,
  same location ids), and sent them to the server as ADVR2's checks: 19 "ADVR2 sent X to ADVR1" messages,
  13 own items, and the restore wrote ADVR1's progress into the ADVR2 save. The server can't take checks
  back, so on this seed ADVR2 keeps those 32. Fix: a new Connected packet clears everything the last
  connection said (`APConnection.OnNewSlot` → `_serverChecked`, `_serverItems`) before it's read.
  `_serverItems` was already cleared, but only after checked_locations had been handed over.
- **0.7.1 played (same launch: ADVR2 on menu slot 2, then ADVR1 on menu slot 3), user: all fine.** Log audit:
  no leak (ADVR1 opened with its own 32 checks and got exactly the 22 items ADVR2 had found for it, among
  them the 19 from the leak); insight right on both (ADVR2 36 received: bestiary/POI items 4/4/20/4/4;
  ADVR1 120 = 56 before + 64 new; every board price taken once; nothing paid by checks); crystals right
  (ADVR2 8 received, ADVR1 5, anvil 0 as neither is repaired); hearts 1 + Heart Containers (ADVR2 3, ADVR1
  1); one-shots applied once each at run start (2 Slow Traps, 10 Coins, Heal on ADVR2; 1 Slow Trap on ADVR1);
  floors gate as items say (ADVR1 Floors 1/11 after The Cradle Floor; Infested Dungeon sealed on both).
  The Golden Slime on ADVR1 was right: only Shiney Slimey spawns them (no fixed spawns in the roomdumps) and
  ADVR1 had received "Insight Upgrade: Shiney Slimey" from ADVR2 four minutes before. One message per check
  held ("Found X (check)" / "ADVR1 sent X to ADVR2 (check)"); relic restores were quiet.
  Seen, not changed: connecting after the other slot played queued 22 "Received X from ADVR2" messages
  (about a minute of popups); an own one-shot item (trap, heal, coins) found on a check says nothing until
  it is applied (then one message).

## 2026-12-28 (late): player release: setup app, player guide, release build
User asked for an in-depth readme to give the group, covering players without MelonLoader and players who
already have it, a short install app for both, and a friendly YAML maker in that app. The user generates
the seeds; the session side needs nothing. Built:
- `installer/`: "ADVR Archipelago Setup.exe", C# WinForms on .NET Framework 4.8 (on every Windows 10/11, so
  players install nothing), one file (plugin DLL and options embedded), no admin rights. Install tab: finds
  the game through Steam (registry SteamPath, libraryfolders.vdf, appmanifest_1125240.acf installdir) or
  Browse; shows MelonLoader / plugin / mode / .NET; Install downloads MelonLoader 0.7.5
  (`MelonLoader.x64.zip` from LavaGang's GitHub release, SHA-256 pinned: d9907a43...e9fc; the zip holds
  `winhttp.dll` + `MelonLoader\`), offers to update 0.7.0-0.7.4, requires it below 0.7, keeps vanilla mode
  if the game was in it, then writes the plugin; Archipelago/Vanilla mode buttons (winhttp.dll rename, as
  game_mode.py), Remove the plugin, open folder/log; refuses while the game runs. YAML tab: name (16
  characters max), presets, every option with its options.py description, live preview, Save (UTF-8, no BOM).
  Hidden dev switches: `--snapshot <dir>` (the form draws both tabs to PNGs) and `--selftest <dummy dir>`.
  Note: .NET 8.0.17 is what MelonLoader used here (hostfxr); without one, MelonLoader downloads a portable
  runtime itself.
- `release/README.md`: the player guide (requirements, download contents, quick start, both install paths
  with the app and by hand, YAML, joining, restore on a second PC, what changes, messages, modes, backups
  with the 0-based Slot_N note, troubleshooting, updating/uninstalling, host steps, credits incl. the AP
  logo licence).
- `tools/export_options.py` (options.py → installer/options.json via ast) and `tools/build_release.py`
  (plugin + setup app at the plugin's version, guide, Manual install DLL, host apworld + template,
  licences, zip). Plugin csproj now has `<Version>` (the DLL said 1.0.0).
Checked: YAML from the app's format generates with AP 0.6.7 (name with an apostrophe, all options read as
set); the self-test ran every install step on a dummy folder (fresh install, vanilla, reinstall while
vanilla stays vanilla, AP mode, remove); both tabs drawn and looked at. Not checked: a real PC without
MelonLoader (first start of a fresh install), SmartScreen on another PC.
- **Repo made player-first (user: the GitHub link should be easy to follow):** the player guide is now the
  repo `README.md` (download section pointing at the latest release; the zip copies it); the developer
  README moved to `DEVELOPMENT.md`; `release/README.md` removed. build_release also writes
  `dist/release/assets/` for the GitHub release: `ADVR-Archipelago-Setup-<v>.exe`, `ADVRArchipelago.dll`,
  the apworld, `Ancient-Dungeon-VR-default.yaml` (YAML maker format, all defaults, `name: Player{number}`;
  generated two players with AP 0.6.7) and the zip. Found: the GitHub repo is private (the API answers 404
  without a login) and the GitHub CLI isn't installed, so the release isn't up yet.
- **Published (user: "push to public and publish"):** the user kept the commit history as is (their Gmail
  shows in old commits; offered a rewrite to 32824757+noblesquashy@users.noreply.github.com, declined). Repo
  made public through the API; release v0.7.1 with the 5 assets; checked without a login (README page,
  releases/latest, the setup download all answer 200). Uploads to uploads.github.com failed with "Bearer"
  (404) and worked with "token" auth; `tools/publish_release.py` does it that way. Release notes kept in
  `release/notes/v0.7.1.md`.

## 2027-01-01: first test with friends (seed 91784503276408092634, archipelago.gg, 3 ADVR slots)
Slots: Aito AD (1), JacoMyTaco (2), squashy_advr (3); plugin 0.7.1, apworld 0.4.0. Aito's logs are in the
untracked `20270101_TestRun/aito/` (Latest.log, Player.log, the seed's journal/state, scout, backups).
About an hour of play: 61 checks by hand, 164 items, reached Infested Dungeon 5 times (Floors 3/11), then
Aito released (16:37:44) and the restore wrote the whole released seed into the save. No mod errors.
- **Doubled talks (both friends): cause found, not fixed.** Every doubled talk (acolyte:insightshop,
  blacksmith:weaponpart, blacksmith:crossbow; `StoryEventEnded` twice ~12 s apart) came right after a
  relics-only restore on the home base return; the one return with nothing to restore (15:51) had none.
  `Restore.Run` calls `story.RefreshEvents()` whenever it wrote anything, but only clears the NPC queues when
  `talksChanged`, and SetCurrentEvents only adds, so the talk the game had just queued gets queued again.
  Fix: call RefreshEvents only when talks/anvil/story flags changed, and always clear the queues first.
- **Connect: port typed as server.** First try was server "53174": no colon, so it became "53174:38281"
  and .NET read 53174 as an IPv4 number (0.0.207.182). Backs the split Server/Port fields idea.
- **Food locked: no message.** `MakeGhost` sets `isGrabbable = false`, so a grab on ghost food never reaches
  the Block hooks (relics still get "Locked: X" through `ItemUpgrade.OnUseStart`). Needs a trigger/grab
  attempt hook for ItemFood.
- **Checks outside the seed are counted and sent.** "Quest: A Contract Breached" (difficult quest, off in
  this seed) counted as 27/411 and went to the server (which ignored it); after the release the state said
  412/411. `Checks.Send` should skip ids the server didn't list (missing + checked).
- Notes: Aito played without DeathLink (slot option 0, right). Player.log only has the game's own world
  generation warnings.

### Built the same day: plugin 0.8.0, apworld 0.5.0 (not played yet)
User: add everything from the list except the starting weapon option (backlog); testers' folders
(`*_TestRun/`) are gitignored.
- **Plugin:** Restore refreshes NPC talks only when it wrote more than relics, and always clears the queues
  first; locked food answers a touch or trigger with "Locked: X" (`FoodTouch`); `Checks.Send` skips locations
  the server didn't list (`Session.CheckedInSeed` for the counts); connect window Server + Port rows
  (`SplitAddress`, host prefilled archipelago.gg, digits-only server refused with a hint, rows 4.8 apart);
  Starting Coin Donation added through the donation total (`ap_donation_coins_granted`), so once per save.
  Accepts 0.4.0 seeds without the version warning.
- **apworld 0.5.0:** `SafeRange` (all number options): below min → min, above max → max, decimals and
  fractions rounded half up, unreadable → default, a logged warning each; AP's random/low/high/default/true/false
  still work, random-range ends are clamped. `SafeChoice` + `StartingCoinDonation` (none/45/90; below → none,
  above → 90, anything else → default). The anvil repair talk and quest had no coin rule, so no logic change.
- Checked: 93 tests; Generate.py with a YAML of -4, 2.5, "3/2", 9000, "lots" generated with a warning line
  each; the release's default YAML with 90 generated. Setup app: `export_options.py` and `build_release.py`
  know `choice` options; YamlMaker writes the choice's name.
- AP source checkout for tests now lasting at `E:\apsrc\ap` (tag 0.6.7, `E:\apsrc\venv312`).
