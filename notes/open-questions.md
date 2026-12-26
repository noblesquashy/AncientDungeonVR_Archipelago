# Open questions

Only unanswered questions. When one is answered, add a dated entry to `research-log.md`, put any
design decision in `archipelago.md`, and delete it here.

## Still to see in play
- **Story beats that never end:** the Blacksmith's `anvilunlock` beat played three times without
  `StoryEventEnded` and saved no `story_*` key; the arrow went away after the first talk and the user
  thinks it was a game bug. Watch whether other beats do the same before choosing the check hook.
- **Granting a crystal from AP:** the anvil's 2 free crystals (vanilla, not checks) arrived without any
  watched hook; if crystals become AP items, find how to add one (save key `augment_crystals`).
- **Scorched Archives gold keys vs the AP unlock:** the connector item forces the gate open, skipping
  the two gold keys (Noxious Sewers, Sunken Courtyard) and the Hunter's key talk. Decide whether the
  gold keys become AP items or checks, or stay vanilla and are just bypassed.

## Before building the apworld
- **Ghost relics, food and logo relics: installed (plugin 0.3.5, `Ghosts.cs`, `Logos.cs`), not yet run.**
  Every potato and ~1/3 of relic ids (`GhostRelicPercent`) should be see-through and ungrabbable;
  ~1/3 (`LogoRelicPercent`) should show the 2D AP icon, facing the player, instead of their model.
  For the logo: is it visible at all (the log names the sprite shader), the right size and place,
  still grabbable? To see: does
  `ItemCreator.SetTransparent` look right; does `isGrabbable = false` alone stop the grab, or which
  hook logs "ghost blocked ..."; do potatoes (no ItemCreator, so material fallback) turn see-through;
  do shop relics and choose-one pedestals behave.
- **Relic logo: for now the 2D icon stands in for a 3D logo** (user, 2026-12-26), built as above.
  Still open: hover text naming the AP item, and later maybe a 3D version.
  Earlier lead for 3D:
  Lead: relic models are built by `ItemCreator` from the relic's 23x23 sprite (`sprite` field,
  `CreateItemMesh`/`UpdateItemMesh`), so a human-made pixel AP logo as its sprite should give a
  blocky logo the game's own way. Art: **only the AP project's own human-made logo files, never
  generated art** (user, 2026-12-26); sources in `archipelago.md` → "Archipelago logo art". The hover
  text is `GetLocalizedName`/`GetLocalizedDesc`.
- **2D menu logo:** where the game draws its title/menu logo (not looked for yet). Same art rule.
- **Food as AP items** (user idea, 2026-12-26): which food types (all 12 or only fruit), and what the
  check is (first pickup or first eat of each type). See `archipelago.md` → Check and item design.
- **Locked relics in the pool:** how to make relics the save hasn't unlocked yet appear in runs.
- **Item effects:** start the player at 1 heart container, permanent heart containers (up to 5), +10 insight, and the traps/bonuses (heal 1,
  take 1 damage, speed up, slow down).
- **Full list of arrowed story beats** per NPC (hook found: `HomeBaseStoryHandler.StoryEventEnded`; beats
  are `NpcStoryData` events, save keys `story_<beat>`): read them from the game's speech-bubble files.
- **8 events C# can't listen to** (their parameter is a non-blittable struct: interacts, buttons,
  insight upgrades bought, shop purchases, gambling, orb effects, broken objects, teleports): hook the
  methods that raise them instead.

## For release
- **A friendlier vanilla/AP switch** than renaming `winhttp.dll` (in-game toggle or launcher option).
  `Enabled = false` in MelonPreferences.cfg makes the plugin inert but still loads MelonLoader.
- **More goals:** New Game+ and New Game++ as end conditions (user wants them later).
- **Credit the AP logo in the release readme** (user, 2026-12-26): "Archipelago logo © 2022 Krista
  Corkos and Christopher Wilson, CC BY-NC 4.0", with a link to the licence, and no commercial use.
