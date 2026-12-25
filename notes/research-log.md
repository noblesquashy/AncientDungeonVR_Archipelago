# Research log

## 2026-08-01
- Kicked off project. Confirmed test rig: Quest 3 via Steam Link/SteamVR to PC (PCVR mods path applies).
- Surveyed ADVR modding hub and Archipelago repo structure. Findings written into `advr-modding.md` and `archipelago.md`.
- Fandom wiki full-page fetches failed (HTTP 402) in this environment; relied on WebSearch snippets. Full pages still need manual review — see `open-questions.md` access notes.
- `erthu.de/modding_docu.html` full reference not yet extracted (JS app, needs manual browsing).
- Identified two open questions that block later design work: Lua sandbox I/O capability, and exact meaning of "multiplayer" for this project. See `open-questions.md`.
- Decided: user will create the GitHub repo and push themselves; this session only does local `git init` + scaffold commit.

## 2026-08-01 (cont'd) — fandom pages folded in
- WebFetch/curl are both blocked by the fandom wiki (402/403) even directly, confirmed not fixable from this environment. User manually saved 11 pages via browser "Save Page As" into `fandomdownload/`.
- Extracted clean article text with a local BeautifulSoup script (stripped nav/scripts, kept body) and read all of them in full. Rewrote `advr-modding.md` and added `lua-callbacks-reference.md` with the complete callback table.
- Key new findings: ADVR's Lua runs on **MoonSharp**; no file/socket APIs are exposed anywhere in the modding surface, which now strongly (not just plausibly) points to the file-polling bridge pattern for the AP client — see updated `open-questions.md`. Multiplayer netcode is very likely **Photon Fusion** (`NetworkObject`, `stateAuthority`, `isMasterClient()`/`isProxy()`). Confirmed exact `mod.modinfo` JSON schema, exact content-type folder names, and that mods must be delivered as `.zip` as of ea1.8.0. Corrected the mods install path for Steam (`AppData\LocalLow\Erthu\Ancient_Dungeon\ADVR_Mods`, not the previously guessed `StreamingAssets/mods`).
- `fandomdownload/` is ~39MB of raw HTML+assets, added to `.gitignore` — the useful content now lives in the notes files instead.

## 2026-08-01 (cont'd) — Archipelago docs read in full
- Pulled `adding games.md`, `world api.md`, `apworld_dev_faq.md`, and `network protocol.md` as raw markdown from GitHub (no fetch issues here, unlike fandom) and read all four in full. Rewrote `archipelago.md` with the client/world dev sequence, packet cheat-sheet, and recommended build order (client PoC before World, per the dev FAQ).
- Big finding: AP has built-in same-slot coop for "remote-items" games — multiple clients on one slot all get all items, and see each other's checks via `RoomUpdate`. This resolves the multiplayer-scope open question (see `open-questions.md`) — recommend building fully remote-items from the start, which gets ADVR's native co-op mapped onto AP coop for free. Still want a quick user confirm before treating it as locked in.
- User clarified: currently researching/planning on Mac, but primary dev/test machine will be Windows 11 (that's where SteamVR + ADVR actually run). Updated `CLAUDE.md` and `roadmap.md` to default future setup guidance to Windows.
- Reordered the roadmap to match the AP FAQ's recommended sequence: client proof-of-concept before the World skeleton (previously had these swapped).

## 2026-08-01 (cont'd) — multiplayer design confirmed
- User confirmed: build the client fully remote-items from the start, accepting no offline-solo-without-server as a tradeoff. Moved this from "scope-critical open question" to "resolved decision" in `open-questions.md` and updated `roadmap.md` accordingly (dropped the separate "confirm with user" step, added a same-slot-coop test step after solo end-to-end works).

## 2026-12-24 — step 2 started on the Windows rig; new release checked
- First session on the Windows 11 machine. ADVR installed at `E:\SteamLibrary\steamapps\common\Ancient Dungeon VR`, version **ea0.1.11.2**. VS Code was already there; installed the ADVR Modding Tools extension (v1.110.0, matches ea0.1.11.0) + sumneko.lua via `code --install-extension`.
- New big release (ea0.1.11.0) changes that matter: the Lua runtime is **WattleScript** (MoonSharp fork); the game is **IL2CPP** (no `Managed/ADVR.dll`, so dnSpy is out); script functions are `ADVR.`-prefixed; relic text comes from `language/english.csv`; new `onPrePickupTaken` event; `mods_in_development` was fixed in ea0.1.10.1. Full list in `advr-modding.md` → "Current game version".
- Old notes' "ea1.8.0" was a misreading of **ea0.1.8.0**.
- `global-metadata.dat` holds the strings `ADVR_Mods`, `ADVR_Mods/` and `mods/mods_in_development`; which base folder the dev folder hangs off is unknown, so the test covers both candidates.
- Built `mods/ap_hello` (a relic that logs `[APHELLO:<id>]` lines and probes which Lua globals exist) and `tools/deploy_mod.py`. `loadtest` mode deployed three renamed copies: `ADVR_Mods/ap_hello_zip.zip`, `ADVR_Mods/mods_in_development/ap_hello_dev/`, `mods/mods_in_development/ap_hello_dev2/`. Waiting on the user's in-VR test; results get read from `Player.log`.
- **In-VR test results (same day):** only the zip in `ADVR_Mods` loads; all four unzipped `mods_in_development` candidates failed. First probe crashed because ADVR binds C# `Type` to the global `type`. After the fix: `io`/`require`/`load`/`dofile` are nil and `os` only has `time`, so **no file or network I/O from Lua**. `applyupgrade ap_hello` in the home base made `RegisterItem` throw; inside a run it worked. Once owned, the relic got `onGlobalTick` plus `onPrePickupTaken`/`onPickupTaken` for a `gold_chime` pickup. Before it was owned, it got no global events.
- Consequence: the file-polling bridge can't be done from pure Lua. Outbound via tailing `Player.log` works. Inbound is a new open question; options are a C# loader plugin or abusing `RoomCreator.ReadAllRoomFilesFromDisk`. The console is opened with Trigger + Grip on both controllers, not `c`.
