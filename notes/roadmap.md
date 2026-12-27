# Roadmap

Where the project is and what's next. History is in `research-log.md`; unanswered questions in
`open-questions.md`; design in `archipelago.md`.

## Where we are (2026-12-27)
- **Two live tests played** on apworld 0.1.0 + plugin 0.4.x (`research-log.md` 2026-12-26 late and
  2026-12-27): nearly everything works, including the insight board, reconnect, POIs, floors and relics.
- **Built, not played:** apworld **0.3.0** (437 checks; the logic review answers: golden food and
  Untouchable Trek filler only, beast-blood augment quests removed, hearts 1/2 containers for floor 4 /
  The Cradle, Sword/Crossbow slots in logic at 10 crystals, Tome/Flail slots filler) and plugin **0.5.1**
  (weapon lock fix, logo pause, check text, coin donations, 30 s Slow Trap, slot reserve), deployed to
  `Mods\`. Design and file map: `archipelago.md` → "First build"; decisions: `research-log.md` 2026-12-27.
- Verified without the game: 70 apworld tests, AP's general tests, 20 seeds fill.
- Between sessions the game is in vanilla mode (`game_mode.py ap` before a test, `vanilla` after; the
  user plays vanilla).
- Test setup: Windows 11, game at `E:\SteamLibrary\steamapps\common\Ancient Dungeon VR` (ea0.1.11.2).
  AP 0.6.7 frozen install at `E:\Archipelago`; an AP source checkout + venv is needed for
  `tools/build_apworld.py` (`windows-setup.md`; last used: the checkout in an earlier session's
  scratchpad, `...\Temp\claude\s\681003605126\scratchpad\apsrc`; make a lasting one when it's gone).

## Next
1. **Third live test** of plugin 0.5.1 on one new apworld 0.3.0 seed and an empty save slot (copy
   `dist\ancient_dungeon_vr.apworld` to `E:\Archipelago\custom_worlds` first, replacing 0.1.0;
   trap_chance ~20). List: `open-questions.md` → "Third live test" (traps via `tools/ap_send.py --server`,
   weapon lock, logo pause, text, ×4 insight, coin donations, slot reserve). Optionally DeathLink.
   Afterwards: `game_mode.py vanilla`.
2. Fix what the test finds; then commit and tag (when the user asks; no tags exist yet).
3. **Make it playable by others:** save setup UI and the GitHub README (below).
4. **First real multiworld with the group**, then the same-slot co-op test.
5. **Full coverage and polish**, then distribution: release readme with the AP logo credit
   (`archipelago.md` → "Archipelago logo art"), Thunderstore package with a MelonLoader dependency,
   the apworld on GitHub releases.

## Shared sheet: pending updates
The user wants the shared "ADVR Archipelago" sheet kept in step with the build, but updated in batches
when they say so (2026-12-27: "not take the resources to update the sheet yet"). Collect every change
here; tick it off when it's in the sheet. **All of the list below went in on 2026-12-27** (apworld 0.3.0;
`research-log.md`); clear the ticked items when the next batch starts.
- [x] **Beast Win tab:** In first pass → No for Merciless Killer, Eldritch Mage, Holy Champion, Savage
  Soldier (need beast blood, i.e. Beast wins; user 2026-12-27) and for the Hunter talks Entangled Thicket,
  Maggot Caves, Whispering Rooms (no talk hook; out since the first live test 2026-12-26). Then refresh
  the snapshot `data/beast_win_reviewed.csv` (`REMOVED` and the hunter skip in `tools/build_ap_tables.py`
  then just repeat the sheet).
- [x] **Quests tab:** note "filler only" with the reason on Untouchable Trek (needs The Anosmic first),
  Dentist's Delight and Fine Dining (golden food, very rare), Itsy Bitsy (needs Dentist's Delight); note
  the four augment quests as removed.
- [x] **Six Logic tabs:** regenerate from apworld 0.3.0 (`tools/logic_review.py`, keep any Review marks;
  none yet). What changed since the tabs were made (0.2.0): 437 checks (5 quests and 2 bestiary entries gone); new "Filler
  only: <reason>" kinds (golden food, Difficult quest first, Tome/Flail slots and augments); Clarence and
  Arcane Rift luck-based, Mimic anything; Heart Containers 0 for floor 3, 1 for Mines/Luminous, 2 for The
  Cradle; Sword/Crossbow slots and augments `Augment Crystal>=10`, Tome/Flail `>=22`; the Guide's counts
  and a line on the slot reserve. Sphere samples all change.
- [x] **Beast Win tab:** In first pass → No for Seer-ious Work (Soul Delves, user 2026-12-27). Notes
  for bestiary rows: The Medium in The Séance (normal); Noxious Sprig in The Bog, Noxious Sewers
  (normal); Invincibility Tome in a few Infested/Library rooms (luck); Deranged Adventurer is the
  Gatehouse's second boss (normal). In first pass → No for Healing Tome (Arena only) and Aberrant Glow
  Slime (in no floor file), user 2026-12-27. Note on Volatile Heart (needs The Savant; no longer uncertain).
- [ ] Add here whatever the next answers change.

## To evaluate later (user, 2026-12-27)
Not scheduled yet; the last two are nice-to-haves far down the road.
- **Full logic review: done 2026-12-27.** The user glanced over the six Logic tabs and answered Claude's
  list of doubtful rules instead (`research-log.md` 2026-12-27); apworld 0.3.0 has the answers. The tabs
  show apworld 0.3.0 (refreshed 2026-12-27; `py tools/logic_review.py` for the next refresh).
  Reference for an in-game view: the HK mod that shows logic (probably RandoMapMod; confirm which).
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
