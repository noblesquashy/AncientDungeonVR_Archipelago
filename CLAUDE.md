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

Status 2026-12-25: the AP client is a **MelonLoader C# plugin** (`plugin/APClient`) with an offline file inbox standing in for the AP server (`tools/ap_send.py`). It already does checks, item grants and floor/connector barriers. `tools/game_mode.py` switches the game between vanilla and AP mode; the user also plays vanilla, so always leave a way back. Next steps: `notes/roadmap.md` → Next.
