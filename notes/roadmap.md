# Roadmap

**Current status (2026-08-01):** Research phase complete on both sides (see `notes/advr-modding.md`, `notes/lua-callbacks-reference.md`, `notes/archipelago.md`). Both open architecture questions in `notes/open-questions.md` are now resolved decisions — remote-items/same-slot-coop design confirmed by the user; the Lua sandbox conclusion still wants an empirical check but is no longer blocking. No code yet. **Primary dev/test machine going forward is Windows 11** (current machine is Mac, used for research/planning only) — default any setup instructions, paths, and tooling choices to Windows unless noted otherwise.

Per the AP dev FAQ, the recommended build order is **client proof-of-concept before World** — steps below are ordered accordingly.

1. ~~Finish Archipelago research~~ — done 2026-08-01.
2. **Environment setup (on Windows)** — install VS Code + "ADVR Modding Tools" extension; confirm a minimal "hello world" mod loads via the PCVR mods folder (`C:\Users\<USER>\AppData\LocalLow\Erthu\Ancient_Dungeon\ADVR_Mods`, zipped — see `notes/advr-modding.md`). Also check whether the `mods_in_development` folder allows unzipped iteration.
3. **Resolve the sandbox question empirically** (see `notes/open-questions.md`) — write a tiny mod that tries file/socket access from Lua and see what happens, to confirm the file-polling bridge assumption.
4. **Client proof-of-concept** (per AP FAQ recommendation, before the World): in ADVR, grant one item and detect one location check via Lua; separately, get a companion process making a real AP websocket connection (can "pretend" to be an already-supported game to test protocol handling before our World exists). Build it remote-items from the start per the confirmed design.
5. **Trivial AP World skeleton** — copy `worlds/apquest/` as the starting template (recommended in the docs), map a handful of ADVR relics to AP items/locations.
6. **First end-to-end test** — generate a multiworld with the trivial World, run a local AP server, connect the real ADVR client, check one location in-game, confirm the item round-trips.
7. **Same-slot coop test** — connect a second client to the same slot and confirm items/checks sync between two ADVR sessions, once solo end-to-end works.
8. **Build out real item/location coverage.**
