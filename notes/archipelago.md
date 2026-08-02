# Archipelago integration reference

Sources: `docs/adding games.md`, `docs/world api.md`, `docs/apworld_dev_faq.md`, `docs/network protocol.md` from ArchipelagoMW/Archipelago (`main` branch), read in full 2026-08-01.

## The two parts, recap
- **World** — Python package under `/worlds/<game>/` in an AP checkout. Defines items, regions, locations, access-rule logic for generation. Loaded automatically via `AutoWorld`.
- **Client** — bridge between the running game and the AP server, any language, talks to the server over **WebSocket**. For us: an ADVR Lua mod (can't do sockets itself, see `advr-modding.md`) + an external process that does the actual AP websocket work, connected via the file-polling bridge.

## Recommended build order (from the APWorld Dev FAQ — don't do World-first)
1. **Game client proof-of-concept first.** Figure out how to grant one item and detect one location check in ADVR (not the whole game, just one of each). Separately, prove you can open a websocket to a real AP server — the suggested trick is generating a multiworld with an *already-supported* game and having your prototype client "pretend" to be that game, so you can test protocol handling before your own World exists.
2. **Then a trivial APWorld** — hardcoded, same items/locations every generation. Fastest path: copy `worlds/apquest/` (the repo's own minimal reference world) and edit it — this is explicitly the recommended starting template, not writing one from scratch.
3. **First real end-to-end test**: generate a multiworld with your APWorld, run a local server (`docs/running from source.md`), connect your real ADVR client, check one location in-game, confirm the item round-trips.
Rationale: infeasibility should surface early (hence client-first), and "is this actually fun to play" matters as much as "does it technically work."

## Client — hard requirements
- WebSocket, both secure and unsecure; must reconnect on drop.
- Must handle the server changing/reassigning its port for a saved connection.
- Send a `StatusUpdate` packet when the player completes the goal (this is how "victory" is reported — **not** related to generation-time "events", see below).
- **Location handling:** send a `LocationChecks` packet when the player does the in-game thing. If the client wasn't connected when a one-time action happened, it must detect and (re)send that check on next connect (e.g. by reading save-file flags) — checks must never be silently lost.
- **Item handling:** must be able to grant an item on demand at any time (items can arrive from other players' actions, whenever). Must handle receiving the *same* item more times than the game normally allows (starting inventory, item links, admin commands, cheats — no assumptions about count). Must handle items with no attributable player/location (server/admin-granted). Must track a "last processed item index" (persisted locally) against the `index` field on `ReceivedItems` to detect desync and know what's already been granted — this is how a reconnecting client avoids re-granting or missing items.

## Connection handshake
1. Client opens WebSocket → server sends `RoomInfo`.
2. Client optionally sends `GetDataPackage` → server sends `DataPackage` (item/location name↔id maps per game, with a checksum for cache invalidation — worth caching locally rather than re-fetching every connect).
3. Client sends `Connect` (game name, slot name, uuid, version, `items_handling` flags, tags) → server sends `Connected` or `ConnectionRefused`.
4. Server may immediately send `ReceivedItems` for anything queued.
5. Server broadcasts `PrintJSON` (join notice) to everyone.

`items_handling` bitflags on `Connect` (we'll almost certainly want all three set — see "remote items" below): `0b001` items from other worlds, `0b010` items from own world (requires 0b001), `0b100` starting inventory (requires 0b001).

## Key packets cheat-sheet
| Direction | Packet | Use |
|---|---|---|
| C→S | `Connect` | authenticate, declare game/slot/items_handling |
| C→S | `LocationChecks` | report checked location ids (dupes are fine, no-op) |
| S→C | `ReceivedItems` | `index` + list of `NetworkItem` to grant |
| C→S | `StatusUpdate` | report goal completion / client state (`ClientStatus` enum) |
| C→S | `Sync` | request a fresh `ReceivedItems` to resync after detecting a bad index |
| C→S/S→C | `Get`/`Set`/`SetNotify`/`Retrieved`/`SetReply` | server-side key/value "data storage" — could be handy for cross-process state beyond the core item/location loop, not required for MVP |
| S→C | `PrintJSON` | chat/system messages, can surface in-game |

`NetworkItem = {item, location, player, flags}` — `flags` bit 0b001 = logically-advancing, 0b010 = useful, 0b100 = trap.

## World — dev sequence (methods called in this order during generation)
`stage_assert_generate` → `generate_early` (read player options) → `create_regions` (place `Region`s + `Location`s, must include one named by `origin_region_name`, default `"Menu"`) → `create_items` (fill `multiworld.itempool`, item count must equal location count) → `set_rules` (access rules via `set_rule`/`add_rule`, e.g. `state.has("Sword", player)`) → `connect_entrances` → `generate_basic` → `pre_fill`/`fill_hook`/`post_fill` → `generate_output` (write the actual mod/patch file consumed by the client) → `fill_slot_data` (small JSON blob sent to client on connect, e.g. selected options).

Core concepts: **Region** (logical container, not necessarily a physical dungeon area — could map to "run number N" or "floor type" for us), **Entrance** (region→region transition with an access rule), **Location** (a checkable spot, `name`+`id`, lives in a region), **Item** (`name`+`id`+classification: `progression`/`useful`/`filler`/`trap`), **Events** (generation-only fake item+location pairs used purely for logic/spoiler clarity, e.g. "Defeat the Beast" — never sent over the network, not the same thing as `StatusUpdate`).

Starting point recommendation for us: copy `worlds/apquest/` as the skeleton once we're ready to write code, per the FAQ's own advice.

## Multiplayer — the scope question is basically answered
Per the `network protocol.md` **Coop appendix**: Archipelago already has native same-slot coop, server-facilitated, no special world code needed:
- If a world is a **"remote-items" game** (an `AutoWorld` attribute), *every* client connected to that slot receives *every* item for that slot, always — the server doesn't try to guess who "already has" what.
- Multiple clients (i.e. multiple physical players) can connect to the **same slot** simultaneously. To see a coop partner's location checks reflected on your own client, listen for `RoomUpdate` → `checked_locations`.

This maps cleanly onto both readings from `open-questions.md`:
- **Standard AP multiworld:** each ADVR instance = its own slot, one client, unaffected by any of this.
- **ADVR's native co-op:** each physical co-op player in one ADVR session runs their own lightweight client bridge, all connected to the *same* AP slot. Because ADVR is a remote-items game (our client would always set all `items_handling` flags), every co-op partner automatically receives every item the party finds, and each partner's location checks show up for the others via `RoomUpdate`.

**Recommendation:** build the client as fully remote-items (never locally-implement item placement) from the start — it's already the simplest option per the World API doc ("you have to implement remote items anyway"), and it's what makes same-slot coop work for free. Local items would only be relevant if we later wanted fully-offline single-slot solo play without an AP server, which isn't a stated goal. Worth a quick confirmation with the user before locking this in, but no architecture blocker remains.

DeathLink (optional, standard AP feature): a `Bounce` packet variant broadcast to all clients tagged `DeathLink` when one player dies, so their deaths can trigger deaths elsewhere. Thematically fits ADVR's existing `onPlayerDeath`/`onPartyDeath` callbacks well — worth considering as a fun opt-in later, not required for MVP.

## Still to read when we start writing the client
- `docs/running from source.md` (local server setup for testing)
- `worlds/apquest/` itself, once we're ready to copy it
- `CommonClient.py` (reference Python client implementation) if we build the bridge in Python
