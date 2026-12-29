# Archipelago integration reference

Sources: `docs/adding games.md`, `docs/world api.md`, `docs/apworld_dev_faq.md`, `docs/network protocol.md` from ArchipelagoMW/Archipelago (`main` branch), read in full 2026-08-01.

## The two parts, recap
- **World** — Python package under `/worlds/<game>/` in an AP checkout. Defines items, regions, locations, access-rule logic for generation. Loaded automatically via `AutoWorld`.
- **Client** — bridge between the running game and the AP server, any language, talks to the server over **WebSocket**. For us: the MelonLoader plugin itself (`plugin/APClient/APConnection.cs`), see "First build" below.

## Recommended build order (from the APWorld Dev FAQ — don't do World-first)
1. **Game client proof-of-concept first.** Figure out how to grant one item and detect one location check in ADVR (not the whole game, just one of each). Separately, prove you can open a websocket to a real AP server — the suggested trick is generating a multiworld with an *already-supported* game and having your prototype client "pretend" to be that game, so you can test protocol handling before your own World exists.
2. **Then a trivial APWorld** — hardcoded, same items/locations every generation. Fastest path: copy `worlds/apquest/` (the repo's own minimal reference world) and edit it — this is explicitly the recommended starting template, not writing one from scratch.
3. **First real end-to-end test**: generate a multiworld with your APWorld, run a local server (`docs/running from source.md`), connect your real ADVR client, check one location in-game, confirm the item round-trips.
Rationale: infeasibility should surface early (hence client-first), and "is this actually fun to play" matters as much as "does it technically work."

## Client — hard requirements
- WebSocket, both secure and unsecure; must reconnect on drop.
- Must handle the server changing/reassigning its port for a saved connection.
- Send a `StatusUpdate` packet when the player completes the goal (this is how "victory" is reported — **not** related to generation-time "events", see below).
- **Location handling:** send a `LocationChecks` packet when the player does the in-game thing. If the client wasn't connected when a one-time action happened, it must detect and (re)send that check on next connect (e.g. by reading save-file flags) — checks must never be silently lost.
- **Item handling:** must be able to grant an item on demand at any time (items can arrive from other players' actions, whenever). Must handle receiving the *same* item more times than the game normally allows (starting inventory, item links, admin commands, cheats — no assumptions about count). Must handle items with no attributable player/location (server/admin-granted). Must track a "last processed item index" (persisted locally) against the `index` field on `ReceivedItems` to detect desync and know what's already been granted — this is how a reconnecting client avoids re-granting or missing items.

## Connection handshake
1. Client opens WebSocket → server sends `RoomInfo`.
2. Client optionally sends `GetDataPackage` → server sends `DataPackage` (item/location name↔id maps per game, with a checksum for cache invalidation — worth caching locally rather than re-fetching every connect).
3. Client sends `Connect` (game name, slot name, uuid, version, `items_handling` flags, tags) → server sends `Connected` or `ConnectionRefused`.
4. Server may immediately send `ReceivedItems` for anything queued.
5. Server broadcasts `PrintJSON` (join notice) to everyone.

`items_handling` bitflags on `Connect` (we'll almost certainly want all three set — see "remote items" below): `0b001` items from other worlds, `0b010` items from own world (requires 0b001), `0b100` starting inventory (requires 0b001).

## Key packets cheat-sheet
| Direction | Packet | Use |
|---|---|---|
| C→S | `Connect` | authenticate, declare game/slot/items_handling |
| C→S | `LocationChecks` | report checked location ids (dupes are fine, no-op) |
| S→C | `ReceivedItems` | `index` + list of `NetworkItem` to grant |
| C→S | `StatusUpdate` | report goal completion / client state (`ClientStatus` enum) |
| C→S | `Sync` | request a fresh `ReceivedItems` to resync after detecting a bad index |
| C→S/S→C | `Get`/`Set`/`SetNotify`/`Retrieved`/`SetReply` | server-side key/value "data storage" — could be handy for cross-process state beyond the core item/location loop, not required for MVP |
| S→C | `PrintJSON` | chat/system messages, can surface in-game |

`NetworkItem = {item, location, player, flags}` — `flags` bit 0b001 = logically-advancing, 0b010 = useful, 0b100 = trap.

## World — dev sequence (methods called in this order during generation)
`stage_assert_generate` → `generate_early` (read player options) → `create_regions` (place `Region`s + `Location`s, must include one named by `origin_region_name`, default `"Menu"`) → `create_items` (fill `multiworld.itempool`, item count must equal location count) → `set_rules` (access rules via `set_rule`/`add_rule`, e.g. `state.has("Sword", player)`) → `connect_entrances` → `generate_basic` → `pre_fill`/`fill_hook`/`post_fill` → `generate_output` (write the actual mod/patch file consumed by the client) → `fill_slot_data` (small JSON blob sent to client on connect, e.g. selected options).

Core concepts: **Region** (logical container, not necessarily a physical dungeon area — could map to "run number N" or "floor type" for us), **Entrance** (region→region transition with an access rule), **Location** (a checkable spot, `name`+`id`, lives in a region), **Item** (`name`+`id`+classification: `progression`/`useful`/`filler`/`trap`), **Events** (generation-only fake item+location pairs used purely for logic/spoiler clarity, e.g. "Defeat the Beast" — never sent over the network, not the same thing as `StatusUpdate`).

Starting point recommendation for us: copy `worlds/apquest/` as the skeleton once we're ready to write code, per the FAQ's own advice.

## Multiplayer — the scope question is basically answered
Per the `network protocol.md` **Coop appendix**: Archipelago already has native same-slot coop, server-facilitated, no special world code needed:
- If a world is a **"remote-items" game** (an `AutoWorld` attribute), *every* client connected to that slot receives *every* item for that slot, always — the server doesn't try to guess who "already has" what.
- Multiple clients (i.e. multiple physical players) can connect to the **same slot** simultaneously. To see a coop partner's location checks reflected on your own client, listen for `RoomUpdate` → `checked_locations`.

This maps cleanly onto both readings from `open-questions.md`:
- **Standard AP multiworld:** each ADVR instance = its own slot, one client, unaffected by any of this.
- **ADVR's native co-op:** each physical co-op player in one ADVR session runs their own lightweight client bridge, all connected to the *same* AP slot. Because ADVR is a remote-items game (our client would always set all `items_handling` flags), every co-op partner automatically receives every item the party finds, and each partner's location checks show up for the others via `RoomUpdate`.

**Recommendation:** build the client as fully remote-items (never locally-implement item placement) from the start — it's already the simplest option per the World API doc ("you have to implement remote items anyway"), and it's what makes same-slot coop work for free. Local items would only be relevant if we later wanted fully-offline single-slot solo play without an AP server, which isn't a stated goal. Worth a quick confirmation with the user before locking this in, but no architecture blocker remains.

DeathLink (optional, standard AP feature): a `Bounce` packet variant broadcast to all clients tagged `DeathLink` when one player dies, so their deaths can trigger deaths elsewhere. Thematically fits ADVR's existing `onPlayerDeath`/`onPartyDeath` callbacks well — worth considering as a fun opt-in later, not required for MVP.
Our DeathLink (2026-12-27): sent on the player's death in a run ("<slot> died in <floor>.", the player is told);
received in a run kills the player, outside a run (home base, Horde, Soul Delve) only shows the message.
Give Up counts unless the YAML option `death_link_give_up` is off; closing the game never sends one.
A death while disconnected isn't sent or kept for later (a late death would surprise the others); the
player is told "not sent, not connected" (0.6.0). Deaths of others during a disconnect are missed (the
server doesn't replay bounces).

**Disconnects (plugin 0.6.0):** play goes on; the save stays bound and plays from the seed's record. Checks
are recorded there and all re-sent on every reconnect; the server re-sends the whole item list and only
unseen items are given; the goal is re-sent. Retries after 5 s, 10 s, then every 20 s, wss then ws (15 s
timeout each); .NET 6's keep-alive only sends, so a silent network loss shows when the socket errors
(about a minute). The player sees "connection lost" (once per drop, `APConnection.OnLost` from `Pump`) and
"Reconnected to Archipelago". A refused reconnect stops retrying and says so. Played 2026-12-28 (server
stopped and restarted mid-run: offline checks sent, each item once). A save is tied to seed + slot name,
not the address, so a room back on a new port opens from the menu (user, 2026-12-28: don't require the same
login details). Not handled: entering the new address mid-session (the connect window shows only on the
first Start/Continue per launch, so the player restarts the game). Connecting: `APConnection.Start` sets
Connecting itself and drops the last connection's unhandled packets; a stopped loop's late state writes
and packets are ignored (0.6.1: the window once missed a connect).

## First build (apworld 0.1.0, plugin 0.4.0, 2026-12-26)
Built after the user's go-ahead; tested by generation and against a local server, **not yet in game**.

**Tables, one source.** `tools/build_ap_tables.py` reads `data/beast_win_reviewed.csv` (In first
pass = Yes), `relic_list.csv` and `quest_list.csv` and writes `apworld/ancient_dungeon_vr/data/`
`locations.json`, `items.json`, `quests.json`. The plugin embeds the same two JSON files, so ids
always match. Ids are stable: a rerun keeps every existing (category, key) id; new rows go at the end
of their block. Location base 7 770 000 (floors idx*100, boss +1; relic 2000, quest 3000, bestiary
4000, poi 5000, talk 6000, crystal 7000, weapon_part 8000, augment_slot 8500, augment 9000, insight board
9500). Item base 7 780 000 (filler 100+, traps 110+, floors 200+, Heart Container 300, Augment Crystal
301, parts 310+, food 400+, insight upgrades 500+, bestiary entries 1000+, POI entries 1500+, relics
10 000+). Result: 447 locations (relic 148, bestiary 101, quest 63 = 39 easy + 24 difficult, insight
board 24, poi 17, crystal 25, augment_slot 16, weapon_part 13, talk 12, floor 11, augment 9, boss 8),
324 item kinds.

**apworld** (`apworld/ancient_dungeon_vr`, AP 0.6.7 layout like `worlds/apquest`): `archipelago.json`,
options (Easy Quests on, Difficult Quests off, Heart Containers 0-5 = 5, Allow Progression in Rare
Checks off, Trap Chance 0, DeathLink; presets Short / Everything / Hard), regions = the route map
above (Heart Containers since apworld 0.3.0: GM/LD 1, Cradle 2, i.e. 2 and 3 hearts; capped by the
option), goal event "Defeat The Beast" in The Cradle. Locations are EXCLUDED (filler only) when uncertain
(none left since apworld 0.3.0), a grind (They Belong in a Museum, Reliquary Carry), `filler_only`
(reason in the table: golden food quests, Untouchable Trek, Tome/Flail augment slots and augments) or rare
(luck-based: relic finds, crystals, aberrant/special enemies, POIs that don't always spawn and their
creatures Clarence and Arcane Rift) unless the rare option is on.
Rules worth knowing: quest chains follow `achievement.predecessors`; relic Volatile Heart needs The
Savant's chain (`RELIC_AFTER_QUEST`, its unlock); food and the 26 tier-3 relics
become progression only when quests need them; weapon-part pickups need floors only (parts spawn by
the save's pickup counts), using a weapon needs all its part items; Sword/Crossbow augment slots and
augments need the weapon + 10 Augment Crystals (all 8 slots cost 12, anvil gives 2; the plugin never
refuses a purchase, user 2026-12-27, so crystals spent on Tome/Flail slots first can delay them);
Tome/Flail ones hold filler and keep the 22-crystal rule. "10 Insight" is defined but kept out of the pool (no setter found).
Tests: `apworld/ancient_dungeon_vr/test` (48 tests) plus AP's general tests, all green; 200+ solo
seeds and 5-player mixes generate.

**Release files:** `py tools/build_apworld.py --ap <AP source>` runs the tests, writes the YAML
template and presets to `yaml/` with AP's own generator, and packages `dist/ancient_dungeon_vr.apworld`
(Launcher "Build APWorlds"). Docs inside the apworld: `docs/en_Ancient Dungeon VR.md`, `docs/setup_en.md`.

**Client (plugin 0.4.0).** Own websocket client (`APConnection.cs`: `ClientWebSocket` +
`System.Text.Json`, wss then ws, permessage-deflate, reconnects with backoff; Archipelago.MultiClient.Net
was rejected because its Newtonsoft dependency clashes with the game's). Connect with items_handling 7,
data package cached by checksum, `Sync` on an index gap, LocationChecks resent in full on every
connect, StatusUpdate 30 for the goal, DeathLink by Bounce. Since plugin 0.6.0 the player connects in the
game's main menu ("Save slot menu" below); `UserData\MelonPreferences.cfg` [ADVRArchipelago] keeps
Enabled and the last used Server, Slot and Password (the menu's prefill). Server "offline" = offline test
mode with `tools/ap_send.py`.
Files: `GameData` (tables), `Session` (per-seed state), `SaveGuard`, `SlotGate` + `ApMenu` (save slot
menu), `Checks` (hooks + scans), `Grants` (item effects), `Anvil` (anvil locks, anvil talk), `ItemLocks` +
`Logos` (locked relics and food), `Gates` + `Floors` (barriers), `SoulDelves`, `Messages`,
`Scout`/`Probe` (test logging).
**Messages:** the game's own popup. Checks, items, floors opening, traps: `Messages.Show`, one at a time,
raised MessageAngle (20) degrees. Notices (plugin 0.6.1, user 2026-12-28: "so they don't get ignored as another
check"): blocked and refused things (locked relics, weapons, augments, sealed ways, not enough insight, Soul
Delves), connection (lost, reconnected, refused, not connected), DeathLink, save binding and backups, the goal:
`Messages.Notice`, straight ahead where the game puts its own, shown at once beside the raised queue, 1.5×
as long, the same text within 5 s once.

**Save slot menu (plugin 0.6.0, user 2026-12-27; played 2026-12-28, user: "this looks really good").** "With the mod installed, you can start
a save slot and are asked if this is an Archipelago save slot and confirm. After that, you have to enter
the appropriate Archipelago dependencies to enter the save slot. After that, whenever you load that save
slot, it will ask for those dependencies again. All of this should be built with in game assets and match
smoothly with the menu layout of the game."
- Where: picking a slot in the game's save slot window only reloads the game into it; the save is entered
  with Start (`UIMainMenu.CloseMainMenu`) or Continue (`ContinueLastRun`). `SlotGate` stops those the first
  time per session (`UIMainMenu._enteredOnceThisSession` false; later in-game calls such as the run
  preparation's pass through). Fresh save (no binding, no progress): the question. Bound save: the connect
  window. Vanilla progress: straight in, vanilla. The choice is per slot per launch
  (`SaveGuard.Choose`); until the player connected, nothing is active (verdict NotChosen), also behind the
  window.
- Question: a copy of the delete confirmation (`ConfirmSaveSlotDeletion`), over the menu's buttons like
  the game's own dialogs: "Is Save Slot N an Archipelago save slot?" Yes, Archipelago / No / Back. No =
  vanilla this time (asked again next time while the save is still fresh).
- Connect window: in place of the main menu panel (`MainMenuPart` hidden), the delete confirmation's grey
  panel emptied, the save slot window's title style, fields Server / Slot name / Password (the multiplayer
  room code box's look on a copied keyboard key, pressed to type into it), the multiplayer join window's
  keyboard (`bgKeyboard`: QWERTY + Del) with a digit row, Shift (letter case), `. : - _ /` and Space added
  from copies of its own keys, a status line, Back and Connect (the confirmation's green buttons).
  Prefill: a bound save's stored server and slot name (`Session.Peek`), else the last used; the password
  when the server is the last used one. Connect: `APClientMod.Connect` (saves them as last used); a bound
  save opens only on the same seed and slot ("belongs to another seed or slot" otherwise); refused and
  unreachable servers show on the status line (it keeps retrying until Back).
- Built when opened and destroyed when closed, in `MainMenuCanvas` (it has the VR pointer raycaster).
  Copies lose their `LocalizationKey` (would overwrite our text), the delete script and layout groups;
  every copied button gets a fresh onClick (the old persistent calls point at the game's windows). If a
  piece isn't found, the save starts with the last used settings, as before 0.6.
- Not built: an offline "play anyway" when the server is down (a bound save then can't be entered).

**Save safety (user: "Nothing ever gets deleted progress wise").** AP acts only on a save bound to the
seed: the game's own save value `ap_binding` = "seed|slot" (or "offline"). A fresh save (no `good_luck`
quest, no crossbow part) is bound once the seed is known; any other save stays fully vanilla (no
barriers, locks, checks or writes). Per-seed state lives outside the save in
`UserData\ADVRArchipelago\seeds\<seed_slot>\state.json` (atomic write + `.prev`, plus `journal.txt`).
Backups of the whole `Slot_N` folder + `save_metadata.json` go to `UserData\ADVRArchipelago\save_backups`
on binding, on the first load of a bound save each launch, and before any `ResetSaveSlot` (the menu's
delete). Nothing is ever pruned. The only save writes: `ap_binding`, the crystal balance
(`augment_crystals`), coin donations from items (`grand_library_coins` + `ap_donation_coins_granted`,
the coins added so far, written together so no item is added twice or lost) and, with Skip Tutorial Rooms,
`completed_tutorial_room`. Picking or deleting a slot reloads the game into it: a new GameHandler makes an
active save be evaluated again at once (`SaveGuard.OnGameReloaded`, checked every frame), and a deleted
slot's "Archipelago" answer is forgotten (0.6.1; the fourth test found 6 s of writes into a fresh slot
nobody had chosen yet). Several saves may be bound to one seed; they share its per-seed state (checks,
items).
**Restore on bind and co-op catch-up (plugin 0.7.0, user 2026-12-28: option A, both from the start, no
question; not played yet).** `Restore.cs`: at the home base, outside runs and talks, every check the seed has
done (its own record plus the server's checked_locations) is written into the save the way the game leaves
it: talk flags (the speech bubble Lua's end handlers), quests CompletedButNotClaimed with predecessors (the
player claims rewards; `Unlock()` avoided, it sets Steam achievements), bestiary kill count 1, `poi_<id>`,
found crystals, weapon part pickup counts and `story_X`, augment slots bought, augments (`OnBuy`),
`completed_tutorial_room` after Good Luck. Runs when a session opens, on each home base arrival and when the
server reports checks; adds only; backup once per launch ("restore"). These are the save writes beyond the
list above. A release on the server marks every location checked, so everything is then written.

**Insight (user, 2026-12-26):** doing things in game never pays insight; only received items do:
"Bestiary Entry: X" (101, the creature's own amount from the game's enemy registry: 1 each, bosses 5;
`data/bestiary_insight.json`), "POI Entry: X" (17, `poi.insightOnFind` 3-8), each **× 4** (user, 2026-12-27:
948 in all, more than the board's 673; `items.ENTRY_INSIGHT_SCALE`, sent as slot data
`entry_insight_scale`, older seeds 1), and "10 Insight" (YAML `insight_injections`, 0-10, default 5; "25
Insight" no longer used, id kept). The plugin's balance = received insight - prices of board purchases
(`Insight.cs`), shown on the board's number; the game's own count is ignored.
**Insight board both ways:** the Acolyte's 24 upgrades (`data/insight_upgrades.csv`, 673 insight in all) are
checks "Insight Board: X" (normal price, next in a chain opens after buying the one before, as vanilla)
and items "Insight Upgrade: X" (the effect). `IsBought` follows the item except inside the board's UI.
Board checks within 2 purchases (Hidden Passages; Devilish Deals, Exotic Delicacies, Jackpot Junction,
Orbs Galore: 58 insight) hold anything (user, 2026-12-26): their rule is 58 counted insight. Counted =
the "10 Insight" items, then the entries that pay most, until 58, made progression_skip_balancing
(`items.count_early_board_insight`); `world.collect` adds their value to the state count `_insight`. The
plugin never refuses a purchase (user, 2026-12-27: "do not restrict the player from buying what they
want"; 0.5.1 kept insight and crystals back), so spending elsewhere first can delay these checks. Deeper board checks are EXCLUDED and never hold our insight items
(finite currency). Generation fails if the pool's insight is below 673 (a data mistake).
**What checks show (user, 2026-12-27):** in the dungeon only whose item ("Bob's item" / "Your item", name
and description of a logo relic, shop or not); at home base the name says whose item and the description
names it: insight board upgrades, and coin augments until bought (then their own text, since the augment
is still what the player equips). No progression/useful/trap wording. `Scouts.cs` (scouts relic, board
and augment locations).
**Coin augments (user, 2026-12-27; built in apworld 0.4.0 / plugin 0.6.0):** the 9 coin augments in the
blacksmiths' shops (Sword & Knife: Honed Edge; Crossbow & Dagger: Tethered Bolt, Bodkin Blade; Flail & Bomb:
Condensed Links, Spliced Links; Tome & Wand: Mana Surge; Viscous Coating in the Sword, Crossbow and Flail
shops) stay checks when bought, and each has its own item "Augment Unlock: X" (useful, `ITEM_BLOCK`
augment 600-606): a bought augment can't be attached to a slot until it arrives
(`Anvil.cs`: the augment button refuses, and `WeaponComboDiskRepresentation.EquipAugment` refuses the
attach that follows a purchase; seeds from 0.4.0 on). Viscous Coating is one check "Augment: Viscous
Coating" (key `any:viscous_coating`, id 7779008 kept; 7779001/7779005 retired) and one item: the game keeps
one progress id for it in all three shops, so buying it once counts everywhere (test 2026-12-27). Its rule:
slots of any of the three weapons. So 7 items for 7 checks; 435 checks. Until 0.5.x the purchase also
unlocked the augment (a live test showed it attachable right after buying).
**Weapons at the anvil (user, 2026-12-27; plugin 0.6.0):** a weapon whose part items haven't all arrived
can't be picked from the rack (`ProgressShopBeastBlood.Pick`), and its slots and augments can't be bought
or attached (`OpenSlotBuyForCrystals`, the augment button, `BuyAugment`): the anvil itself follows the
vanilla pickups and the Blacksmith's talk (third test: crossbow slots buyable with 0/3 part items).
**Augment Crystal Injections (YAML `augment_crystal_injections`, 0-10, default 0):** extra "Augment
Crystal" items on top of one per crystal check.
**Skip Tutorial Rooms (YAML `skip_tutorial_rooms`, default off):** a fresh save's runs start in the
tutorial room until the save says `completed_tutorial_room` (the game sets it on leaving that room); the
plugin sets it at home base before the first run, the way the game does (then
`PlayerController.RefreshNetworkHelperVariables`).
**Coin donations (user, 2026-12-27):** "20 Coin Donation" (YAML `coin_donations`, 0-10, default 5): 20
coins in the donation glasses, added at home base and, since 0.6.0, inside a run (`Grants.CoinDonations`;
`PlayerLiving.GrandLibraryCoins` reads and writes the save itself, so the game holds no run copy). Random filler is only
10 Coins and Heal (plus traps: Damage Trap half a heart, Slow Trap 30 s).
Upgrades that gate checks (all progression): A Point of Interest (every POI, POI creatures, Grand
Cartographer, Second Sight), Hidden Passages (secret-room quests; with Devilish Deals the SPECIAL-pool
relics: statues/secret rooms), Orbs Galore (orb quests, Alchemist's Mark), Exotic Delicacies (steak,
dragonfruit), Gourmet Selections (yam, beet, plum, pear, orange, cheese, chicken), Jackpot Junction,
Shiney Slimey (Golden Slime), Willful Hearts (5 Heart relics), Precious Pottery (golden pots). Hidden
board milestones `prog_X_unlocked` (open later quests) follow the same items.

**What items do:** floors/connectors open barriers; relics and food stop being ghosts; weapon = usable once
all part items arrived (no save writes): the `IsUnlocked` postfix alone didn't hold (live test 2026-12-26),
so the prep screen's weapon button refuses and shows "(locked: n/N parts)", and a locked combo is swapped
for Sword & Knife in `GetSelectedWeaponCombo`/`GetPlayerWeaponCombo`/`Inventory.ApplyWeaponCombo`. The other way
(all part items, fewer pickups; plugin 0.6.1): the prep screen's button runs the weapon's Lua `isUnlocked`
itself, which reads `story_crossbow`/`story_tome`/`story_flail` (set by the pickups), so `GameHandler.LoadBool`
answers those from the part items while `ApplyWeaponInfos` runs (only there: the "collect all parts" quests
read the same flags and stay with the pickups). The anvil's weapon model shows the parts picked up. Heart Containers set each new run
to 1 + N hearts (+1 at once if one arrives mid-run); crystals: balance at home base = received + 2
(anvil gift, counted since 0.6.0: the quest's `Unlocked` stays false at CompletedButNotClaimed, so 0.5.x
never added it) - bought slot prices; one-shots (coins, heal, traps) inside a run, one every 1.5 s. AP
relics are forced into the relic pool (`HasUnlockedItem` postfix). Arena and Soul Delves are outside
AP: no checks, locks, grants or DeathLink there.

## ADVR route map and region logic (decided 2026-12-25)
From `gamedata/world/world_graph.json` (ea0.1.11.2) plus the user's explanation. Connectors (C) have no boss. "drop" = a way down after the boss, or at a connector's end. "side" = a side opening after the boss. "gate" = a connector gate inside the floor.

| Floor | Kind, tier, boss | Ways on |
|---|---|---|
| Overgrown Gatehouse | main 1, King Slime | gate → Entangled Thicket; drop → Infested Dungeon; side → Maggot Caves |
| Entangled Thicket | C | end → Sunken Courtyard |
| Maggot Caves | C | end → Noxious Sewers |
| Sunken Courtyard | alt 2, The Gardener | drop → Forgotten Library, Whispering Rooms |
| Infested Dungeon | main 2, Doomshroom | drop → Forgotten Library |
| Noxious Sewers | alt 2, The Swarm | drop → Forgotten Library, Whispering Rooms |
| Forgotten Library | main 3, Rabid Bestiary | drop → Gloaming Mines; side → Scorched Archives |
| Scorched Archives | C | end → Luminous Depths |
| Whispering Rooms | alt 3, Cursed Masterpiece | drop → Gloaming Mines, Luminous Depths |
| Gloaming Mines | main 4, Elder Skeleton | drop → The Cradle |
| Luminous Depths | alt 4, Crystal Prism | drop → The Cradle |
| The Cradle | main 5, The Beast (goal) | none |

Graph rule `og_early_maggot_caves`: in 15% of non-challenge runs, if the save has the Maggot Caves gate open, the Maggot Caves entrance moves inside the Gatehouse with no gate, replacing the after-boss side opening. Plugin 0.2.0 makes the save's `gatesOpen` follow the AP unlocks at run start, so this only happens once the connector is unlocked. Route tag `elevator_detour` ("Ancient Elevator Short Detour") exists too; unknown how it is triggered.

**Region logic for the apworld** (each region needs its own unlock item plus a reachable region that leads into it; items persist across runs, so "reachable" = some run can get there):
- Overgrown Gatehouse: start.
- Entangled Thicket: ET Connector. Sunken Courtyard: ET Connector + SC Floor.
- Infested Dungeon: ID Floor. Maggot Caves: MC Connector. Noxious Sewers: MC Connector + NS Floor.
- Forgotten Library: FL Floor + (SC or ID or NS). Whispering Rooms: WR Floor + (SC or NS).
- Scorched Archives: SA Connector + FL. Gloaming Mines: GM Floor + (FL or WR).
- Luminous Depths: LD Floor + (SA or WR). The Cradle: TC Floor + (GM or LD). Goal: The Cradle Boss.
- Locations per region: "Reach X" (not for the start floor), "X Boss" (floors only), "X Relic 1-3". Sphere 0 is just the Gatehouse's boss and 3 relics, so one of ET Connector, ID Floor or MC Connector must land there (or be precollected). Combat difficulty (relics/power needed for deeper bosses) isn't modeled yet.

## Archipelago logo art (2026-12-26)
**Rule (user): no generated art.** Use only the AP project's own human-made logo files, and credit
them in the release readme. No repo of 3D or voxel AP logos exists. In
https://github.com/ArchipelagoMW/Archipelago:
- `data/icon.png`: the six-circle AP icon, 512 px, flat colours.
- `worlds/factorio/data/mod/graphics/icons/ap.png`: 128 px shaded version (Factorio's item icon).
- Pixel versions made by other AP game devs: `worlds/lufia2ac/basepatch/ap_logo/` (SNES tiles) and
  `worlds/cv64/data/ap_icons.bin` (modified by Liquid Cat). Check each one's own licence file first.
- **Licence:** the icon is © 2022 Krista Corkos and Christopher Wilson, CC BY-NC 4.0
  (https://creativecommons.org/licenses/by-nc/4.0/): free to use with credit, no commercial use.
- **Don't use** the website wordmark in `WebHostLib/static/static/branding/` ("All rights reserved").
- **In use (user, 2026-12-26): the 2D `data/icon.png`, unmodified, in place of a 3D logo for now.**
  Copy at `plugin/APClient/Resources/ap_icon.png` (embedded in the DLL) with `AP-LOGO-LICENSE.txt`.
- Fit with the game: relic models are the relic's 23x23 sprite extruded into blocks by `ItemCreator`,
  so a pixel-sized version of the logo becomes a blocky 3D relic the game's own way.

## First pass scope (user, 2026-12-26)
- **Goal: Beat The Beast once.** Anything that needs a Beast win first (relics, quests, POIs, enemies,
  NPC talks, upgrades ...) is **not** a check and not in the pool for now. The availability sheet tab
  (**Beast Win** tab of the shared sheet, built from `data/beast_availability.csv` by
  `tools/beast_availability.py`; Prior to / After Beast win) decides what counts; only "Prior to Beast win" is in. **Reviewed by the group 2026-12-26**: column
  "In first pass" = Yes marks the 431 first-pass rows; snapshot in `data/beast_win_reviewed.csv`.
- **Sections in the first apworld:** floors/connectors, bosses, relics (required) plus **quests, POIs,
  arrowed NPC talks (and anvil repair), weapons and crystals (parts, augment crystals, augment slots,
  beast-blood augments), bestiary, food**. Not in the first pass: lore pages, Soul Delve, horde mode.
- **Hearts:** the player **starts with 1 heart container in total**; up to **5 permanent heart
  containers** can be sent as items (replaces the earlier "heart container, current run only" filler).
- **Build decisions (user, 2026-12-26, final before the first full build):**
  - Checks = the Beast Win tab rows with In first pass = Yes, minus: **food** (food types are unlock
    items only: see-through until received; picking up/eating is not a check), **gold keys** (skipped
    entirely, neither items nor checks), **arena/Horde** (all out again, incl. Mock the Cradle, Arena
    Veteran, the Acolyte arena talk; Jousting Lance back to "left out"). **Coin-bought augments stay
    checks** (beast-blood ones are out); augment slots and crystals stay.
  - Hooks already seen in scout logs: QUEST_DONE (fires in-run when a quest completes), BESTIARY_NEW
    (first kill, in-run), AUGMENT_CRYSTAL, POI_FOUND_FIRST, NPC_STORY_ENDED, relic pickup, floor/boss,
    Beast death. Weapon part pickups are in the save (specialEventsFound + story_*_pickup_count): hook
    the method that records them. Augment slot purchase: hook to find, confirm live.
  - **Scorched Archives: option A** - a "Scorched Archives Connector" item opens the gate (gold keys
    and the Hunter's key talk bypassed); reaching it is the check, like every other floor.
  - YAML: Easy quests and Difficult quests are two on/off options; filler (coins, +10 insight, heal)
    in; traps (take damage, slow down) in but off by default.
  - Arena mode must never fire checks (`Checks.Send` guard; the arena walks currentFloor).
  - Tests 3-6 (item grants, locked relics in the pool, real server connection, 0.3.7 leftovers) are
    done live in one session on a fresh save after the build.
- **Saves: every AP seed starts on a fresh, empty save slot** (replaces the 2026-12-25 decision that AP
  runs may use the normal save): first-time checks (bestiary, POIs, quests ...) only fire once per save.

## Check and item design (decided with the user, 2026-12-25)
Required sections: **floors/connectors, bosses, primary relics**. Every other section is an option (build them as options from the start, test options at the end; keep this list current). The test watcher's auto-unlock is test-only: in the real game unlock items come from the multiworld.

| Section | Locations (checks) | Items | Default |
|---|---|---|---|
| Floors & connectors | Reach each floor/connector | "X Floor" / "X Connector" unlocks (one each, no Progressive Depth) | required |
| Bosses | Beat each floor boss | — | required |
| Primary relics | **First appearance of each unique relic, anywhere** (not floor-based). It shows as a 3D Archipelago logo instead of the relic; hovering shows what it sends ("Power Star for SM64"). Grabbing it sends the check. | One unlock item per relic. Until unlocked, the relic appears **transparent and can't be picked up**; once unlocked it's normal. | required |
| **Food** (settled 2026-12-26) | none: "Food pickup is not a check, just the ability to pick up food is a check" (user) | One unlock item per food type (`ItemFood.FOOD_TYPE`, all 12). Until unlocked, that food spawns but is **see-through and can't be grabbed or eaten**. | always in |
| Bestiary | First kill of each enemy (104) | — | option |
| Lore pages | Each page (50) | — | option |
| Quests | Completing a quest, in tiers: **Easy** and **Difficult** (2+ tiers, each an option). Sorted in the shared sheet's **Quests** tab (from `data/quest_list.csv`) in two columns: **Mode** (Dungeon Mode / Horde / Soul Delve / Not a Check) and **Difficulty** (Easy / Difficult / **Happens after beating game at least once**: impossible before the Beat The Beast goal ends the AP run, so excluded for now). **Group's final sort (read back 2026-12-25, saved in `data/quest_list.csv`): Dungeon Mode 39 Easy + 27 Difficult + 23 after-beating-the-game (excluded for now); Soul Delve 3 (disabled section); Horde 2; Not a Check 10.** Seer-ious Work counts as Dungeon Mode (but it belongs to the Soul Delves: not a check since apworld 0.3.0, user 2026-12-27). So the Quests options are Easy Quests (39) and Difficult Quests (27) | Quest relic rewards are covered by relic unlocks | option |
| POIs | Discovering each POI (17) | — | option |
| Weapons | Each weapon part, each finished weapon, augment crystals (weapon slots), beast-blood weapon enhancements | the same things as items | option |
| Horde mode | **First pass (user, 2026-12-26):** the Acolyte's arena talk (unlocking arena mode), Mock the Cradle (beating arena mode) + its relic Jousting Lance, the Arena Veteran crystal. Not Ride the Waves (score 750, too hard) or the arena curse relics. Checks must not fire from floor/boss/relic logic in arena mode (the arena moves currentFloor). | arena unlock comes from The Bestiary quest (45 unique kills) | option |
| **Soul Delve** (= the Seer's "Memories", 8 delves; "sealed souls") | everything delve-related goes here | — | **disabled, and blocked in game** (user, 2026-12-26: players get no access at all; `SoulDelves.cs`, plugin 0.3.7) |

- **Goal:** release with **Beat The Beast**. Later options: finish New Game+, finish New Game++. Beat Horde mode much later (maybe after release).
- **Insight** comes from the normal sources (bestiary finds, relics ...); players spend it on whatever insight upgrades they like. "+10 Insight" is a filler item.
- **Filler:** coins, keys, heart containers, +10 insight. **Bonuses/traps:** heal 1 heart, take 1 damage, speed up (Flickering Orb effect), slow down (Lethal Orb / Curse of Leaden Feet effect), possibly slow time (Potion of Focus).
- **More decisions (user, 2026-12-25, later):**
  - **Every arrowed conversation = check** (user, 2026-12-25 evening; widens the first-talk rule below): each home-base conversation the game marks with an arrow over the NPC, including later story beats such as the Blacksmith's crossbow talk after its parts are found (save flag `story_crossbow_dialogue`). Detection to confirm in the next test.
  - **NPC first talk = check:** talking for the first time to each NPC marked with an arrow: **the Blacksmith and the desk NPC at the start of the home base**. The desk NPC is **the Acolyte** (user confirmed 2026-12-25 evening; they first called him "the scribe"). Game files: `speechbubble_studious_acolyte.lua`, story id `acolyte`, intro line "Greetings! You are the very first adventurer to arrive!", takes notes through the scrying glass. The game's separate "The Scribe" (`speechbubble_scribe.lua`) only murmurs gibberish and has no story; probably the Scribe's Annex POI NPC. Detection: `HomeBaseStoryHandler.StoryEventEnded(npcId)` already fired for `acolyte` then `blacksmith` on the fresh save (their "introduction" story events). Two easy checks right at the start. Part of the required set unless the user says otherwise.
  - **Blacksmith's anvil repair = check** (user, 2026-12-25 evening): repairing the anvil (90 coins donated) is its own check. It is also the Easy quest "The Blacksmith's Anvil" (`the_blacksmiths_anvil`): count it once, not in both sections.
  - **Ideas from the user, mid-run 2026-12-25 (not settled):** a check for using each **bandit box** (shop gimmick; types seen: KeyForCoins, CoinsForMarkCharge; hook `ShopGimmick.GiveReward` already works) and for using each **orb** (15 in `data/game-catalog.md`; the orb event `PotionEffectStartedEvent` can't take a C# listener, so it needs a method hook). To settle: first use of each type/orb, or something else.
  - **Augment slots** (user, 2026-12-26): repairing the anvil always gives **2 free augment crystals** (vanilla default, not checks). **Unlocking an augment slot is the check** (`ProgressShopBeastBlood.OpenSlotBuyForCrystals`). Dungeon crystals may simply not appear on a given run (random), so a missing crystal isn't a bug.
  - **Weapons:** 4 full weapons, each its own entity. Weapon parts are pickups found along the way; the weapon is built at the home base from its parts. Needs a full test of the parts flow.
  - **Bestiary:** all entries count (104); the user knows of no horde-only enemies.
  - **Death Link:** include as an option, plus a sub-option for whether **quitting/abandoning a run counts as a death** and sends a Death Link (user, 2026-12-25).
  - **Relic unlocks:** keep all 164 non-horde relic unlock items in the pool.
  - **Starting state:** as discussed: the Gatehouse (start floor) and the starting weapon, nothing else unlocked.
- **Augment crystals: one check per `AugmentCrystalId`** (hook `SpecialEventGraph.CollectCrystal`, confirmed 2026-12-26): 16 floor + 9 event crystals in the main game; delve, NG+ and arena crystals belong to their own sections. **Augment crystals** are not tied to Soul Delves: delves are only one source. Like weapon parts, crystals are **picked up in the dungeon** (user); each pickup is a Weapons-section check. Hooks to confirm in a scout session (`SpecialEventGraph.CollectCrystal`, `SpawnAugmentCrystal.MetRequirement`, `AugmentCrystalItem.SpawnCrystals`).
- **Relic pool:** all primary relics can appear from the start, even ones a fresh save locks behind quests: as the AP logo until checked, then a transparent, ungrabbable ghost until the unlock item arrives, then normal (user agreed).
- **Primary relics:** exact list later. Horde-mode curse relics (`arena_curse_*`, pools ARENA_CURSE / ARENA_SUPER_CURSE, 16) are never primary. The user and friends sort relics into **Progressive / Important / Filler / Horde-Only** in a shared Google Sheet, "ADVR Archipelago - Relic Categories" (https://docs.google.com/spreadsheets/d/1G4QXMK-Lwv784mahy1yn1l7gf4H97IjgL8WAtnjxh2A/edit), uploaded from `data/relic_list.csv` (180 relics: effect, tier, price, game pools, vanilla quest unlock). Read back 2026-12-25 (rankings copied into `data/relic_list.csv`, column Category):
  - **No Progressive relics.**
  - **Important (13)**, small stackable boosts that are very nice to have: Bloody Fingerprint, Fickle Teetotum, Fragranced Letter, Gold Tooth, Gruesome Trophy, Heartstring Harp, Lost Lodestone, Ominous Fingerprint, Penny Whistle, Three Leaf Clover, Toy Piano, Two-Headed Coin, Weak Link. AP classification `useful`. **Placement: roughly the front half of the seed** (user: "just a gist", keep it simple; e.g. mark them `useful` and keep them off late-game locations, no custom fill algorithm). Five of them appear only once per run (max 1); the group keeps them Important anyway.
  - **Filler (151):** fully random.
  - **Horde-Only (16):** the arena curses, not in the pool.
- **Heart containers:** permanent, up to 5 (replaced the run-only filler idea, 2026-12-26).
- Memories turned out to be the Soul Delves: the Seer's "Enter Memories", one per weapon combo ("Memory unavailable until corresponding weapon combo is unlocked"), reward insight + an augment crystal named after the delve (`ChallengeDiskRepresentation.crystalAward`).
