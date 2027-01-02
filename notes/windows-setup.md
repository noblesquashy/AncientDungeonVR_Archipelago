# Windows dev/test machine setup

What to install on the dev/test PC (Windows 11) and how a test session runs. Game and engine details
are in `advr-modding.md`.

## Install
1. **ADVR** via Steam, run through **SteamVR**; Quest 3 connected with **Steam Link** (PCVR, not standalone).
2. **MelonLoader v0.7.5** (installed 2026-12-24), manually from `MelonLoader.x64.zip` (GitHub releases),
   extracted into the game folder `E:\SteamLibrary\steamapps\common\Ancient Dungeon VR\`. That adds
   `winhttp.dll` (the proxy that boots the loader) and `MelonLoader\`. Needs the .NET 6 runtime
   (6.0.36 installed). The first launch runs Cpp2IL to generate interop assemblies, which takes minutes.
3. **.NET SDK** (6.0.428 and 8.0.x installed) to build the plugin.
4. **Python 3** (3.14, `py` launcher) for `tools/`.
5. **Archipelago 0.6.7** frozen install at `E:\Archipelago` (generate and host; apworlds go in
   `custom_worlds\`). For `tools/build_apworld.py` (tests, YAML templates, packaging) also an AP
   **source checkout** of tag 0.6.7 with a Python 3.12 venv next to it named `venv312`
   (`uv venv -p 3.12 venv312`, then `uv pip install -r requirements.txt pytest` with that venv). Run
   with `SKIP_REQUIREMENTS_UPDATE=1`. Lasting checkout (2027-01-01): `E:\apsrc\ap` with `E:\apsrc\venv312`
   (`py tools/build_apworld.py --ap E:\apsrc\ap`; other worlds' import errors in its output are noise).
6. **Git for Windows** (includes Git Bash).
7. Optional: **VS Code** with the "ADVR Modding Tools" extension (`erthugames.advr-modding-tools`). We no
   longer write Lua mods, but its `lua-definitions/library/` folder
   (`%USERPROFILE%\.vscode\extensions\erthugames.advr-modding-tools-*`) documents the game's API.

Reference game files: `<game>\Ancient_Dungeon_Data\StreamingAssets\gamedata` (relics, quests, world graph
as Lua/JSON). The game is IL2CPP, so there's no `ADVR.dll` to decompile; `tools/dump_api.ps1` lists every
type and method instead.

## Build the plugin
`cd plugin/APClient` then `dotnet build -c Release`. It builds `ADVRArchipelago.dll` and copies it to
`<game>\Mods\` (the copy fails, with a warning, while the game runs). `dotnet build -c Release
-p:Deploy=false` builds without copying, e.g. while the user is in vanilla mode. The game must have been launched
once with MelonLoader so `MelonLoader\Il2CppAssemblies\` exists. On another PC:
`dotnet build -c Release -p:GameDir="D:\path\to\Ancient Dungeon VR"`, and set `ADVR_GAME_DIR` for the tools.

## Vanilla and AP mode
- `py tools/game_mode.py status|ap|vanilla`. `vanilla` renames `winhttp.dll` → `winhttp.dll.off`, so
  MelonLoader and the plugin never load. The game must be closed to switch.
- Lighter option: `Enabled = false` under `[ADVRArchipelago]` in `<game>\UserData\MelonPreferences.cfg`
  makes the plugin inert, but MelonLoader still loads.
- **Uninstall:** first move `UserData\ADVRArchipelago\` somewhere safe (save backups and every seed's
  state live there), then delete `winhttp.dll`, `MelonLoader\`, `Mods\`, `Plugins\`, `UserData\` and
  `UserLibs\` from the game folder. Steam "verify files" doesn't remove them. The game's own saves
  (`%USERPROFILE%\AppData\LocalLow\Erthu\Ancient_Dungeon`) are never touched by uninstalling.

## Test session
AP only acts on a save bound to the seed; use a **new, empty save slot** for each seed (`archipelago.md`
→ "First build" → Save safety). Every other save plays as vanilla even in AP mode.
1. Close the game, `py tools/game_mode.py ap`, build the plugin.
2. Connect in the game (plugin 0.6.0+): pick the slot, press Start; a fresh save asks "Is Save Slot N an
   Archipelago save slot?", then the connect window asks for server, slot name and password (prefilled
   with the last used ones; a bound save asks every time it is started).
   - **Real server:** Server `localhost:38281` (or the room's address), Slot name = the YAML's name,
     Password if any (a server started without one accepts any). A bound save opens on any address that
     hosts its seed (it is tied to seed + slot name), so a room back on a new port works from the menu.
     Generate and host with the AP install, apworld in `custom_worlds\`:
     `E:\Archipelago\ArchipelagoGenerate.exe --player_files_path <yaml dir> --outputpath <dir>`, then
     `ArchipelagoServer.exe --port 38281 --server_password <admin pw> <the seed .zip>` (restarting: the
     same .zip; it loads its .apsave itself, and refuses the .apsave given directly). Send items with
     `py tools/ap_send.py --server localhost:38281 --slot ADVR --admin <pw> "<item>"`; stop the server
     cleanly with `... --admin <pw> /save /exit` (Git Bash: `MSYS_NO_PATHCONV=1` first).
   - **Offline test mode:** Server `offline`. Items come from `py tools/ap_send.py "<item>"` (names:
     `--list`); `py tools/auto_unlock.py [FLOOR ...]` sends each floor's unlock 10 s after the game
     refuses entry. `--reset` moves the offline state aside (then use another empty slot).
3. Optional: `py tools/save_watch.py` logs every save change. DeathLink seeds: `py tools/deathlink.py watch`
   shows every death the server passes on; `py tools/deathlink.py send` kills the player as another
   player's death would (live server only).
4. Play. The in-game console is turned on in Settings → Advanced → Ingame Console and opened with
   Trigger + Grip on both controllers (`player invincible true`, `applyupgrade <relic>` inside a run).
5. Afterwards read `<game>\MelonLoader\Latest.log` (`[AP]` lines), the seed's
   `UserData\ADVRArchipelago\seeds\<seed>\journal.txt` and `scout\`. Then stop the helpers and
   `py tools/game_mode.py vanilla`.

Plugin settings (`[ADVRArchipelago]` in MelonPreferences.cfg): `Enabled`; `Server`, `Slot`, `Password` (the
last used in the game's menu, its prefill; no longer read at startup since 0.6.0);
`MessageAngle` (20; check and item messages only, notices sit where the game puts its own), `Scout` (record discoveries), `Probe` (log the methods in `Probe.cs` Targets; off
by default). Old entries from 0.3.x (`GhostTest`, `GhostRelicPercent`, `LogoRelicPercent`) do nothing now.
