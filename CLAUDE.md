# AncientDungeonMods

Goal: mod **Ancient Dungeon VR** (ADVR) so it can be played as an **Archipelago** (AP) randomizer game — both single-player and multiplayer.

- Test rig: Quest 3 → Steam Link → PC, running **SteamVR/PCVR** (not Quest standalone).
- Repo synced across two computers via GitHub; keep notes current so any session (fresh context included) can resume without re-deriving prior work.
- **Primary dev/test machine is Windows 11** (where ADVR + SteamVR actually run). Research/planning sessions may happen on Mac — default any setup steps, file paths, and tooling choices to Windows conventions unless a note says otherwise.

## Start here each session
1. Read `notes/roadmap.md` for current phase and next step.
2. Read `notes/open-questions.md` — resolve blockers before designing around them.
3. Read `notes/advr-modding.md` and `notes/archipelago.md` for the technical reference as needed; `notes/windows-setup.md` for the dev/test machine checklist.
4. Append noteworthy findings to `notes/research-log.md` (dated entries); update the other notes files in place (they're living docs, not logs).

First code landed 2026-12-24: `mods/ap_hello` (Lua load-test mod), `tools/deploy_mod.py` (zips a Lua mod into the game) and `plugin/APClient` (MelonLoader C# plugin proof of concept, the likely real client). Game is at ea0.1.11.x; see `notes/advr-modding.md` → "Current game version" and `notes/windows-setup.md` → MelonLoader.
