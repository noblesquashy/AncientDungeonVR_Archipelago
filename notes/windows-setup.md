# Windows dev/test machine setup

Checklist for setting up the primary dev/test machine (Windows 11). Reference only — details behind each item live in `advr-modding.md`; this just tells you what to install and where things are.

1. **ADVR** — installed via Steam, run through the **SteamVR** runtime, Quest 3 connected via **Steam Link** (PCVR, not Quest-standalone).
2. **Editor** — VS Code + the **"ADVR Modding Tools"** extension (`erthugames.advr-modding-tools`). It auto-installs `sumneko.lua` as a dependency; gives real-time linting, mod-structure validation, and a "Create New ADVR Mod" scaffold command.
3. **Mods folder** — `C:\Users\<USER>\AppData\LocalLow\Erthu\Ancient_Dungeon\ADVR_Mods`. If a mod doesn't load, also check the exe-adjacent `Ancient_Dungeon\ADVR_Mods` folder. Mods must be delivered as a `.zip` (as of ea1.8.0) — still need to confirm whether the `mods_in_development` folder allows unzipped iteration for faster dev loops (open item, roadmap step 2).
4. **Reference game files** — `...\Ancient_Dungeon_Data\StreamingAssets\gamedata` has the default relics/quests/etc. Lua as real working examples. `...\Managed\ADVR.dll` has the C# (viewable via dnSpy, not editable).
5. **Fast testing** — in-game debug console (`c` to open): `applyupgrade <id>` to instantly grant a custom item without a full run, `debug applyallupgrades true` to smoke-test everything at once, `spawn`/`test_room` for other cases. Full command list in `advr-modding.md`.
6. **Git** — Git for Windows (includes Git Bash) so this repo can be cloned and pushed from here too.
7. **Python 3** — not needed yet (roadmap steps 2–4 are pure ADVR-side work), but will be needed once Archipelago World/server work starts (roadmap step 5+).

Anything not covered here — full Lua callback list, `mod.modinfo` schema, install path corrections, engine/runtime details — is in `advr-modding.md` and `lua-callbacks-reference.md`.
