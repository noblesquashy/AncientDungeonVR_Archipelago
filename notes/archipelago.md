# Archipelago integration reference

Archipelago (AP) is a Python framework for multiworld randomizers, at `github.com/ArchipelagoMW/Archipelago`.

## Adding a game has two parts
- **World** — Python, lives in `worlds/<game>/` in an AP checkout. Defines items, regions, locations, and the logic rules used during generation (`create_items`, `create_regions`, etc.). This is what makes the game generatable as part of a multiworld.
- **Client** — the bridge program between the running game and the AP server. Connects to the server over **WebSocket**; can be written in any language. Talks to the actual game via whatever channel the game exposes (memory reading, socket, file, etc. — game-specific).

An "apworld" is the packaged combination of world logic + (often) a client, distributed as a single unit.

## Key docs to read in full (not yet done)
- `docs/adding games.md`
- `docs/world api.md`
- `docs/apworld_dev_faq.md`
(all in the ArchipelagoMW/Archipelago repo `docs/` folder)

## Bridge transport prior art
- Emulator-based games (BizHawk/RetroArch pattern): a Lua script inside the emulator opens a direct socket (`socket.dll`) to the AP client process.
- Some non-emulator PC games instead use a **text-file communication path** in `%AppData%`, polled by the client — avoids needing socket support inside the game/mod itself. Likely template for ADVR if its Lua sandbox turns out to disallow sockets (see `open-questions.md`).
- Comparable indie/co-op game integration to study as a reference: "Archipelago Randomizer for REPO" (Thunderstore) — architecturally similar scope, though REPO's mod layer is C#/BepInEx rather than Lua.
