# Roadmap

**Current status (2026-08-01):** Research + scaffolding phase. No code yet. Next step is #1.

1. **Finish research** — read in full (browser, not automated fetch): ADVR wiki `Lua_Callbacks` (complete event list), `Room_Modding_Tutorial`, `Item_Modding_Tutorial`, `Getting_Game_Files`, `Versions`; `erthu.de/modding_docu.html` reference (JS-rendered, must browse manually); Archipelago repo `docs/adding games.md`, `docs/world api.md`, `docs/apworld_dev_faq.md`.
2. **Environment setup** — install VS Code + "ADVR Modding Tools" extension; confirm a minimal "hello world" mod loads via the PCVR mods folder (see `notes/advr-modding.md` for path).
3. **Resolve the sandbox question** (see `notes/open-questions.md`) — test empirically whether ADVR's Lua can open sockets/files directly, to pick the client-bridge transport.
4. **Resolve the multiplayer-scope question** with the user before designing the client (see `notes/open-questions.md`).
5. **Minimal AP world skeleton** — map a handful of ADVR relics to AP items/locations in a new `worlds/ancient_dungeon/` (Python, inside a local Archipelago checkout or as a standalone apworld).
6. **Minimal ADVR Lua mod** — reports location checks, receives items, using the chosen bridge transport from step 3.
7. **Wire end-to-end for single player.**
8. **Extend to multiplayer** per the scope resolved in step 4.
