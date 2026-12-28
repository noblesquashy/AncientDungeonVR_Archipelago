# Roadmap

Where the project is and what's next. History is in `research-log.md`; unanswered questions in
`open-questions.md`; design in `archipelago.md`.

## Where we are (2026-12-27)
- **Three live tests played** (`research-log.md` 2026-12-26 late, 2026-12-27, 2026-12-27 evening): the
  third, on apworld 0.3.0/0.3.1 + plugin 0.5.1/0.5.2, passed traps, DeathLink (incl. Give Up off), text,
  donations, logo relics, weapon lock and POIs; it found the choose-one pedestal and Viscous Coating bugs.
- **Current (built 2026-12-27 night, not played yet):** apworld **0.4.0** (435 checks: Viscous Coating
  merged; 7 Augment Unlock items; options `augment_crystal_injections`, `skip_tutorial_rooms`) and plugin
  **0.6.0** (the save slot menu: Archipelago question and connect window on Start/Continue; anvil weapon
  and augment locks; donation coins inside runs; the anvil talk ends; the anvil's 2 free crystals now
  counted), deployed (Mods, custom_worlds). 0.5.2/0.3.1 was the third test's build. Design and file map:
  `archipelago.md` → "First build" and "Save slot menu".
- Verified without the game: 80 apworld tests, a 0.4.0 seed generates with the installed AP 0.6.7, plugin
  builds. Nothing of 0.6.0 has run in the game yet: the menu was built blind from the scene data.
- Between sessions the game is in vanilla mode (`game_mode.py ap` before a test, `vanilla` after; the
  user plays vanilla).
- Test setup: Windows 11, game at `E:\SteamLibrary\steamapps\common\Ancient Dungeon VR` (ea0.1.11.2).
  AP 0.6.7 frozen install at `E:\Archipelago`; an AP source checkout + venv is needed for
  `tools/build_apworld.py` (`windows-setup.md`; last used: the checkout in an earlier session's
  scratchpad, `...\Temp\claude\s\681003605126\scratchpad\apsrc`; make a lasting one when it's gone).

## Next
1. **Fourth live test: the 0.6.0 build** (built 2026-12-27 night from the third test's list; the user
   asked for all of it except a nicer weapon lock). Test list: `open-questions.md` → "Still to see in the
   game". In order of risk: the save slot menu (first time in the game: look, pointer, keys, connecting,
   wrong seed, No, Back, Continue), the anvil locks (weapon, augment attach), donation coins inside a run,
   the anvil talk ending once, the 2 free crystals, Skip Tutorial Rooms, Viscous Coating as one check.
   Then fix what the test finds; commit and tag when the user asks.
   - Not built (user: "we aren't trying to be perfect right now"): a nicer look for the weapon lock at run
     start; an offline "play anyway" button in the connect window when the server is down; a way to enter a
     new room address mid-session (a room back on another port needs a game restart; `archipelago.md` →
     "Disconnects").
2. **Make it playable by others:** the GitHub README (below); the save setup UI is built (0.6.0).
3. **First real multiworld with the group**, then the same-slot co-op test.
4. **Full coverage and polish**, then distribution: release readme with the AP logo credit
   (`archipelago.md` → "Archipelago logo art"), Thunderstore package with a MelonLoader dependency,
   the apworld on GitHub releases.

## Shared sheet: pending updates
The user wants the shared "ADVR Archipelago" sheet kept in step with the build, but updated in batches
when they say so (2026-12-27: "not take the resources to update the sheet yet"). Collect every change
here; tick it off when it's in the sheet. **Last batch: 2026-12-27 night** (apworld 0.4.0;
`research-log.md`); clear the ticked items when the next batch starts.
- [x] **Logic Guide:** the slot reserve sentence in "Can hold" dropped (the plugin refuses no purchase);
  notes that Augment Crystal Injections and Skip Tutorial Rooms change no rule, and that Augment Unlock
  items are in no rule; data sources say apworld 0.4.0.
- [x] **Logic tabs from apworld 0.4.0** (`tools/logic_review.py`, commit 1acd590, seeds 1000-1019): 7
  "Augment Unlock" items inserted on Logic Items (row 61), filler copies 10 Coins 18 / Heal 22; Viscous
  Coating merged on Logic Locations and Logic Samples (two rows deleted, one renamed); changed sample rows
  rewritten. The Guide's formulas match a local recount: 436 rows, 52 rule texts, goal mean sphere 5.7
  (3-11), deepest 12, health checks 0. No Review marks existed.
- [x] **Beast Win tab:** notes on the three Viscous Coating rows (one check since 0.4.0); the snapshot
  `data/beast_win_reviewed.csv` has the same notes (tables unchanged).
- [ ] Add here whatever the next answers change.

## To evaluate later (user, 2026-12-27)
Not scheduled yet; the last two are nice-to-haves far down the road.
- **Full logic review: done 2026-12-27.** The user glanced over the six Logic tabs and answered Claude's
  list of doubtful rules instead (`research-log.md` 2026-12-27); apworld 0.3.0 has the answers. The tabs
  show apworld 0.4.0 (refreshed 2026-12-27 night; `py tools/logic_review.py` for the next refresh).
  Reference for an in-game view: the HK mod that shows logic (probably RandoMapMod; confirm which).
- **DeathLink tests:** sending a death on Give Up and on a real death in game, and receiving deaths from
  others. Played 2026-12-27; the Give Up option is built (`open-questions.md`).
- **Save setup UI: built in plugin 0.6.0** (user, 2026-12-27: "built with in-game assets and match
  smoothly with the menu layout"); `archipelago.md` → "Save slot menu". `game_mode.py` stays for
  switching MelonLoader itself off.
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
- 2026-12-26/27: three live tests (apworld 0.1.0 → 0.3.1, plugin 0.4.0 → 0.5.2).
- 2026-12-27 night: apworld 0.4.0 + plugin 0.6.0: the third test's build list and the save slot menu.
