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
