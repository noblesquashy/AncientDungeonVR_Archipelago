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
4. **Python 3** (3.14, `py` launcher) for `tools/`, and later the apworld.
5. **Git for Windows** (includes Git Bash).
6. Optional: **VS Code** with the "ADVR Modding Tools" extension (`erthugames.advr-modding-tools`). We no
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
- **Uninstall:** delete `winhttp.dll`, `MelonLoader\`, `Mods\`, `Plugins\`, `UserData\` and `UserLibs\`
  from the game folder. Steam "verify files" doesn't remove them.

## Test session
1. Close the game, `py tools/game_mode.py ap`, build the plugin.
2. Optional: `py tools/ap_send.py --reset` for a fresh AP state, then queue starting items, e.g.
   `py tools/ap_send.py "Coins x10" "Relic: gold_chime"`.
3. Start the helpers: `py tools/auto_unlock.py [FLOOR ...]` (sends each floor's unlock 10 s after the
   game refuses entry; named floors are held back) and `py tools/save_watch.py`.
4. Play. The in-game console is turned on in Settings → Advanced → Ingame Console and opened with
   Trigger + Grip on both controllers (`player invincible true`, `applyupgrade <relic>` inside a run).
5. Afterwards read `<game>\MelonLoader\Latest.log` (`[AP]` lines), `UserData\ADVRArchipelago\scout\`
   and `py tools/ap_send.py --status`. Then stop the helpers and `py tools/game_mode.py vanilla`.

Plugin settings (`[ADVRArchipelago]` in MelonPreferences.cfg): `Enabled`, `MessageAngle` (30),
`Scout` (record discoveries), `Probe` (log the methods in `Probe.cs` Targets; off by default),
`GhostTest` (potatoes and a random set of relics see-through and ungrabbable, another set shown as
the AP logo; on in 0.3.5), `GhostRelicPercent` (33) and `LogoRelicPercent` (33).
