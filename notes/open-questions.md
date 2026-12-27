# Open questions

Only unanswered questions. When one is answered, add a dated entry to `research-log.md`, put any
design decision in `archipelago.md`, and delete it here.

## Third live test (plugin 0.5.1 + apworld 0.3.0, built, not played yet)
Session 2 answers: `research-log.md` 2026-12-27 "second live test".
Set up 2026-12-27: seed 33966432752299665223 (apworld 0.3.0, defaults + trap_chance 20, slot "ADVR"),
files, spoiler and `admin_password.txt` in `<game>\UserData\ADVRArchipelago\test_server_2026-12-27\`;
server on 127.0.0.1:38281 (started from Claude's session; restart: `ArchipelagoServer.exe <zip> --host
127.0.0.1 --port 38281 --server_password <admin_password.txt>` in that folder). Game in AP mode. No empty
save slot: slots 2 and 3 are old tests, backed up in `save_backups\manual_2026-12-27_before_third_test\`;
the user frees one in the game's menu. Still to see in the game:
- **Slot reserve** (new in 0.5.1): with crystals for fewer than all unbought Sword/Crossbow slots, a Tome
  or Flail slot is refused ("Keep N crystals for the Sword and Crossbow slots"; log "slot refused");
  Sword/Crossbow slots always buy. Does refusing `OpenSlotBuyForCrystals` hold (no crystals taken)?
- **Weapon lock** (rebuilt): the prep screen button should refuse Crossbow & Dagger and read "(locked:
  0/3 parts)"; if a run starts with it anyway, the log says "weapon crossbowdagger locked ... swordknife
  instead". The `IsUnlocked` postfix alone didn't hold.
- **Logo pause:** buying or grabbing a logo relic only sends the check; the same press no longer takes an
  owned relic (1 s pause), a second grab does.
- **Text:** board upgrades and unbought coin augments named "Bob's item"/"Your item" with the item as the
  description; logo relics "Bob's item" only. Does the shop's price sign read the relic name?
- **New seed items** (apworld 0.2.0 and later): entries pay ×4 ("+4 insight" for an enemy); "20 Coin
  Donation" adds 20 at home base (log "coin donations: a -> b"), the anvil/augment displays follow.
- **Traps** (user, 2026-12-27: test them next): Slow Trap now lasts 30 s; also Damage Trap. Any seed
  works: `tools/ap_send.py --server ... "Slow Trap"` (admin /send needn't be in the pool). Check the
  slow ends after 30 s, at a floor change and at run end, and stacking two.
- **POIs follow the item?** POIs spawned (Abandoned Storage, The Breach), but A Point of Interest had
  also been bought by then. A seed where the item arrives before the purchase would settle it.
- **Hunter talks:** removed (`HunterTrail.Visits(MAGGOT_CAVES)` rose right after the Gatehouse boss
  with no talk). Coming back needs a real talk hook.
- **Shared augment ids:** "Viscous Coating" has the same id in three blacksmith shops; buying it once
  may count for all three (save `achievedProgress` keeps plain ids). Fix the location keys if so.
- **Story beats that never end:** the Blacksmith's `anvilunlock` beat once played three times without
  `StoryEventEnded`; the anvil talk check is also sent from the quest, so watch the other talks.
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
- **DeathLink sub-option** "quitting a run counts as a death" (user, 2026-12-25): not built yet.

## For release
- **A friendlier vanilla/AP switch** than renaming `winhttp.dll` (in-game toggle or launcher option).
  `Enabled = false` in MelonPreferences.cfg makes the plugin inert but still loads MelonLoader.
- **More goals:** New Game+ and New Game++ as end conditions (user wants them later).
- **Credit the AP logo in the release readme** (user, 2026-12-26): "Archipelago logo © 2022 Krista
  Corkos and Christopher Wilson, CC BY-NC 4.0", with a link to the licence, and no commercial use.
