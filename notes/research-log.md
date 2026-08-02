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
