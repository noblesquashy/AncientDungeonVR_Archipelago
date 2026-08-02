# ADVR modding reference

Base game: Unity/C#. Mods are written in **Lua**; the C# host calls into Lua via a fixed set of **Lua Callbacks** (events) — this is the entire mod surface exposed to modders, not raw C# patching.

## Mod structure
- A mod is a folder containing `mod.modinfo` (exact schema not yet confirmed — check `Intro_to_Making_Mods`) plus subfolders per content type.
- Items/relics: `items/<relic_name>/<relic_name>.lua` + `<relic_name>.png` (or `.psd`). Folder name must match content name.
- Structure is strict — wrong layout can prevent the mod, or possibly the game, from loading correctly.
- Items implement callback functions, e.g. `onPickup()` fires when the player picks up the relic. Multiplayer proxy variants exist, e.g. `onPickupProxies(originalPlayerRef)` fires on other clients when the relic is picked up — ADVR has native co-op replication built into the modding API. Most functions may be prefixed `ADVR.function_name`.

## Install path (this project's setup: PCVR via Steam Link/SteamVR)
`.../Oculus/Software/erthu-ancient-dungeon-vr/Ancient_Dungeon_Data/StreamingAssets/mods`
(Quest-standalone path is different — `Android/data/de.erthu.ancientdungeonfull/files/ADVR_Mods` — not relevant to this setup but noted in case that changes.)

Enable in-game: Options panel → mods panel → enable the mod → press reload to apply.

## Tooling
VS Code + "ADVR Modding Tools" extension — syntax highlighting, mod templates, function/variable autocomplete lists. Install before writing the first real mod (roadmap step 2).

## Reference sources
- Wiki hub: `ancient-dungeon-vr.fandom.com/wiki/Modding_Compendium` — lists: Debug Console Documentation, Enabling Mods in ADVR, Transferring Save Files, Getting Game Files, Intro to Making Mods, Lua Callbacks, Item Modding Tutorial. (Also exists: Room Modding Tutorial, Versions — found via search, not linked from the summary we got of the compendium page itself.)
- Full class/function/event reference: `erthu.de/modding_docu.html` (JS app — sections: Welcome, Classes/Methods/Properties/Fields, Global Variables and Functions, Game Events, StringToObjectMapper entries). Not yet read in detail — needs manual browsing.
- Community: Discord `#modding` channel; Thunderstore (`thunderstore.io/c/ancient-dungeon-vr`); Nexus Mods (`nexusmods.com/ancientdungeon`); Steam Workshop guide "An Entry to Making Mods".

## Not yet confirmed (fill in during roadmap step 1)
- Exact `mod.modinfo` schema.
- Full Lua Callbacks list (only `onPickup`/`onPickupProxies` confirmed so far).
- Room/enemy/quest modding structure (only items confirmed so far).
- Which Lua runtime/library ADVR embeds (affects sandbox question in `open-questions.md`).
