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

Status 2026-12-28 (late): restore on bind and a two-slot seed on archipelago.gg played and passed. Current (2027-01-01, built, not played): apworld **0.5.0** (`apworld/ancient_dungeon_vr`, YAML templates in `yaml/`, `tools/build_apworld.py`) and **MelonLoader C# plugin** `plugin/APClient` **0.8.0** (friends-test fixes, Server/Port fields, Starting Coin Donation; 0.7.1 is the published release) (a real AP client that only acts on a save slot bound to the seed, backups, never deletes, fills a fresh save in from the seed; connecting happens in the game's save slot menu, server "offline" = test mode). Player release: `py tools/build_release.py` (setup app in `installer/`, player guide = the repo `README.md`; developer guide `DEVELOPMENT.md`). Repo public; release v0.7.1 published (2026-12-28; `tools/publish_release.py`). Next (user, 2027-01-01): test 0.8.0 in the game, then the starting weapon option (weapon rando); `notes/roadmap.md`. Live tests: local server (`notes/windows-setup.md` → Test session) + `tools/ap_send.py --server` (items and `/save /exit`) and `tools/deathlink.py`; offline mode: server "offline" + `tools/ap_send.py`. `tools/game_mode.py` switches the game between vanilla and AP mode; the user also plays vanilla, so always leave a way back.
