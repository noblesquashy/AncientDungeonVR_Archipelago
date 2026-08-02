# Open questions

## Architecture-critical

**Does ADVR's embedded Lua sandbox permit sockets or file I/O?**
**Update 2026-08-01, now leaning "no":** confirmed the Lua runtime is **MoonSharp**, embedded by the game devs. Read through the full callback list and every modding tutorial (see `advr-modding.md`, `lua-callbacks-reference.md`) — nothing exposes `io.*`, `os.*`, or a socket library; the entire modding surface is mediated through specific bound objects (`pickup`, `player`, `game`, etc). MoonSharp doesn't expose host file/network APIs unless the embedder explicitly binds them, and ADVR's docs never mention doing so (if anything the trend is tightening: "Script class is no longer exposed due to security reasons" per the extension changelog).
Working conclusion: **plan for the file-polling bridge pattern** (companion process polls a file the mod writes/reads), not a direct in-Lua socket. Still needs a real empirical test — write a tiny mod that tries `io.open(...)` or similar and see if it errors — before fully committing (Step 3 in roadmap), but no longer a coin-flip.

## Scope-critical

**What does "multiplayer" mean for this project?**
Two readings, not mutually exclusive:
- (a) Standard AP multiworld: each player runs their own ADVR instance as a separate slot in one multiworld game.
- (b) ADVR's own native co-op sessions (which already have proxy/replication callbacks like `onPickupProxies`) being usable as a single AP slot/team, i.e. several people physically co-oping through one AP slot.
Need to pin this down with the user before designing the client — it changes what the bridge needs to synchronize. (Step 4 in roadmap.)

## Access notes (not blockers, just friction)

- `ancient-dungeon-vr.fandom.com` returns HTTP 402 via the WebFetch tool in this environment — full-page fetches fail. WebSearch snippets work as a partial substitute. Full pages need manual browser review.
- `erthu.de/modding_docu.html` is a JS single-page app — WebFetch only sees the nav shell. Needs manual browsing to extract the class/function/event reference.
