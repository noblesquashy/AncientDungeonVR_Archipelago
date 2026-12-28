# ADVR modding reference

How the game and its mod system work. This project uses a MelonLoader C# plugin, not Lua mods (Lua has no file or network access); the Lua sections stay because they describe the game's own API and events, which the plugin reaches from C#.

Sources: Ancient Dungeon VR Wiki (Fandom) pages saved locally to `fandomdownload/` and read in full on 2026-08-01 — `Intro_to_Making_Mods`, `Item_Modding_Tutorial`, `Room_Modding_Tutorial`, `Lua_Callbacks`, `Modding_SFX`, `Getting_Game_Files`, `Getting_started_with_modding_ADVR`, `Debug_Console_Documentation`, `Transferring_Saves_Files`, `Switching_to_an_old_version`; plus the ADVR Modding Tools VS Code extension page.

## Current game version (checked 2026-12-24 on the Windows rig)
- Installed: **ea0.1.11.2** (Player.log: `Game version is 'ea0.1.11.2' (90)`), Unity 6000.2.13f1, SteamVR build. Install path on this PC: `E:\SteamLibrary\steamapps\common\Ancient Dungeon VR`.
- Version numbers have always been `ea0.1.x` — earlier notes saying "ea1.8.0" meant **ea0.1.8.0**.
- The big release is **ea0.1.11.0**. VS Code extension **1.110.0** matches it. Changes that matter to us (from the extension's CHANGELOG.md):
  - **The Lua runtime is now WattleScript** (`WattleScript.dll`, a MoonSharp fork), not plain MoonSharp.
  - **The game is now an IL2CPP build**: `GameAssembly.dll` + `il2cpp_data/Metadata/global-metadata.dat`, and there is no `Managed/` folder or `ADVR.dll` to open in dnSpy. Reading C# now needs Il2CppDumper or Cpp2IL. The Lua definitions in the extension (`lua-definitions/library/*.lua`) are the practical API reference anyway.
  - **Script functions are prefixed `ADVR.`**: `function ADVR.onLoad()`, `ADVR.onPickup()`, `ADVR.onPickupTaken(item)` and so on. A relic script can also define global-event handlers directly, e.g. `burlap_blindfold.lua`.
  - **Text comes from translations**: relic name/desc come from `language/english.csv` lines like `relic_<id>_name;Text` (UTF-8 with BOM, `;`-separated), not `pickup.name`/`pickup.desc`. Mods can ship their own `language/` folder.
  - New events useful for AP: **`onPrePickupTaken(item)`** (return false to block a relic pickup, which is a candidate for turning relics into AP checks), `onPreRunWon`, `onPostPlayerJoined`/`onPostPlayerLeft`, `onJoinedServer`, `onPostLocalPlayerSpawned`, `onPreRunSave`/`onPostRunSave`. POI scripts now hear global events.
  - The event system was reworked: game code and Lua listen on the same events, so new game events reach mods automatically.
  - RPC limit: a script may send **50 RPCs per 10 seconds**.
  - ea0.1.10.1 changes: `game.isPlayerWhoStartedRun()` was removed (use `game.isMasterClient()`), run modifiers need a `UniqueSaveFileId`, the Script class is hidden, and **the `mods_in_development` folder was fixed**.
  - The game also bundles `websocket-sharp.dll` (C# side, not reachable from Lua as far as we know).
  - `relicPool.SPECIAL`/`relicPool.BOSS` constants replace the old string lists in `pickup.spawnsIn`; `pickup.weight` replaces `pickup.probability`.

## ea0.1.11 modding changelog: what matters for AP (read 2026-12-25)
The full text is in `notes/modding_changelog_ea_1_11.txt` (the user added it). It is word for word the ea0.1.11.0 section of the extension's `CHANGELOG.md`, so it is **not** a newer update: the game is still ea0.1.11.2. Entries worth knowing, beyond the ones listed above:
- **Run start / floor flow:** at run start `onPreDungeonGenerated`/`onDungeonGenerated` fire 3 times: for the start room, then the Overgrown Gatehouse, then about 3 s later the Sunken Courtyard, "whichever way the players take". The Courtyard is built up front because the Entangled Thicket gate inside the Gatehouse leads to it (user explanation, 2026-12-25). It is not a separate first-floor choice. `WorldGeneratorEvolved.IsRunStartRoom`/`IsBelowRunStartRoom` tell these generators apart. `onAfterBossAreaGenerated` doesn't fire for the start room.
- **Relic checks:** `onPrePickupTaken(item)` can return false to leave a relic in place. `helperMethods.WitherAway(gameObject)` removes a networked relic, food or orb for all players with the choose-one pedestal's wither effect, and counts toward the 50 RPCs / 10 s limit. `worldGenerator:GetRelicsInRoom(room)` lists the relics in a room. Together these allow "the relic is replaced by an AP item".
- **Goal and run lifecycle:** `onPreRunWon` fires when the host chooses to finish a run successfully, or when the Beast dies in challenge runs. It doesn't fire in arena mode, and it fires before NG+ can intervene, unlike `onRunComplete`. That makes it a goal hook. `onPreRunSave`/`onPostRunSave` (master client, manual and auto saves) are hooks for saving AP state alongside the run. `onPreFullReload` fires before a full reload, e.g. after a multiplayer disconnect.
- **Co-op:** `onPlayerJoined` (not yet networked), `onPostPlayerJoined`, `onPostPlayerLeft` (MP only), `onJoinedServer`, `onPostLocalPlayerSpawned`, `onLocalPlayerDespawned`, `onPlayerRevived`. `game.IsPublicMultiplayerLobby()`.
- **Other possible checks:** `onPostPlayerTeleport`; the shop gimmick event now passes the `ShopGimmick` component (`gimmickType`, `price`, `rewardAmount`); `onPostPlayerMarkIdChanged`/`onPostPlayerMarkCharge` for marks; `BuyItem.IsBought`/`SpawnedItemReference`.
- **Presentation:** mods can override any translation key in `language/<lang>.csv` (e.g. `start_new_run;...`), and the `localization` global gives access. `game.CreateParticles({...})` makes local cube particles (at most 32 at once), which could mark AP items. `PlayerFog.SetDesiredViewDistanceOverTime` exists.
- **POI scripts now hear global events** from floor generation until the run ends, with `poi.placedRoom`/`placedGenerator`/`IsInRoom`. This answers the old "always-listening Lua host" problem, though the C# plugin no longer needs it.
- **Event system:** game code and Lua share one event bus. Higher `priority` runs earlier; for events with a return value, the script that runs last decides. An error in one script no longer stops the others.
- **Room file changes (only for custom rooms):** `doorSize` on door tiles (Sunken Courtyard has `wide`/`narrow`); multi-tile `wall_space` rooms; shared wall-space rooms moved into per-floor folders; new `pillar`, `railing` (BREAKING: `railing_1/2/4` removed), `prop_stairs`, ladder heights, shapeable `ground_4x4_stone_solid`; new Luminous Depths `mound` grounds; new rules for later floors' start rooms (entry tile under the way down, four `none`-ceiling tiles).
- Breaking API changes that only matter if we port old Lua: `modifier.name/desc/modifierHint` removed (translations instead), `HasEventFunction` → `ContainsFunction`, `IgnoreInvincibilityTome` → `IgnoreTomeEffect`, `game.exclamationMark`/`game.hitSplash` moved to StringToObjectMapper, `ChangePlayerStat*` helpers return PlayerStat, `onVersionUpgrade` passes `GameVersion`.

## Confirmed in-game on the Windows rig (2026-12-24, ea0.1.11.2)
- **Mods folder: only `%USERPROFILE%\AppData\LocalLow\Erthu\Ancient_Dungeon\ADVR_Mods\<name>.zip` loads.** The game unpacks it to `...\Ancient_Dungeon\extracted_content\<name>\` on every start. Unzipped folders did NOT load from `ADVR_Mods\mods_in_development`, `Ancient_Dungeon\mods\mods_in_development`, `<install>\mods\mods_in_development` or `<install>\ADVR_Mods\mods_in_development`. Use `py tools/deploy_mod.py mods/<mod> zip`, which zips the mod in about a second.
- **The game turns off all mods after a version update.** Turn them back on in the mods panel and press Reload. A renamed mod counts as new and needs turning on too.
- **Player.log** (`...\Ancient_Dungeon\Player.log`) gets every `logging.Log` line plus full mod errors (`[ADVR Modding] Script Runtime Error!`). Claude reads it after each test, so the user never needs to copy errors out of VR.
- **In-game console:** turn it on in Settings → Advanced → Ingame Console → Toggle Console. Open it by pressing Trigger + Grip on both controllers. It blocks saving, unlocks and achievements for that run. `applyupgrade <relic_id>` works; run it **inside a run**, because in the home base `pickup.RegisterItem()` throws (the game hides the reason).
- **Global events reach a relic only after it's owned.** Before pickup, the relic's `onGlobalTick`/`onPickupTaken` never fired; after `applyupgrade` both did. An always-listening AP script therefore needs some other host, e.g. an owned relic, a POI or a run modifier. Still to be designed.
- `onPrePickupTaken(item)` and `onPickupTaken(item)` both fire with `item.rolledItem.id` (e.g. `gold_chime`). That's a confirmed hook for location checks.
- A trailing blank line in `language/english.csv` causes a `Translation "" is incorrectly formatted` error. Don't end the file with a newline.
- Lua sandbox results: see `research-log.md` → 2026-12-24 and "decided items moved here from open-questions.md".

## Engine & runtime
- Base game: Unity/C#. Mods are written in **Lua**, run through **WattleScript** (MoonSharp fork; the wiki, written earlier, said MoonSharp). MoonSharp only exposes what the host explicitly binds; nothing in any tutorial or the full callback list references `io.*`, `os.*`, or sockets. **Working assumption: no raw file or network I/O is available to mods** — everything is mediated through exposed objects (`pickup`, `potion`, `player`, `game`, `progress`, `modifier`, `helperMethods`, `audio`, `colors`, etc). Not yet empirically confirmed (roadmap step 3), but this is now a strong prior, not a guess.
- Multiplayer netcode is very likely **Photon Fusion**: modding API exposes `NetworkObject`, `ADVRNetworkBehaviourSimple`, a `stateAuthority` param on `PotionEvents.onPotionBreak`, and `game.isMasterClient()` / `game.isProxy()` (the latter two replaced older `isHost()`/`isPlayerWhoStartedRun()`). In singleplayer `isMasterClient()` is always true.

## Mod structure
A mod is a folder (name = mod name) containing:
- `mod.modinfo` — plain text JSON:
  ```json
  { "modName": "NAME", "modDesc": "DESCRIPTION", "modVersion": "VERSION" }
  ```
  `modVersion` = latest ADVR version the mod is compatible with, e.g. `"ea0.1.9.6"`.
- Content subfolders, one per type, **mirroring the game's own `StreamingAssets/gamedata` layout**:
  | Content | Folder |
  |---|---|
  | Quests | `achievements/` |
  | Memories | `challenges/` |
  | Relics | `items/` |
  | Orbs | `potions/` |
  | Insight upgrades | `progress_shops/acolyte/` |
  | Augments | `progress_shops/blacksmith_<WEAPON>_<primary\|secondary>/` |
  | Hard mode modifiers | `run_modifiers/` |
  | Weapons | `weapons/` |
  | Rooms/tiles | `gamedata/<dungeon_type>/rooms/` and `.../tiles/` (room editor, not plain Lua — see below) |

  Delete any content-type folder you don't use. The game loads any plain-text `.lua` file it finds, so structure must be exact or the mod (possibly the whole game) fails to load.
- Each content item = its own subfolder named after the item, containing `<name>.lua` + `<name>.png` (same base name required). Sprites ~20–23px square recommended; bigger works but hurts perf/renders huge in-game.
- **Distribution: as of ea1.8.0, mods must be a `.zip` file dropped directly into the mods folder — unzipped folders no longer load.** There is also a `mods_in_development` folder referenced in the VS Code extension changelog (a bugfix mentions it "not correctly loading mods") — implies a way to load unzipped mods for faster dev iteration, but its exact location/behavior isn't confirmed yet. Worth testing in roadmap step 2.

## Install / file paths (PCVR via Steam — this project's setup)
- **Mods folder (Steam):** `C:\Users\<USER>\AppData\LocalLow\Erthu\Ancient_Dungeon\ADVR_Mods` (hidden `AppData` folder). There's also a mods folder alongside the game's own `.exe`/install at `Ancient_Dungeon\ADVR_Mods` — unclear if both are read or the AppData one is canonical for Steam; test both if a mod doesn't load.
- **Game's own Lua/data files (for reference/examples):** `C:\Program Files (x86)\Steam\steamapps\common\Ancient Dungeon VR\Ancient_Dungeon_Data\StreamingAssets\gamedata` — default relics/quests/memories/etc. are here as real examples to copy patterns from.
- **Game's C# code:** IL2CPP since at least ea0.1.11, so there is no `Managed\ADVR.dll` any more (see "Current game version" above). Lua callbacks are the only real modding surface.
- **Save files:** `C:\Users\<USER>\AppData\LocalLow\Erthu\Ancient_Dungeon\Slot_#\AncientSave_VERSION.es3` (plain JSON, `.bac` backup alongside). Don't hand-edit without backing up.
- Enable a mod in-game: Options panel → mods panel (right side) → toggle it on → press reload.

## Tooling
- VS Code + **ADVR Modding Tools** extension (`erthugames.advr-modding-tools`, free, requires VS Code ≥1.60). Auto-installs `sumneko.lua` as a dependency. Gives real-time linting, mod-structure validation, inline errors in the Problems panel, and a command palette action "Create New ADVR Mod" that scaffolds the folder + `mod.modinfo` for you. Also has a "Sort Translation CSVs" command for `language/english.csv`.
- `dnSpy` no longer works (IL2CPP build). The extension changelog notes "Script class is no longer exposed [to Lua] due to security reasons," so expect the devs to progressively lock down what C# internals are reachable from mods.

## Reading the game's scene and code (2026-12-27)
Three tools, each answering a different question. Outputs go to a scratch folder, never the repo.
- **Signatures:** `tools/dump_api.ps1` (types, properties, methods of the MelonLoader proxies).
- **Method bodies:** Cpp2IL ships with MelonLoader:
  `<game>\MelonLoader\Dependencies\Il2CppAssemblyGenerator\Cpp2IL\Cpp2IL.exe --game-path "<game>" --output-as isil --output-to <scratch>\isil`
  (10 s, 550 MB). `isil\IsilDump\ADVR\<Class>.txt` has every method as ISIL with resolved calls and
  string literals (`Call HomeBaseStoryHandler.GetStoryData`, `Move rdx, "anvilunlock"`), enough to follow
  the logic. Field offsets show as `[rbx+444]`; match them by where they're set.
- **Scene layout (menus, keyboards, button wiring):** UnityPy + TypeTreeGeneratorAPI in a scratch venv,
  with Cpp2IL stub assemblies made with `--use-processor attributeanalyzer,attributeinjector --output-as
  dummydll` (without the processors components don't read); then `tools/scene_dump.py --stubs <dir>
  NAME@DEPTH` prints objects, RectTransforms, texts, button click calls and colours.

## Main menu (scene level0, read 2026-12-27)
- `UI/UIMainMenu/Scaler/MainMenuCanvas` (Canvas, CanvasScaler, XR TrackedDeviceGraphicRaycaster): `MainMenuPart`
  (100x100; grey bg 75x65.6; Start = `CloseMainMenu`, Multiplayer, Settings, Credits, Quit),
  `SaveSlotWindow` (75x31.3 at y -16.8 over the buttons; three `btnSaveSlot_0` with
  `UIMainMenu_ButtonSaveSlot.OnClick(slot)`, red delete buttons), `ConfirmSaveSlotDeletion` (75x29.8,
  grey 0.25 panel, InfoText 59x8.5 size 1.9, Cancel green (0.30,0.42,0.35) and Confirm red buttons 6.3 tall,
  text size 3).
- `Scaler/MultiPlayerCanvas` (has the `UIMultiplayerConnectDialog` on the canvas itself: don't copy the
  canvas) → `WindowCreateJoinLobby/LayoutVert`: title size 4, `inputAndChangeRegion/inputRoomCode`
  (TMP_InputField, box 60x3.8 colour (0.20,0.19,0.17)), `bgKeyboard` (59.95x19.3; keys `KBtn_<letter>` 5x5
  at 5.6 pitch in three rows y -4.33/-9.8/-15.4, `KBtn_Del` 7.87 wide; each calls
  `AddKeyToInput("<letter>")`; letters only), `connectAndCancel` buttons 29x5.5.
- Picking a slot: `UIMainMenu_ButtonSaveSlot.OnClick` saves, `SetLastUsedSlotIndex`, `ForceReloadGame`:
  the game reloads into that slot; the home base is loaded behind the menu. Entering it: `CloseMainMenu`
  (also called in game by the run preparation and the end-of-run triggers) or `ContinueLastRun(arena)`;
  both set `_enteredOnceThisSession`.
- Texts with a `LocalizationKey` component get their text from the language file on enable.

## Game logic read from the ISIL (2026-12-27)
- **Quest state:** `CompletionStatus` (Locked, UnlockedNotSeenOnBoard, UnlockedSeenOnBoard,
  CompletedButNotClaimed, CompletedAndClaimed; the save's `achievement_completion_status` holds 0-4).
  `Unlocked` is not "completed": the repaired anvil's quest read false at CompletedButNotClaimed.
- **NPC talks:** `HomeBaseStoryHandler.SetCurrentEvents` (home base build, run end via `RefreshEvents`)
  queues each NPC's due events from save flags, never clearing; `NpcStoryData.EnqueueEvent` makes the first
  the current one; the speech bubble Lua reads `CurrentEvent` and calls `StoryEventEnded` on its last page,
  which moves to the next queued event (and reopens the bubble with it). `RepairAnvilForCoins` (needs 90
  `GrandLibraryCoins`; Unlock the anvil quest, -90 coins, `SaveAllValuesToFile`) queues "anvilunlock", whose
  Lua has no end handler: it stayed current, replaying, until the save was reloaded (plugin 0.6.0 ends it).
  `SpeechbubbleNew.TriggerPressed` advances a page (only if `canContinue`) and then calls the Lua
  `onDialogFinished(pageId)`.
- **Donation coins:** `PlayerLiving.GrandLibraryCoins` get/set are `ES3.Load/Save("grand_library_coins")`
  with GameHandler's settings (same as `GameHandler.SaveInt`); the glass adds each donated coin the same way
  and shows `DisplayedCoins` = that value. No run copy.
- **Tutorial room:** `GameHandler.ShouldSpawnTutorialRoom` is true while any player's
  `CompletedTutorialRoom` is false; `PlayerLiving.CheckCompletedTutorialRoom` sets save bool
  `completed_tutorial_room` on leaving the "start" room, then `RefreshNetworkHelperVariables`.

## Minimal relic example (from the old Item Modding Tutorial: OUTDATED syntax, see the game's `gamedata/items/*` for the current `ADVR.`-prefixed form)
```lua
function onLoad()
  pickup.name = "Test Item"
  pickup.desc = "Instakills lol"
  pickup.probability = 1        -- 0.0-1.0, chance the roll is valid
  pickup.maxAmount = 1          -- -1 = infinite spawns per run
  pickup.amountUses = -1        -- kills needed to charge, for marks
  pickup.price = 15
  pickup.tier = 1
  pickup.spawnsIn = {"boss","podest","secret","goldenChest"}  -- also: chest, shop
  pickup.supportedInMultiplayer = true
end

function onPickup()
  pickup.registerItem()   -- required: registers to inventory / active-pickup list
  -- pickup.registerUsable() instead, if pickup.isActivateItem = true (a "mark")
end
```
`onLoad()` and `onPickup()` are required for every item. `onPickupActivate()` only fires for active/mark items (`pickup.isActivateItem = true`). If the relic should sync in multiplayer, it needs `onPickupProxies(originalPlayerRef)` calling `pickup.RegisterItemNoSync()` — fires on *other* clients when one player picks it up.

Key globals available in item/potion/etc. Lua files: `pickup`, `potion`, `progress`, `modifier`, `player` (health, currentCash, currentKeys, PrimaryDamage/SecondaryDamage, crit chances, moveSpeed, noClip, TeleportTo(), DamagePlayer(), ResetPlayerStats(), OnDeath(), etc.), `game` (dropTableHandler, itemInterpreter, minimap, currentWorldGenerator, isMasterClient()/isProxy(), SpawnObject(), getEnemiesInRadius(), etc.), `helperMethods` (weapon color/trail helpers, `IsInFirstDungeon()`), `audio`/`sounds` (large enum of SFX IDs — see `PlaySoundLocal`/`PlaySoundNetworked`), `colors`/`col()`.

## Lua Callbacks (event surface)
The full table was in `lua-callbacks-reference.md` (deleted 2026-12-25 with the Lua route; in git history). The same events are `EventManager` fields on `GameHandler`, which the plugin listens to from C# (`Scout.cs`). Summary of what matters for **Archipelago integration** (location checks = things that happen; item grants = things we make happen):

**Candidate "location check" triggers** (fire when the player does something — map these to AP locations):
`onPickupTaken`, `onEntityDeath` (kills), `onRoomEntered` (first-time room visits), `onObjectCollect` (keys/coins), `onProgressBought` (shop purchases/upgrades), `JournalEvents.onPageCollected`, `POIEvents.onFound`, `onRunComplete`, `onAfterBossAreaGenerated`, `onFoodEaten`, `onItemBought`.

**Candidate "item grant" hooks** (how we'd give the player an AP item once it's received):
Direct field writes on `player`/`game` objects (cash, keys, stat multipliers) mirror exactly what relics already do in `onPickup()`/`onPickupActivate()` — so granting an AP item is just running the same kind of code a relic's Lua would run, but triggered externally rather than by an in-dungeon pickup event. `onGlobalTick` (fires every ~0.5s, configurable) is the natural place to poll "do I have a pending AP item to grant?" if no better event exists.

**Multiplayer-relevant:** `onPlayerRevive` (MP-only event), `onPartyDeath`, `onPickupProxies`, `game.isMasterClient()`/`isProxy()`, `onPreGameReload`/`onPostGameReload` (explicitly documented as firing "in both singleplayer and multiplayer").

## Room modding (separate system, not plain Lua)
Rooms/tiles are built with a dedicated in-game/standalone **Room Modder** tool (flatscreen or VR mode), not hand-written Lua — building blocks → tiles (4×4) → rooms, saved as `.room`/`.tile` files under `gamedata/<dungeon_type>/rooms|tiles/`. Test in-game via console: `test_room <room_file>` or `generator test_od <room_name>`. Only relevant to this project if we ever want to inject AP-specific rooms; likely out of scope for v1 (item/location hooking doesn't need custom rooms).

**Web room editor (2026-12-25):** the dev, Erthu, hosts a browser room editor at https://erthu.de/roommodder/, which the user pointed out. The changelog calls it "the web room editor": it checks room files, e.g. the `start-landing-closed` and other `start-` findings for later floors' start rooms, and it edits shaped `ground_4x4_stone_solid` cells. The dev's site is https://erthu.de/index.html, and the modding API reference is at `erthu.de/modding_docu.html`. **Not needed yet.** Use it if we ever add AP-specific rooms, such as an item room or a hub.

## Debug console (useful for dev/testing, `c` to open)
- `spawn <object> <amount>` — e.g. `spawn enemy_overgrown_slime 2`
- `applyupgrade <upgrade_id>` — instantly grants a relic/upgrade for testing, e.g. `applyupgrade erthu_double_knives`
- `player <field> <value>` — noclip, invincible, heal, health, maxhealth, cash, keys, movespeed, sworddamage, etc.
- `debug <field> <value>` — timescale, teleportboss/teleportchallenge/teleportshop, worldsize, applyallupgrades true (grants everything — handy smoke test), endrun true
- `test_room <room_file>` — load a specific room for testing

`applyupgrade` and `debug applyallupgrades true` are the fastest way to smoke-test that a custom item's `onPickup`/`onPickupActivate` code runs correctly without a full dungeon run.

## Not yet confirmed
- Full `erthu.de/modding_docu.html` class/property/global reference (JS app, not fetchable — the tutorials above cover the practical surface but the full reference may have more).
