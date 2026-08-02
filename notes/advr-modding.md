# ADVR modding reference

Sources: Ancient Dungeon VR Wiki (Fandom) pages saved locally to `fandomdownload/` and read in full on 2026-08-01 — `Intro_to_Making_Mods`, `Item_Modding_Tutorial`, `Room_Modding_Tutorial`, `Lua_Callbacks`, `Modding_SFX`, `Getting_Game_Files`, `Getting_started_with_modding_ADVR`, `Debug_Console_Documentation`, `Transferring_Saves_Files`, `Switching_to_an_old_version`; plus the ADVR Modding Tools VS Code extension page.

## Engine & runtime
- Base game: Unity/C#. Mods are written in **Lua**, run through **MoonSharp** (a pure C# Lua interpreter embedded in the game — confirmed by the wiki). MoonSharp only exposes what the host explicitly binds; nothing in any tutorial or the full callback list references `io.*`, `os.*`, or sockets. **Working assumption: no raw file or network I/O is available to mods** — everything is mediated through exposed objects (`pickup`, `potion`, `player`, `game`, `progress`, `modifier`, `helperMethods`, `audio`, `colors`, etc). Not yet empirically confirmed (roadmap step 3), but this is now a strong prior, not a guess.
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
- **Game's C# code:** `...\Ancient_Dungeon_Data\Managed\ADVR.dll` — viewable (not editable) via dnSpy on Windows. Confirms C# is read-only for modders; Lua callbacks are the only real modding surface.
- **Save files:** `C:\Users\<USER>\AppData\LocalLow\Erthu\Ancient_Dungeon\Slot_#\AncientSave_VERSION.es3` (plain JSON, `.bac` backup alongside). Don't hand-edit without backing up.
- Enable a mod in-game: Options panel → mods panel (right side) → toggle it on → press reload.

## Tooling
- VS Code + **ADVR Modding Tools** extension (`erthugames.advr-modding-tools`, free, requires VS Code ≥1.60). Auto-installs `sumneko.lua` as a dependency. Gives real-time linting, mod-structure validation, inline errors in the Problems panel, and a command palette action "Create New ADVR Mod" that scaffolds the folder + `mod.modinfo` for you. Also has a "Sort Translation CSVs" command for `language/english.csv`.
- `dnSpy` (Windows) to read the game's compiled C# (`ADVR.dll`) for reference — the extension changelog notes "Script class is no longer exposed [to Lua] due to security reasons," so expect the devs to progressively lock down what C# internals are reachable from mods.

## Minimal relic example (from Item Modding Tutorial)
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
Full table is large — kept in [`lua-callbacks-reference.md`](lua-callbacks-reference.md). Summary of what matters for **Archipelago integration** (location checks = things that happen; item grants = things we make happen):

**Candidate "location check" triggers** (fire when the player does something — map these to AP locations):
`onPickupTaken`, `onEntityDeath` (kills), `onRoomEntered` (first-time room visits), `onObjectCollect` (keys/coins), `onProgressBought` (shop purchases/upgrades), `JournalEvents.onPageCollected`, `POIEvents.onFound`, `onRunComplete`, `onAfterBossAreaGenerated`, `onFoodEaten`, `onItemBought`.

**Candidate "item grant" hooks** (how we'd give the player an AP item once it's received):
Direct field writes on `player`/`game` objects (cash, keys, stat multipliers) mirror exactly what relics already do in `onPickup()`/`onPickupActivate()` — so granting an AP item is just running the same kind of code a relic's Lua would run, but triggered externally rather than by an in-dungeon pickup event. `onGlobalTick` (fires every ~0.5s, configurable) is the natural place to poll "do I have a pending AP item to grant?" if no better event exists.

**Multiplayer-relevant:** `onPlayerRevive` (MP-only event), `onPartyDeath`, `onPickupProxies`, `game.isMasterClient()`/`isProxy()`, `onPreGameReload`/`onPostGameReload` (explicitly documented as firing "in both singleplayer and multiplayer").

## Room modding (separate system, not plain Lua)
Rooms/tiles are built with a dedicated in-game/standalone **Room Modder** tool (flatscreen or VR mode), not hand-written Lua — building blocks → tiles (4×4) → rooms, saved as `.room`/`.tile` files under `gamedata/<dungeon_type>/rooms|tiles/`. Test in-game via console: `test_room <room_file>` or `generator test_od <room_name>`. Only relevant to this project if we ever want to inject AP-specific rooms; likely out of scope for v1 (item/location hooking doesn't need custom rooms).

## Debug console (useful for dev/testing, `c` to open)
- `spawn <object> <amount>` — e.g. `spawn enemy_overgrown_slime 2`
- `applyupgrade <upgrade_id>` — instantly grants a relic/upgrade for testing, e.g. `applyupgrade erthu_double_knives`
- `player <field> <value>` — noclip, invincible, heal, health, maxhealth, cash, keys, movespeed, sworddamage, etc.
- `debug <field> <value>` — timescale, teleportboss/teleportchallenge/teleportshop, worldsize, applyallupgrades true (grants everything — handy smoke test), endrun true
- `test_room <room_file>` — load a specific room for testing

`applyupgrade` and `debug applyallupgrades true` are the fastest way to smoke-test that a custom item's `onPickup`/`onPickupActivate` code runs correctly without a full dungeon run.

## Not yet confirmed
- Exact behavior/location of the `mods_in_development` folder (faster iteration, no zip?).
- Whether `AppData\LocalLow\...\ADVR_Mods` or the exe-adjacent `Ancient_Dungeon\ADVR_Mods` (or both) is actually read on this Steam+SteamVR setup — verify empirically in roadmap step 2.
- Full `erthu.de/modding_docu.html` class/property/global reference (JS app, not fetchable — the tutorials above cover the practical surface but the full reference may have more).
