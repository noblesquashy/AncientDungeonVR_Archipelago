# Roadmap

Where the project is and what's next. History is in `research-log.md`; unanswered questions in
`open-questions.md`; design in `archipelago.md`.

## Where we are (2026-12-27)
- **Two live tests played** on apworld 0.1.0 + plugin 0.4.x (`research-log.md` 2026-12-26 late and
  2026-12-27): nearly everything works, including the insight board, reconnect, POIs, floors and relics.
- **Built, not played:** apworld **0.2.0** (444 checks, 325 item kinds; entries pay ×4 insight, YAML
  counts for "10 Insight" and "20 Coin Donation", 0-10 each) and plugin **0.5.0** (weapon lock fix, logo
  pause, check text, coin donations, 30 s Slow Trap), deployed to `Mods\`. Design and file map: `archipelago.md` → "First build".
- Verified without the game: 67 apworld tests, AP's general tests, 45 seeds across all configs.
- Between sessions the game is in vanilla mode (`game_mode.py ap` before a test, `vanilla` after; the
  user plays vanilla).
- Test setup: Windows 11, game at `E:\SteamLibrary\steamapps\common\Ancient Dungeon VR` (ea0.1.11.2).
  AP 0.6.7 frozen install at `E:\Archipelago`; an AP source checkout + venv is needed for
  `tools/build_apworld.py` (`windows-setup.md`).

## Next
0. **Third live test** of plugin 0.5.0 (deployed): `open-questions.md` → "Third live test". Slot 2 on
   the kept 0.1.0 seed (`UserData\ADVRArchipelago\test_server_2026-12-26`, `ArchipelagoServer.exe --host
   127.0.0.1` on its zip) covers the weapon lock, logo pause, text and traps (sent with ap_send); the
   ×4 insight and coin donations need a new 0.2.0 seed on its own empty slot (copy
   `dist\ancient_dungeon_vr.apworld` to `E:\Archipelago\custom_worlds` first; trap_chance ~20).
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

## To evaluate later (user, 2026-12-27)
Not scheduled yet; the last two are nice-to-haves far down the road.
- **Full logic review: built 2026-12-27, still to be reviewed by the user.** Six "Logic" tabs in the
  shared "ADVR Archipelago" sheet (Guide, Locations, Regions, Items, Groups, Samples): every rule in
  Hollow Knight-style notation (`+` and, `|` or, `Item>=n`, `[Region]`) with sphere statistics from 20
  seeds. The user marks each row OK / Question / Wrong in the Review columns; the Guide counts the marks.
  Then fix what's marked Wrong or Question. Data: `py tools/logic_review.py` (rule texts come from
  `apworld/ancient_dungeon_vr/logic.py`). Reference for an in-game view: the HK mod that shows logic
  (probably RandoMapMod; confirm which one the user means).
- **DeathLink tests:** sending a death on Give Up and on a real death in game, and receiving deaths from
  others. Related: the "quitting a run counts as a death" sub-option (`open-questions.md`).
- **Save setup UI:** on a fresh save, ask whether it's an Archipelago save or a normal save; every time
  an AP save is entered, ask for hostname, port and password (optional). Replaces editing
  MelonPreferences.cfg and the `game_mode.py` switch (`open-questions.md` → "For release").
- **In-game logic tracker:** shows what is still possible to get with the items received so far.
- **Documentation:** first the GitHub README (install, YAML, hosting, playing, AP logo credit), later a
  full mod usage guide. A 1-click installer is a nice-to-have far down the road.
- **Multiplayer:** prepare to test it extensively and decide how it should look. Goal: ADVR as a core
  multiplayer game people play together while also playing other AP games (builds on step 3, the
  same-slot co-op test). Nice-to-have, far down the road.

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
