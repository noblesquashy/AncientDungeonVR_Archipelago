# Windows dev/test machine setup

Checklist for setting up the primary dev/test machine (Windows 11). Reference only — details behind each item live in `advr-modding.md`; this just tells you what to install and where things are.

1. **ADVR** — installed via Steam, run through the **SteamVR** runtime, Quest 3 connected via **Steam Link** (PCVR, not Quest-standalone).
2. **Editor** — VS Code + the **"ADVR Modding Tools"** extension (`erthugames.advr-modding-tools`). It auto-installs `sumneko.lua` as a dependency; gives real-time linting, mod-structure validation, and a "Create New ADVR Mod" scaffold command.
3. **Mods folder** — `C:\Users\<USER>\AppData\LocalLow\Erthu\Ancient_Dungeon\ADVR_Mods`. If a mod doesn't load, also check the exe-adjacent `Ancient_Dungeon\ADVR_Mods` folder. Mods must be delivered as a `.zip` (as of ea1.8.0) — still need to confirm whether the `mods_in_development` folder allows unzipped iteration for faster dev loops (open item, roadmap step 2).
4. **Reference game files** — on this PC: `E:\SteamLibrary\steamapps\common\Ancient Dungeon VR\Ancient_Dungeon_Data\StreamingAssets\gamedata` has the default relics/quests/etc. Lua as real working examples. The game is IL2CPP now, so there is no `ADVR.dll` to open in dnSpy; the API reference is the extension's `lua-definitions/library/` folder (`%USERPROFILE%\.vscode\extensions\erthugames.advr-modding-tools-*`).
4b. **Deploy script** — `py tools/deploy_mod.py mods/<mod> dev|zip|loadtest|clean` copies a mod from the repo into the game's mods folders.
5. **Fast testing** — the console is turned on in Settings → Advanced → Ingame Console and opened with Trigger + Grip on both controllers. Grant test relics inside a run, not in the home base. Original notes (key `c` is from the old wiki): — in-game debug console (`c` to open): `applyupgrade <id>` to instantly grant a custom item without a full run, `debug applyallupgrades true` to smoke-test everything at once, `spawn`/`test_room` for other cases. Full command list in `advr-modding.md`.
6. **Git** — Git for Windows (includes Git Bash) so this repo can be cloned and pushed from here too.
7. **Python 3** — installed (3.14, `py` launcher). Used by `tools/deploy_mod.py` now, and by Archipelago World/server work later.

Anything not covered here — full Lua callback list, `mod.modinfo` schema, install path corrections, engine/runtime details — is in `advr-modding.md` and `lua-callbacks-reference.md`.

## MelonLoader (C# mod loader), installed 2026-12-24 for testing
- **v0.7.5**, installed manually from `MelonLoader.x64.zip` (GitHub releases). Its contents were extracted into the game folder `E:\SteamLibrary\steamapps\common\Ancient Dungeon VR\`, adding `winhttp.dll` (the proxy that boots the loader) and `MelonLoader\`. Requires the .NET 6 runtime, already installed (6.0.36).
- C# mods (`.dll`) go in `<game>\Mods\`. ArcadeMovement 1.0.1 was tried and removed: it is built for the pre-ea0.1.11 `Assembly-CSharp` and fails.
- **Our plugin:** `cd plugin/APClient` then `dotnet build -c Release`. It builds `ADVRArchipelago.dll` and copies it to `<game>\Mods\`. Needs the .NET SDK (6.0.428 and 8.0.x are installed). The game must have been launched once with MelonLoader so `MelonLoader\Il2CppAssemblies\` exists. Its log lines start with `[AP]` in `<game>\MelonLoader\Latest.log`.
- First launch runs Cpp2IL to generate interop assemblies, which can take minutes with a console window on the desktop. The log is at `<game>\MelonLoader\Latest.log`.
- **Uninstall:** delete `winhttp.dll`, `MelonLoader\`, `Mods\`, `Plugins\`, `UserData\` and `UserLibs\` from the game folder. Steam "verify files" does not remove these extras.

## Switching between vanilla and AP play (added 2026-12-25)
- `py tools/game_mode.py status`: shows whether MelonLoader and the AP Lua mod are active.
- `py tools/game_mode.py vanilla`: renames `winhttp.dll` → `winhttp.dll.off` (MelonLoader and our plugin never load, the game runs untouched) and moves `ap_hello.zip` to `...\Ancient_Dungeon\ADVR_Mods_disabled\`. **Current mode as of 2026-12-25: VANILLA.**
- `py tools/game_mode.py ap`: reverses both. The game must be closed for either.
- Lighter option: `Enabled = false` under `[ADVRArchipelago]` in `<game>\UserData\MelonPreferences.cfg` disables the plugin's behaviour, but MelonLoader still loads.

## Offline AP test loop (plugin 0.1.x)
1. `py tools/game_mode.py ap`, close the game, `cd plugin/APClient && dotnet build -c Release` (copies the DLL to `<game>\Mods`; fails to copy, with a warning, while the game runs).
2. `py tools/ap_send.py --reset`, then queue items, e.g. `py tools/ap_send.py "Coins x10" "Relic: gold_chime"`.
3. Optionally run a background log watcher that sends items when `[AP]` log lines appear (e.g. `gate refused player: ENTANGLED_THICKET` → send "Entangled Thicket Connector"). **Guard it** so it waits for the current build's load line, because `Latest.log` still holds the previous session until the game starts.
4. After play: read `<game>\MelonLoader\Latest.log` (`[AP]` lines, `probe #` lines) and `py tools/ap_send.py --status`.
- Plugin settings in `<game>\UserData\MelonPreferences.cfg` `[ADVRArchipelago]`: `Enabled`, `HudAngle` (45), `HudDistance` (1.3), `HudFontSize` (0.45).
