# Open questions

Only unanswered questions. When one is answered, add a dated entry to `research-log.md`, put any
design decision in `archipelago.md`, and delete it here.

## Second live test (plugin 0.4.1, built, not played yet)
Session 1 answers: `research-log.md` 2026-12-26 "first live test". Still to see in the game:
- **Insight board number:** answering the `PlayerLiving.Insight` getter didn't reach the board (it showed
  the vanilla 12 while the mod's balance was 49): the board must compute it inline. Next: take over the
  board's number (`ProgressShopInsight.txtAmountCurrency`), its buy button and `Buy` itself (call
  `OnBuy` when the AP balance covers the price). Not built yet. Purchases themselves already count right.
- **Board hover text** (built): "???" on every upgrade but Hidden Passages, because the hover asked
  `IsUnlocked` outside raw mode; OnPointerEnter/Exit and ShowHoverInfo are raw now.
- **Logo first** (built, user 2026-12-26): an owned relic whose check isn't done shows the AP logo too;
  grabbing (or buying) it sends the check, then it is the real relic to take or leave.
- **POIs follow the item?** At run start the game asked `IsBought` for every upgrade and got the AP
  answer (A Point of Interest true, purchased false), so effects probably follow items; no POI found yet
  (two Gatehouse POIs have spawn chance 1.0: Hidden Cellar, Abandoned Storage).
- **Hunter talks:** removed (`HunterTrail.Visits(MAGGOT_CAVES)` rose right after the Gatehouse boss
  with no talk). Coming back needs a real talk hook.
- **Shared augment ids:** "Viscous Coating" has the same id in three blacksmith shops; buying it once
  may count for all three (save `achievedProgress` keeps plain ids). Fix the location keys if so.
- **Story beats that never end:** the Blacksmith's `anvilunlock` beat once played three times without
  `StoryEventEnded`; the anvil talk check is also sent from the quest, so watch the other talks.
- **Seer-ious Work** (quest `journals`, special event 1000) and 6 bestiary entries are excluded as
  uncertain: find where they happen.
- Not reached yet: weapons usable after all parts, Soul Delve block, reconnect after a server restart.

## Not solved yet
- **Game-over screen** still shows the vanilla insight count (not kept): hide or relabel it later.
- **Exotic Delicacies** also mentions "health related relics": which relics it gates isn't in the files.
- **Which displays read relic names:** logo relics and board upgrades now answer `GetLocalizedName`/
  `GetLocalizedDesc` with the check's item (Scouts.cs); the board hover does, the rest is unseen. Later
  maybe a 3D logo (only human-made AP logo art; `archipelago.md` → "Archipelago logo art").
- **"20 Home Base Coins" item** (user, 2026-12-26): "We FOR SURE need to inject +20 home base coins in
  the future. That could be a slog for players early on." Home base coins = the donation glasses
  (`grand_library_coins`, `PlayerLiving.GrandLibraryCoins`): the anvil repair (90) and coin-bought
  augments. Filler item, not built yet.
- **Slot menu insight:** the game's slot menu showed -73 for the AP save (vanilla earned - prices of
  upgrades AP says are bought); the getter answer should fix it, unconfirmed.
- **2D menu logo:** where the game draws its title/menu logo (not looked for yet). Same art rule.
- **8 events C# can't listen to** (their parameter is a non-blittable struct: interacts, buttons,
  insight upgrades bought, shop purchases, gambling, orb effects, broken objects, teleports): hook the
  methods that raise them instead.
- **DeathLink sub-option** "quitting a run counts as a death" (user, 2026-12-25): not built yet.

## For release
- **A friendlier vanilla/AP switch** than renaming `winhttp.dll` (in-game toggle or launcher option).
  `Enabled = false` in MelonPreferences.cfg makes the plugin inert but still loads MelonLoader.
- **More goals:** New Game+ and New Game++ as end conditions (user wants them later).
- **Credit the AP logo in the release readme** (user, 2026-12-26): "Archipelago logo © 2022 Krista
  Corkos and Christopher Wilson, CC BY-NC 4.0", with a link to the licence, and no commercial use.
