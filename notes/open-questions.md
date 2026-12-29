# Open questions

Only unanswered questions. When one is answered, add a dated entry to `research-log.md`, put any
design decision in `archipelago.md`, and delete it here.

## Still to see in the game
The fourth live test (2026-12-28) passed everything on its list (`research-log.md` 2026-12-28). Built
after it into 0.6.1 (installed when the game next closes), not run yet; nothing to test on purpose, glance at the log:
- After picking or deleting a slot on the main menu, the log says `save guard: the game reloaded` and
  nothing is written to a save nobody chose (no `coin donations`/`crystals` lines before the slot's
  `save check`).
- The home base status shows once (not twice) on loading a save.

Code paths not seen in the game, no test planned (watch the log if they come up): an owned logo relic on a
choose-one pedestal (0.5.2 hand-over fallback, `choose-one pedestal:` lines), the Soul Delve block, the
insight board's OnBuy fallback.

## Not solved yet
- **Game-over screen** still shows the vanilla insight count (not kept): hide or relabel it later.
- **Exotic Delicacies** also mentions "health related relics": which relics it gates isn't in the files.
- **Which displays read relic names:** logo relics, board upgrades and coin augments answer
  `GetLocalizedName`/`GetLocalizedDesc` (Scouts.cs); the board hover does, the rest is unseen. Augment
  slots and talks have no text to change. Later maybe a 3D logo (only human-made AP logo art;
  `archipelago.md` → "Archipelago logo art").
- **Hunter talks:** out of the checks (`HunterTrail.Visits(MAGGOT_CAVES)` rose right after the Gatehouse
  boss with no talk). Coming back needs a real talk hook.
- **Volatile Heart:** its rule asks for The Savant's chain, which unlocks it; how it spawns is unknown (no
  pool, weight 0, an ethereal heart). Matters only with Allow Progression in Rare Checks on.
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
