# Roadmap

Where the project is and what's next. History is in `research-log.md`; unanswered questions in
`open-questions.md`; design in `archipelago.md`.

## Where we are (2026-12-26)
- The AP client is a **MelonLoader C# plugin** (`plugin/APClient`, now **0.3.3**) running inside the
  game. A file inbox stands in for the AP server (`tools/ap_send.py`).
- It already sends checks (reach floor or connector, floor boss, first 3 relics per floor), grants
  items (relics, coins, keys, heal) and seals every floor and connector until its unlock item arrives.
  All of that was tested in play, on every floor and connector. The goal check (The Beast's death) works.
- Hooks found for most planned checks: bestiary, lore pages, quests, POIs, weapon parts, anvil repair,
  augment slots, beast-blood augments, arrowed conversations, bandit boxes (`scout-findings.md`).
- The check and item design is decided (`archipelago.md` → "Check and item design"), and the group
  has ranked the relics and quests (`data/relic_list.csv`, `data/quest_list.csv`).
- Test setup: Windows 11, game at `E:\SteamLibrary\steamapps\common\Ancient Dungeon VR`
  (ea0.1.11.2), save slot 3 (`Slot_2`) for AP tests. Setup and test loop: `windows-setup.md`.

## Next
1. **Finish the pre-apworld tests** (`open-questions.md` → "Still to see in play" and "Before building
   the apworld"): crystal pickup, story-beat endings, relic logo and ghost relics, item effects.
   **0.3.5 tested 2026-12-26: ghost relics, potatoes and the 2D AP logo all work** (research-log).
   **0.3.6 is installed in `Mods\` (game left in vanilla mode); to test next:** a ghost relic in a shop
   can't be bought (no coins taken), a ghost relic from a locked (key) chest turns see-through, and
   messages show names without ids. Switch with `game_mode.py ap` first.
2. **Real AP connection in the plugin.** Replace the file inbox with an AP websocket client: Connect →
   `ReceivedItems` → `LocationChecks` → `StatusUpdate` goal. Options: the game's bundled websocket-sharp,
   or Archipelago.MultiClient.Net. Keep the inbox as an offline/debug mode.
3. **AP World (apworld):** copy `worlds/apquest/` as the template. Items and locations from the check
   design; ids as in `plugin/APClient/APData.cs`; region logic from `archipelago.md` → "ADVR route map
   and region logic".
4. **First end-to-end test** against a local AP server.
5. **Same-slot co-op test** (two ADVR clients on one slot).
6. **Full coverage and polish**, then distribution. The release readme must credit the Archipelago
   logo (`archipelago.md` → "Archipelago logo art"). Distribution (Thunderstore package with a MelonLoader
   dependency, like ArcadeMovement).

## Done
- 2026-08-01: research on ADVR modding and Archipelago.
- 2026-12-24: Windows rig set up. Lua mods turned out to have no file or network access, so the client
  became a MelonLoader C# plugin (MelonLoader 0.7.5 works on this Unity 6000.2 IL2CPP game).
- 2026-12-25: offline test builds 0.1.0 → 0.3.2. One unlock item per floor and per connector (no
  Progressive Depth); barriers per hole, gate and side opening; fresh-save scout runs
  (`scout-findings.md`); vanilla/AP mode switch; AP runs may use the normal save.
- 2026-12-25: check and item design with the user; relic and quest rankings from the group; code
  cleanup (0.3.3); the Lua test mod was retired.
- 2026-12-25/26: test runs on 0.3.3: The Beast goal works, message box at 25°, barriers on every
  path, hooks for POIs, weapon parts, anvil repair, augment slots and arrowed conversations.
