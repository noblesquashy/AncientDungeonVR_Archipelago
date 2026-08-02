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
