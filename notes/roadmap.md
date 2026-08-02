# Roadmap

**Current status (2026-08-01):** Research phase essentially complete on both sides (see `notes/advr-modding.md`, `notes/lua-callbacks-reference.md`, `notes/archipelago.md`). Both open architecture questions in `notes/open-questions.md` now have a working answer, pending empirical confirmation on one and a quick user confirm on the other. No code yet. **Primary dev/test machine going forward is Windows 11** (current machine is Mac, used for research/planning only) — default any setup instructions, paths, and tooling choices to Windows unless noted otherwise.

Per the AP dev FAQ, the recommended build order is **client proof-of-concept before World** — steps below are ordered accordingly (renumbered from earlier draft).

1. ~~Finish Archipelago research~~ — done 2026-08-01.
2. **Environment setup (on Windows)** — install VS Code + "ADVR Modding Tools" extension; confirm a minimal "hello world" mod loads via the PCVR mods folder (`C:\Users\<USER>\AppData\LocalLow\Erthu\Ancient_Dungeon\ADVR_Mods`, zipped — see `notes/advr-modding.md`). Also check whether the `mods_in_development` folder allows unzipped iteration.
3. **Resolve the sandbox question empirically** (see `notes/open-questions.md`) — write a tiny mod that tries file/socket access from Lua and see what happens, to confirm the file-polling bridge assumption.
4. **Client proof-of-concept** (per AP FAQ recommendation, before the World): in ADVR, grant one item and detect one location check via Lua; separately, get a companion process making a real AP websocket connection (can "pretend" to be an already-supported game to test protocol handling before our World exists).
5. **Trivial AP World skeleton** — copy `worlds/apquest/` as the starting template (recommended in the docs), map a handful of ADVR relics to AP items/locations.
6. **First end-to-end test** — generate a multiworld with the trivial World, run a local AP server, connect the real ADVR client, check one location in-game, confirm the item round-trips.
7. **Confirm the same-slot-coop plan with the user** (see `notes/open-questions.md`) before building it out — should be low-cost since remote-items already gets us there for free.
8. **Build out real item/location coverage and multiplayer**, per the confirmed scope from step 7.
