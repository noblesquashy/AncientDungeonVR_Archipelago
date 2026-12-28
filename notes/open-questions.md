# Open questions

Only unanswered questions. When one is answered, add a dated entry to `research-log.md`, put any
design decision in `archipelago.md`, and delete it here.

## Still to see in the game (fourth test: plugin 0.6.0, apworld 0.4.0, built 2026-12-27 night)
New in 0.6.0, none of it run in the game yet (`research-log.md` 2026-12-27 night):
- **Save slot menu** (`archipelago.md` → "Save slot menu"; built blind from the scene data): on Start with
  an empty slot, the question over the menu's buttons; Yes opens the connect window in place of the main
  menu. Check: does it look like the game's windows (sizes, fonts, the keyboard rows fitting the panel)?
  Do the pointer and every key work (letters with Shift, digits, symbols, Space, Del; pressing a field
  makes it the one typed into)? Connect to the local server: status line, then the save starts and gets
  bound. Wrong slot name (refused), server down (unreachable, Back), a bound save with the right room
  (opens) and with another room (refused as another seed), No (vanilla, asked again next time), Back,
  Continue Run on a bound save, offline (server "offline"). The log shows `[AP] menu:` and
  `[AP] slot gate` lines; if the windows fail to build, the save starts with the last used settings and
  the log says why.
- **Anvil locks:** with crossbow parts picked up but not all part items received: picking the crossbow at
  the anvil is refused with a message, its slots and augments too. A bought coin augment without its
  "Augment Unlock" item: buying works (check), attaching is refused; once the item arrives it attaches.
- **Viscous Coating:** one check "Augment: Viscous Coating" from any of the three shops; no other two.
- **Donation coins inside a run:** "20 Coin Donation" received in a run shows at once in the run's glass
  (and stays after the run).
- **Anvil talk:** after the repair it plays once; the log says `anvil talk heard: ending it`; the
  Blacksmith's next talk (if queued) follows right away; no replays on the next home base visits.
- **The anvil's 2 free crystals:** after the repair the log's crystal line shows `anvil 2`.
- **Skip Tutorial Rooms** (YAML on): the first run of a fresh save starts in a normal start room; log
  `tutorial rooms skipped`. Check the tutorial quests and the first-run Acolyte talk still work.
- **Disconnect:** stop the local server mid-run: "connection lost" shows once; make a check and die
  (DeathLink seed: "not sent, not connected"); send yourself an item from another slot meanwhile if
  possible. Start the server again: "Reconnected to Archipelago", the check reaches the server
  (`deathlink.py watch` / server log), the item arrives once.

From the third test (`research-log.md` 2026-12-27 "third live test"; most of 0.5.2 was played on seed 2),
still open:
- **Choose-one pedestal** (0.5.2 fallback): an owned logo relic on a Dilemmatic Pedestals pair: first
  grab sends the check (the other relic withers), the second grab should give it (log "giving ... its
  hand-over was refused" or the `choose-one pedestal:` lines say why not). Came up only on 0.5.1, where the
  relic stayed ungrabbable. The user expects to meet it in normal testing.
- **Story beats that never end: solved 2026-12-27 night** (game bug, vanilla too): the "anvilunlock"
  talk's Lua has no end handler, so it stayed the Blacksmith's current talk until the save reloaded (the
  user reloaded at 19:34, then the crossbow talk came). Plugin 0.6.0 ends it after its last page
  (`advr-modding.md` → "Game logic read from the ISIL"). Watch the other talks still.
- **Hunter talks:** removed (`HunterTrail.Visits(MAGGOT_CAVES)` rose right after the Gatehouse boss
  with no talk). Coming back needs a real talk hook.
- **Volatile Heart:** no longer uncertain (apworld 0.3.0): its rule asks for The Savant's chain, which
  unlocks it. How it spawns is still unknown: no pool, weight 0, an ethereal heart; an older note guessed
  the Honeypot or Dilemmatic Pedestals upgrades, but neither script names it. Matters only with Allow
  Progression in Rare Checks on (relic finds are luck-based).
- **Weapon part floors:** the plugin now logs the game's table once (`[AP] weapon parts ...`, from
  `SpecialEventGraph._weaponPartsSpawnData`). Seen offered so far: crossbow OG/SC/FL, tome ID/NS/FL/WR,
  flail LD. Metadata candidates: [ID, OG, NS, SC, FL, WR], [FL, WR, ID, NS, SC], [ID, NS, SC, GM, LD],
  [SC, WR, LD]. Compare with `rules.py` part_access (safe either way: it only uses floors seen).
- Not reached yet: Soul Delve block, the OnBuy fallback of the board (vanilla Buy always succeeded).

## Not solved yet
- **Game-over screen** still shows the vanilla insight count (not kept): hide or relabel it later.
- **Exotic Delicacies** also mentions "health related relics": which relics it gates isn't in the files.
- **Which displays read relic names:** logo relics, board upgrades and coin augments answer
  `GetLocalizedName`/`GetLocalizedDesc` (Scouts.cs); the board hover does, the rest is unseen. Augment
  slots and talks have no text to change. Later maybe a 3D logo (only human-made AP logo art;
  `archipelago.md` → "Archipelago logo art").
- **Slot menu insight:** the game's slot menu showed -73 for the AP save (vanilla earned - prices of
  upgrades AP says are bought); the getter answer should fix it, unconfirmed.
- **2D menu logo:** where the game draws its title/menu logo (not looked for yet). Same art rule.
- **8 events C# can't listen to** (their parameter is a non-blittable struct: interacts, buttons,
  insight upgrades bought, shop purchases, gambling, orb effects, broken objects, teleports): hook the
  methods that raise them instead.

## For release
- **A friendlier vanilla/AP switch** than renaming `winhttp.dll` (in-game toggle or launcher option).
  `Enabled = false` in MelonPreferences.cfg makes the plugin inert but still loads MelonLoader.
- **More goals:** New Game+ and New Game++ as end conditions (user wants them later).
- **Credit the AP logo in the release readme** (user, 2026-12-26): "Archipelago logo © 2022 Krista
  Corkos and Christopher Wilson, CC BY-NC 4.0", with a link to the licence, and no commercial use.
