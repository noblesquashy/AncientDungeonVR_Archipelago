# Open questions

## Architecture-critical

**Does ADVR's embedded Lua sandbox permit sockets or file I/O?**
If yes: the mod can talk to an AP client process directly (e.g. local WebSocket).
If no (likely, for a sandboxed game-scripting Lua): need a file-polling bridge instead — a companion process polls a file the mod writes/reads, similar to the `%AppData%` text-file pattern seen in other AP integrations.
Resolve by: writing a tiny test mod that attempts a socket connection and a file write, see what the sandbox allows. (Step 3 in roadmap.)

## Scope-critical

**What does "multiplayer" mean for this project?**
Two readings, not mutually exclusive:
- (a) Standard AP multiworld: each player runs their own ADVR instance as a separate slot in one multiworld game.
- (b) ADVR's own native co-op sessions (which already have proxy/replication callbacks like `onPickupProxies`) being usable as a single AP slot/team, i.e. several people physically co-oping through one AP slot.
Need to pin this down with the user before designing the client — it changes what the bridge needs to synchronize. (Step 4 in roadmap.)

## Access notes (not blockers, just friction)

- `ancient-dungeon-vr.fandom.com` returns HTTP 402 via the WebFetch tool in this environment — full-page fetches fail. WebSearch snippets work as a partial substitute. Full pages need manual browser review.
- `erthu.de/modding_docu.html` is a JS single-page app — WebFetch only sees the nav shell. Needs manual browsing to extract the class/function/event reference.
