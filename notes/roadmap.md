# Roadmap

**Current status (2026-12-25):** Architecture settled and a working offline slice exists. The AP client is a **MelonLoader C# plugin** (`plugin/APClient`) running inside the game. A file inbox stands in for the AP server (`tools/ap_send.py`). In-game, the plugin already does location checks (reach floor, floor boss, first 3 relics per floor), grants items (relics, coins, keys, heal) and blocks floors and connectors with barriers. Plugin build **0.1.1** is installed but **not yet tested**. It fixes the first test's problems: the message feed, gate-refusal messages and the stale descent re-seal. The game is currently switched to **vanilla mode** (`py tools/game_mode.py ap` re-enables mods). Read `notes/open-questions.md` → Design before touching the item/region system.

Dev/test machine: Windows 11, game at `E:\SteamLibrary\steamapps\common\Ancient Dungeon VR`, ea0.1.11.2. Setup, build, deploy and vanilla switching: `notes/windows-setup.md`.

## Done
1. ~~Research (ADVR modding + Archipelago)~~: 2026-08-01.
2. ~~Environment setup~~: 2026-12-24. VS Code extension, Lua `mods/ap_hello` loads from a zip in `ADVR_Mods` (the `mods_in_development` folder doesn't work).
3. ~~Sandbox question~~: 2026-12-24. Lua has no file or network I/O, so a pure-Lua bridge is impossible.
3b. ~~Inbound channel / architecture~~: 2026-12-24. MelonLoader 0.7.5 works on Unity 6000.2 IL2CPP; our own plugin reads and writes game state and Harmony-hooks game methods. The user proceeded on this route.
4a. ~~Offline multi-step test (plugin 0.1.0)~~: 2026-12-25. Item grants, relic/boss/reach checks and the main-descent barrier with Progressive Depth all worked; connector gate messages/keys did not (fixed in 0.1.1, untested). Details in `research-log.md`.

## Next
4b. **Retest plugin 0.1.1** (`py tools/game_mode.py ap`, then `py tools/ap_send.py --reset` + starter items, then the log watcher; the user's steps are in the 2026-12-25 session). Check the message feed (45° up, queued, readable), the Entangled Thicket and Maggot Caves "sealed" messages, keys arriving and gates opening, and the descent sealing and unsealing.
4c. **Get the user's explanation of connectors vs floors**, then design the real progression items (what's progressive, what's a key, what gates what) and the location list. See `open-questions.md` → Design.
4d. ~~Separate save slot~~: not needed. The user is fine with AP runs counting toward their normal progress (decided 2026-12-25).
5. **Real AP connection in the plugin.** Replace the file inbox with an AP websocket client: Connect → `ReceivedItems` → `LocationChecks` → `StatusUpdate` goal. Options: the game's bundled websocket-sharp, or the Archipelago.MultiClient.Net library. Keep the inbox as a debug/offline mode.
6. **AP World (apworld)**: copy `worlds/apquest/` as the template; items and locations from `plugin/APClient/APData.cs` (ids: location `7_770_000 + floorIndex*100 + sub`, items `7_780_000 + n`); region logic per the 4c design.
7. **First end-to-end test** against a local AP server.
8. **Same-slot co-op test** (two ADVR clients on one slot).
9. **Full item/location coverage + polish**, and decide distribution (Thunderstore package with a MelonLoader dependency, like ArcadeMovement).
