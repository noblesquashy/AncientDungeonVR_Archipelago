# Roadmap

Where the project is and what's next. History is in `research-log.md`; unanswered questions in
`open-questions.md`; design in `archipelago.md`.

## Where we are (2026-12-28)
- **Four live tests played.** The fourth (`research-log.md` 2026-12-28; seed 57338450526542436052, files in
  `<game>\UserData\ADVRArchipelago\test_server_2026-12-28\`) passed its whole list on plugin 0.6.0 →
  0.6.1 and apworld 0.4.0: the save slot menu (question, connect window, keys, refusals, Back, Continue,
  vanilla save, No, offline), Skip Tutorial Rooms, donation coins in a run, the anvil talk and crystals,
  Viscous Coating, anvil weapon refusal (Tome), disconnect/reconnect, DeathLink while offline, Heart
  Containers, and the 0.6.1 fixes (connect race, notices straight ahead, crossbow usable from part items,
  merchant-freed relics checked by grab).
- **Current: plugin 0.7.0** (installed) and **apworld 0.4.0** (custom_worlds). 0.7.0 adds restore on bind and
  co-op catch-up; its first play (2026-12-28) found the insight board gap, the wait for intro talks and
  relics, all fixed but not replayed. Also unplayed from 0.6.1: the save re-check after a game reload, stale
  packets dropped on reconnect, the status message once. Design and file map: `archipelago.md`.
- Between sessions the game is in vanilla mode (`game_mode.py ap` before a test, `vanilla` after; the
  user plays vanilla). Save slots (as the menu numbers them; the log and folders count from 0: menu slot 2 = `Slot_1`):
  1 = the user's vanilla save, 2 and 3 = this seed (both used in the restore tests).
- Test setup: Windows 11, game at `E:\SteamLibrary\steamapps\common\Ancient Dungeon VR` (ea0.1.11.2).
  AP 0.6.7 frozen install at `E:\Archipelago` (generate with `ArchipelagoGenerate.exe --player_files_path
  <yaml dir> --outputpath <dir>`; host with `ArchipelagoServer.exe --port N --server_password X <seed .zip>`;
  stop with `tools/ap_send.py ... /save /exit`). An AP source checkout + venv is needed only for
  `tools/build_apworld.py` and `tools/logic_review.py` (`windows-setup.md`).

## Next
1. **Restore on bind + co-op catch-up: played and passed (plugin 0.7.0, 2026-12-28)**, user: "everything
   looks good". One fix after it, not played: the restored anvil is redrawn repaired (`research-log.md`).
   Next test (with it): a real server and a seed with two slots. `multi_test_2026-12-28\` holds seed
   69420301104437812131 (ADVR1 + ADVR2, about 215 items each way, DeathLink off), to upload to
   archipelago.gg/uploads; menu slot 2 = ADVR1, slot 3 = ADVR2 (both deleted first; they are backed up).
2. **Make it playable by others: built 2026-12-28, not tried by another player yet.** `py tools/build_release.py`
   makes `dist/release/ADVR-Archipelago-<version>.zip`: the setup app (`installer/`: install MelonLoader 0.7.5
   and the plugin, vanilla/AP switch, YAML maker), the player guide (the repo `README.md`; developer info moved to `DEVELOPMENT.md`), the plugin for a
   manual install, the apworld + template for the host. The user generates and hosts; players send YAMLs.
   **Published 2026-12-28:** the repo is public and release v0.7.1 is up
   (https://github.com/noblesquashy/AncientDungeonVR_Archipelago/releases/tag/v0.7.1); next releases:
   `DEVELOPMENT.md` → Making a release. Still to see: a player PC without MelonLoader going through the setup
   app and first start.
3. **First real multiworld with the group**, then the same-slot co-op test (needs step 1).
4. **Full coverage and polish**, then distribution: release readme with the AP logo credit
   (`archipelago.md` → "Archipelago logo art"), Thunderstore package with a MelonLoader dependency,
   the apworld on GitHub releases.
- Not built (user: "we aren't trying to be perfect right now"): a nicer weapon lock look at run start;
  an offline "play anyway" button when the server is down; a new room address mid-session (in the menu a
  new port already works: a save is tied to seed + slot name, not the address); the anvil's weapon model
  shows the parts picked up, not the part items (cosmetic).
- **Possible apworld change (ask first; changes logic, so a sheet refresh):** the game's weapon part table
  (logged 2026-12-28) is wider than `rules.py` part_access: tome parts also on Sunken Courtyard; flail parts
  on Infested Dungeon, Noxious Sewers, Sunken Courtyard, Gloaming Mines, Luminous Depths (the rule asks
  for Luminous Depths). The rules are stricter, so they're safe as they are.

**Next session (user, 2027-01-01): test 0.8.0 in the game (checklist below), then build the starting weapon
option (choose or randomize the starting weapon in the YAML).**

## From the friends test (2027-01-01; findings in `research-log.md`)
**Built 2027-01-01 as plugin 0.8.0 + apworld 0.5.0, not played yet** (user: "add everything but the starting
weapon"). To see in the game:
- [ ] No doubled NPC talks after a run (Weapon Parts, Crossbow, Insight Shop); restores that write more than
  relics still bring the right talk.
- [ ] "Locked: Apple" when touching or triggering locked food (new hooks: `ItemBase.OnTouchStart`,
  `BaseInteract.OnUseStart()`, locked food only). If neither fires on ungrabbable food, find another hook.
- [ ] A check not in the seed (e.g. a Difficult quest with the option off) logs "isn't in this seed" and
  isn't counted.
- [ ] Connect window: Server (prefilled archipelago.gg) and Port on separate rows; window still fits;
  a number alone in Server gets the hint; an old "host:port" save prefills both boxes.
- [ ] Starting Coin Donation 45 / 90 on a new save: the glasses show it once (not again after a reload).
  No logic change needed: the anvil repair talk and quest never had a coin rule.
Done and tested (apworld, 93 tests + generation): number options clamp/round/default with a warning
(`SafeRange`, `SafeChoice` in options.py); a YAML full of bad numbers generates. Setup app YAML maker has
the new dropdown.
- **Next after the 0.8.0 test: starting weapon option (chosen or random)**: large. Touches the save setup, anvil/weapon locks,
  the part items and `rules.py` (the starting weapon's checks move into sphere 0).

## Shared sheet: pending updates
The user wants the shared "ADVR Archipelago" sheet kept in step with the build, updated in batches when
they say so. **Last batch: 2026-12-28** (the user asked): Logic Guide B61 (Logic Items) got a sentence on
weapons (usable from part items; the "collect all parts" quest follows pickups, the Blacksmith talk asks
for both). No rule changed this session, so the Logic tabs stay as apworld 0.4.0 left them.
- [ ] Add here whatever the next answers change.

## To evaluate later (user, 2026-12-27)
Not scheduled yet; nice-to-haves, the last two far down the road. (Done and removed: the full logic review,
DeathLink tests, the save setup UI.)
- **Run end screen insight (found 2026-12-28, not decided):** `GameOverUI.CountUpInsight` totals the vanilla
  insight of what this run found (journal pages, relics, bestiary, POIs, weapon parts) and never asks
  `PlayerLiving.Insight`, so in AP it shows insight nobody got. The slot menu is right (it saves the AP balance
  through the getter; seen in save_metadata this session). Fix idea: show the AP insight received during the
  run instead (received at run end − at run start), or hide the line.
- **In-game logic tracker:** shows what is still possible to get with the items received so far.
  Reference: the HK mod that shows logic (probably RandoMapMod; confirm which). The Logic tabs show apworld
  0.4.0; `py tools/logic_review.py` refreshes them.
- **Documentation:** first the GitHub README (Next, step 2), later a full mod usage guide. A 1-click
  installer far down the road.
- **Multiplayer:** test it extensively and decide how it should look. Goal: ADVR as a core multiplayer
  game people play together while also playing other AP games (builds on the same-slot co-op test).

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
- 2026-12-28: fourth live test, plugin 0.6.1 (its fixes and the user's notes).
