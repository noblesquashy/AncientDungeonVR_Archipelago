# Roadmap

**Current status (2026-08-01):** ADVR-side modding research is essentially done (see `notes/advr-modding.md` + `notes/lua-callbacks-reference.md`, sourced from full wiki pages the user saved and I extracted/read). Archipelago-side research is still summary-level only. No code yet. Next step is #1 (Archipelago docs) then #2.

1. **Finish Archipelago research** — read in full: `docs/adding games.md`, `docs/world api.md`, `docs/apworld_dev_faq.md` from the ArchipelagoMW/Archipelago repo. (ADVR-side research is done; optionally still worth a manual skim of `erthu.de/modding_docu.html` for anything the tutorials missed, but not blocking.)
2. **Environment setup** — install VS Code + "ADVR Modding Tools" extension; confirm a minimal "hello world" mod loads via the PCVR mods folder (`C:\Users\<USER>\AppData\LocalLow\Erthu\Ancient_Dungeon\ADVR_Mods`, zipped — see `notes/advr-modding.md`). Also check whether the `mods_in_development` folder allows unzipped iteration.
3. **Resolve the sandbox question** (see `notes/open-questions.md`) — test empirically whether ADVR's Lua can open sockets/files directly, to pick the client-bridge transport.
4. **Resolve the multiplayer-scope question** with the user before designing the client (see `notes/open-questions.md`).
5. **Minimal AP world skeleton** — map a handful of ADVR relics to AP items/locations in a new `worlds/ancient_dungeon/` (Python, inside a local Archipelago checkout or as a standalone apworld).
6. **Minimal ADVR Lua mod** — reports location checks, receives items, using the chosen bridge transport from step 3.
7. **Wire end-to-end for single player.**
8. **Extend to multiplayer** per the scope resolved in step 4.
