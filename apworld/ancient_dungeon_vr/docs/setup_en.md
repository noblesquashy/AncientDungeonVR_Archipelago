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

With the mod installed you can still play normal saves: answer "No" when the game asks whether a new save is an
Archipelago save. To turn the mod off completely, remove `ADVRArchipelago.dll` from `Mods` (or set `Enabled = false`
in the `[ADVRArchipelago]` section of `UserData\MelonPreferences.cfg`). Your saves are not changed by installing or
removing the mod.

## Installing the apworld

Double-click `ancient_dungeon_vr.apworld`, or copy it into the `custom_worlds` folder of your Archipelago install.

## Configuring your YAML file

Your YAML sets your options. Use the player options page, or edit `Ancient Dungeon VR.yaml` (found in the Archipelago
`Players\Templates` folder after installing the apworld, or with this release). The presets `Short`, `Everything`
and `Hard` are ready to use. Set `name:` to the slot name you want.

## Joining a multiworld game

1. Start the game, pick an **empty save slot** in the save slot window and press Start.
2. The game asks "Is Save Slot N an Archipelago save slot?". Choose **Yes, Archipelago**.
3. Enter the room's address (Server, filled in with `archipelago.gg`) and port (for example `38281`), your slot name (the `name:` in your YAML) and
   the room's password, if it has one, with the on-screen keyboard. Press a field to type into it. Then press
   **Connect**.
4. Once connected the save starts, and the mod binds it to your seed: "This save now belongs to this Archipelago
   seed."
5. To continue later, pick the same save and press Start or Continue. The game asks for the room again (filled in
   with what you used last) and only opens the save on its own seed and slot. If the connection drops while you
   play, checks are kept and sent once it's back.

A save that already has normal progress is never asked about and plays as normal. A save from another seed opens
only when you connect to that seed's room.

## Where are my backups?

`UserData\ADVRArchipelago\save_backups` in the game folder. Each folder is a full copy of one save slot, made when a
save was bound to a seed, the first time each session an Archipelago save loads, and before the game deletes a slot.
To restore one, copy its files back into `%USERPROFILE%\AppData\LocalLow\Erthu\Ancient_Dungeon\Slot_N` while the game
is closed.

## Troubleshooting

The mod writes lines starting with `[AP]` to `MelonLoader\Latest.log` in the game folder. Your seed's own record
(items received, checks sent) is in `UserData\ADVRArchipelago\seeds`.
