# Open questions

## Architecture-critical

**Does ADVR's embedded Lua sandbox permit sockets or file I/O?**
**Update 2026-08-01, now leaning "no":** confirmed the Lua runtime is **MoonSharp**, embedded by the game devs. Read through the full callback list and every modding tutorial (see `advr-modding.md`, `lua-callbacks-reference.md`) — nothing exposes `io.*`, `os.*`, or a socket library; the entire modding surface is mediated through specific bound objects (`pickup`, `player`, `game`, etc). MoonSharp doesn't expose host file/network APIs unless the embedder explicitly binds them, and ADVR's docs never mention doing so (if anything the trend is tightening: "Script class is no longer exposed due to security reasons" per the extension changelog).
Working conclusion: **plan for the file-polling bridge pattern** (companion process polls a file the mod writes/reads), not a direct in-Lua socket. Still needs a real empirical test — write a tiny mod that tries `io.open(...)` or similar and see if it errors — before fully committing (Step 3 in roadmap), but no longer a coin-flip.

## Scope-critical

**What does "multiplayer" mean for this project?**
**Update 2026-08-01, essentially resolved:** Archipelago's `network protocol.md` documents a built-in "Coop" mode — for a **remote-items** game, every client connected to the same slot receives every item for that slot, and `RoomUpdate → checked_locations` lets each client see the others' checks. This satisfies both readings at once without extra design work:
- (a) Standard AP multiworld: each ADVR instance = its own slot/client, unaffected.
- (b) ADVR's native co-op: each physical co-op player runs their own client bridge, all pointed at the same slot — remote-items handles the sync automatically.
**Decision (pending a quick confirm with the user):** build the client fully remote-items from the start (never locally place items) — see `archipelago.md` for the reasoning. This resolves the architecture question; no longer blocking design. Only remaining loose end: confirm the user actually wants same-slot coop to work this way before it's load-bearing.

## Access notes (not blockers, just friction)

- `ancient-dungeon-vr.fandom.com` returns HTTP 402 via the WebFetch tool in this environment — full-page fetches fail. WebSearch snippets work as a partial substitute. Full pages need manual browser review.
- `erthu.de/modding_docu.html` is a JS single-page app — WebFetch only sees the nav shell. Needs manual browsing to extract the class/function/event reference.
