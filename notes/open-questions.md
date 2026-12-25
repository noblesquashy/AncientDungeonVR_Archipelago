# Open questions

## Architecture-critical

**How does the AP client get data INTO the game?** (opened 2026-12-24, replaces the sandbox question)
The sandbox test showed Lua has no file or network access (see Resolved decisions). Data going OUT is solved: the mod writes tagged lines with `logging.Log(...)` and a companion process tails `Player.log`. Data coming IN (received items, checked locations, connection state) has no obvious path. Options to research, roughly in order:
1. **C# plugin through a mod loader** (MelonLoader or BepInEx 6, IL2CPP build, Unity 6000.2). A plugin could talk to the AP server directly. The game already ships `websocket-sharp.dll` and `Newtonsoft.Json.dll`. It could also call into Lua or the game's C# objects to grant items. This is the most capable option, but the most work to install and maintain. Need to check: loader support for Unity 6000.2 IL2CPP, whether ADVR has any anti-tamper, and whether players accept a loader install.
   **Precedent found 2026-12-24:** ADVR already has a small MelonLoader 0.7.x scene on Thunderstore (the r2modman and Gale mod managers both support the game). The best examples are **ArcadeMovement** (adds sprint/dash and two relics to the item pool from C#; ~830 downloads; source: https://github.com/JarrettOneSource/ArcadeMovement) and **ItemRarityColors** (visual only; source: https://github.com/JarrettOneSource/ItemRarityColors), both by GenericMods and last updated around 2025. **Tested 2026-12-24: MelonLoader 0.7.5 itself works on ea0.1.11.2.** ArcadeMovement fails only because it targets the old `Assembly-CSharp`; the game's code is now `ADVR.dll`. Option 1 is viable. **Our own plugin (`plugin/APClient`) works:** it reads player state and Harmony-hooks game methods in-game. **Recommendation: build the AP client as a MelonLoader C# plugin** that talks to the AP server directly, with Lua only where it's handy. That makes the companion process unnecessary. Waiting on the user to confirm the cost: players must install MelonLoader. No existing ADVR mod does networking, chat integration or randomizing, and there is no ADVR Archipelago project anywhere. Other AP randomizers for Unity games (Nine Sols, Lunacid, ULTRAKILL) are C# loader plugins, the usual pattern.
2. **Lua-callable game functions that read disk.** `RoomCreator.ReadAllRoomFilesFromDisk(folderName)` is exposed to Lua. If the folder is arbitrary, the companion could write data shaped like a room file and the mod could poll it. This is a hack, but needs no loader. Test it next.
3. Anything else in `lua-definitions/library/` that reads mod files at runtime (language CSVs are only read on reload, so not useful mid-run).

## Design (to work through before the real item/location system)

**Connectors vs floors: my model is wrong (user flagged it 2026-12-25).** The offline test build treats `world_graph.json`'s three `kind: connector` floors (Entangled Thicket, Maggot Caves, Scorched Archives) as "side floors behind a ConnectorGate, opened by a Connector Key" and gates every after-boss descent by tier with Progressive Depth. The user says connectors and floors differ in ways this misses. Get their explanation of how the game actually flows (what a connector is to a player, how you enter and leave one, what the gates/keys mean in normal play) **before** designing the real progressive/key item system and the apworld region logic. Code to revisit: `plugin/APClient/Gates.cs`, `Floors.cs`, `APData.cs`.

**In-headset messages (user feedback 2026-12-25):** AP text must not share the game's popup spot, must be queued (no overlap when several AP events happen at once), and should sit about 45° above normal gaze. Build 0.1.1 has its own TextMeshPro feed (`Messages.cs`) with `HudAngle`/`HudDistance`/`HudFontSize` in `<game>\UserData\MelonPreferences.cfg`.

## Resolved decisions

**Lua sandbox: no file or network I/O. Confirmed in-game 2026-12-24** (ea0.1.11.2, WattleScript). `io`, `require`, `load`, `loadfile`, `dofile` and `loadstring` are all nil. `os` exists but only has `os.time` (`getenv`/`execute` are nil). `string`, `table`, `math`, `coroutine`, `bit32`, `json`, `package`, `print` and `_G` exist. Note that **`type` is NOT Lua's `type()`**: ADVR binds the C# `Type` class to that name, and calling it errors. The extension's API definitions show no HTTP, socket or file API. So a file-polling bridge cannot be written from pure Lua. See the new open question above.

**Multiplayer design — confirmed 2026-08-01.** The client will be built fully **remote-items** from the start (never locally-implement item placement). Archipelago's built-in same-slot coop (see `archipelago.md`) then covers both target scenarios for free:
- Standard AP multiworld: each ADVR instance = its own slot/client.
- ADVR's native co-op: each physical co-op player runs their own client bridge, all connected to the same AP slot; the server syncs items/checks between them automatically via `ReceivedItems` and `RoomUpdate → checked_locations`.
Tradeoff accepted: no offline solo play without an AP server connection — user confirmed this is fine, not a requirement.

## Access notes (not blockers, just friction)

- `ancient-dungeon-vr.fandom.com` returns HTTP 402 via the WebFetch tool in this environment — full-page fetches fail. WebSearch snippets work as a partial substitute. Full pages need manual browser review.
- `erthu.de/modding_docu.html` is a JS single-page app — WebFetch only sees the nav shell. Needs manual browsing to extract the class/function/event reference.
