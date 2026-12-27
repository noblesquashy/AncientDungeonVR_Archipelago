# Ancient Dungeon VR Setup Guide

## Required Software

- Ancient Dungeon VR on Steam (PC VR; the Quest standalone version can't be modded).
- [MelonLoader](https://melonwiki.xyz/) 0.7 or newer, installed into the game folder.
- The ADVR Archipelago mod (`ADVRArchipelago.dll`) from the release page.
- [Archipelago](https://github.com/ArchipelagoMW/Archipelago/releases) 0.6.7 or newer, for generating and hosting.

## Installing the mod

1. Install MelonLoader into the Ancient Dungeon VR folder and start the game once, then close it. This creates the
   `Mods` and `UserData` folders.
2. Copy `ADVRArchipelago.dll` into the game's `Mods` folder.
3. Start the game once more and close it. This adds an `[ADVRArchipelago]` section to
   `UserData\MelonPreferences.cfg`.

To play the normal game again, remove `ADVRArchipelago.dll` from `Mods` (or set `Enabled = false` in that section).
Your saves are not changed by installing or removing the mod.

## Installing the apworld

Double-click `ancient_dungeon_vr.apworld`, or copy it into the `custom_worlds` folder of your Archipelago install.

## Configuring your YAML file

Your YAML sets your options. Use the player options page, or edit `Ancient Dungeon VR.yaml` (found in the Archipelago
`Players\Templates` folder after installing the apworld, or with this release). The presets `Short`, `Everything`
and `Hard` are ready to use. Set `name:` to the slot name you want.

## Joining a multiworld game

1. Open `UserData\MelonPreferences.cfg` in the game folder and fill in the `[ADVRArchipelago]` section:
   ```toml
   [ADVRArchipelago]
   Enabled = true
   Server = "archipelago.gg:38281"
   Slot = "YourSlotName"
   Password = ""
   ```
2. Start the game and choose an **empty save slot**. Once the mod has connected, it binds the new save to your seed
   and shows "This save now belongs to this Archipelago seed."
3. Play. To continue later, load the same save; the mod reconnects by itself. You can also play while the server is
   down: checks are kept and sent once it's back.

A save that already has normal progress, or belongs to another seed, is left as it is: the mod stays off for it and
says so ("Archipelago is off for this save: ..."). The mod also waits for the server before it binds a new save,
so the first time, start the game with the server running.

## Where are my backups?

`UserData\ADVRArchipelago\save_backups` in the game folder. Each folder is a full copy of one save slot, made when a
save was bound to a seed, the first time each session an Archipelago save loads, and before the game deletes a slot.
To restore one, copy its files back into `%USERPROFILE%\AppData\LocalLow\Erthu\Ancient_Dungeon\Slot_N` while the game
is closed.

## Troubleshooting

The mod writes lines starting with `[AP]` to `MelonLoader\Latest.log` in the game folder. Your seed's own record
(items received, checks sent) is in `UserData\ADVRArchipelago\seeds`.
