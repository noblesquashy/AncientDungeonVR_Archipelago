# Ancient Dungeon VR × Archipelago

A mod that turns **Ancient Dungeon VR** (ADVR) into an [Archipelago](https://archipelago.gg) randomizer
game, single-player or multiworld. Work in progress: the in-game client works offline; the real AP
connection and the apworld are next (see `notes/roadmap.md`).

The client is a **MelonLoader C# plugin** that runs inside the game: it sends location checks,
grants received items and seals floors and connectors until their unlock item arrives.

## Folders
| Path | What's there |
|---|---|
| `plugin/APClient/` | The MelonLoader plugin (C#, .NET 6). Builds `ADVRArchipelago.dll`. |
| `tools/` | Python helpers for building, testing and switching the game between vanilla and AP mode. |
| `data/` | Relic and quest lists with the group's check rankings, and the generated game catalogue. |
| `notes/` | Living design and research notes. Start with `roadmap.md`. |

## Everyday commands (Windows, from the repo root)
| Command | Does |
|---|---|
| `py tools/game_mode.py status\|ap\|vanilla` | Show or switch mode. `vanilla` turns MelonLoader off; the game runs untouched. |
| `cd plugin/APClient && dotnet build -c Release` | Build the plugin; copies it into `<game>\Mods`. |
| `py tools/ap_send.py "<item>"` | Offline stand-in for the AP server: send an item (`--list`, `--status`, `--reset`). |
| `py tools/auto_unlock.py [FLOOR ...]` | During a test, unlock each floor 10 s after the game refuses entry. |
| `py tools/save_watch.py` | Log every change to the save files during a session. |
| `py tools/catalog_gamedata.py` | Regenerate the game catalogue after a game update. |

Paths default to this PC's install; set `ADVR_GAME_DIR` for another game folder. Setup from
scratch: `notes/windows-setup.md`.
