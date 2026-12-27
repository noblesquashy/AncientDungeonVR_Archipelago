# Roadmap

Where the project is and what's next. History is in `research-log.md`; unanswered questions in
`open-questions.md`; design in `archipelago.md`.

## Where we are (2026-12-26, night)
- **First full build done, not yet played:** apworld 0.1.0 (`apworld/ancient_dungeon_vr`, 447 checks,
  324 item kinds; insight only from items, insight board both ways), YAML template + presets (`yaml/`), packaged apworld (`dist/`, from
  `tools/build_apworld.py`), and plugin **0.4.0**, now a real AP client with per-seed save binding and
  backups. Design and file map: `archipelago.md` → "First build". Not committed yet (user: commit only
  when asked).
- Verified without the game: apworld tests + AP's general tests green, 200+ seeds generate, the
  plugin's connection code against a local AP 0.6.7 server (connect, items, checks, goal, reconnect).
- 0.4.0 is in `Mods\`; the game is in vanilla mode (`game_mode.py status`). The old 0.3.6 DLL is
  rebuildable from commit 311ae35.
- Test setup: Windows 11, game at `E:\SteamLibrary\steamapps\common\Ancient Dungeon VR` (ea0.1.11.2).
  AP 0.6.7 frozen install at `E:\Archipelago`; an AP source checkout + venv is needed for
  `tools/build_apworld.py` (`windows-setup.md`).

## Next
0. **Second live test** (continue slot 2 on the kept seed: `UserData\ADVRArchipelago\test_server_2026-12-26`,
   run `ArchipelagoServer.exe --host 127.0.0.1` on its zip). First build the insight board takeover
   (`open-questions.md` → "Second live test"), then check that list.
1. **Live test on a fresh, empty save slot** (done 2026-12-26, see `research-log.md`; kept for reference) (one session; covers the old tests 3-6 and the 0.3.7
   leftovers). Host: generate from `yaml/Ancient Dungeon VR.yaml` with the apworld in
   `E:\Archipelago\custom_worlds` (or the source checkout), run a local server, set Server/Slot in
   `MelonPreferences.cfg`, `game_mode.py ap`. Watch for, in order:
   - binding message + a backup folder in `UserData\ADVRArchipelago\save_backups`; the main save
     (slot 1) says "Archipelago is off for this save";
   - 1 heart at run start; checks: reach floor, boss, talks (acolyte/blacksmith), bestiary first kill,
     quest, POI, crystal pickup, weapon part pickup; each shows "Check: ..." and reaches the server;
   - received items: floor barrier opens, relic ghost → normal, food ghost → edible, Heart Container
     (+1 heart), coins/heal, Augment Crystal balance at home base, weapon usable after all parts;
   - logo relic grab and shop buy (check sent, no coins), ghost refused;
   - insight: a new creature/POI pays nothing at game over (undone at the home base); a received
     Bestiary/POI Entry or "10 Insight" raises the board's balance; buying on the board sends
     "Insight Board: X" without the effect; POIs only appear once "Insight Upgrade: A Point of
     Interest" arrived; afterwards copy `scout\bestiary_insight.json` into `data\`;
   - Soul Delves blocked; arena sends nothing; quit + reload keeps state; reconnect after a server
     restart; DeathLink (optional).
   - Open points to watch: `open-questions.md` → "First live test".
   Afterwards: `game_mode.py vanilla`.
2. Fix what the test finds; then commit (when the user asks) and tag apworld 0.1.0 / plugin 0.4.0.
3. **Same-slot co-op test** (two ADVR clients on one slot).
4. **Full coverage and polish**, then distribution: release readme with the AP logo credit
   (`archipelago.md` → "Archipelago logo art"), Thunderstore package with a MelonLoader dependency,
   the apworld on GitHub releases.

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
- 2026-12-26: Beast Win tab reviewed by the group; final build decisions; first full build: apworld
  0.1.0, YAML templates, plugin 0.4.0 with the real AP client and save binding.
