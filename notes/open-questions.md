# Open questions

Only unanswered questions. When one is answered, add a dated entry to `research-log.md`, put any
design decision in `archipelago.md`, and delete it here.

## Still to see in play
- **Crystal pickup:** no crystal appeared yet (the game tried to place some, but none showed on
  2026-12-25). Candidates: `AugmentCrystalItem.OnPickedUp`, `SpecialEventGraph.CollectCrystal`.
- **What lets crystals spawn:** still refused after the anvil repair (2026-12-26). They may just be
  random (user); lead: the Acolyte's queued `augmentshop` story beat. Keep watching `TrySpawnCrystal`.
- **Story beats that never end:** the Blacksmith's `anvilunlock` beat played three times without
  `StoryEventEnded` and saved no `story_*` key; the arrow went away after the first talk and the user
  thinks it was a game bug. Watch whether other beats do the same before choosing the check hook.
- **Granting a crystal from AP:** the anvil's 2 free crystals (vanilla, not checks) arrived without any
  watched hook; if crystals become AP items, find how to add one (save key `augment_crystals`).
- **Gold key, one of a pair** (user, 2026-12-25): carried in an arm holster, two needed. What it opens is
  unknown; one guess is a closed connector door like the Scorched Archives'. Not known, test it.

## Before building the apworld
- **Relic logo and ghost relics:** how to swap a relic's model for a 3D AP logo with hover text naming
  the item, and show unowned relics see-through and un-grabbable. Lead: the game already has
  `ScryingGlassItem.SetMaterialTransparent(material, alpha)` (co-op crystals use a see-through state).
- **Locked relics in the pool:** how to make relics the save hasn't unlocked yet appear in runs.
- **Item effects:** heart container (current run only), +10 insight, and the traps/bonuses (heal 1,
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
