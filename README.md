# Ancient Dungeon VR × Archipelago

This mod turns **Ancient Dungeon VR** into an [Archipelago](https://archipelago.gg) randomizer game. Your
progress (floors, relics, food, hearts, weapons, insight upgrades and more) is shuffled into one big
multiworld with other players and other games. When you find something in the dungeon, it may be an item for
someone else's game, and their finds unlock things in yours.

### **[Download the latest release](https://github.com/noblesquashy/AncientDungeonVR_Archipelago/releases/latest)**

Most players only need the setup app from the release. This guide covers everything: installing (whether or
not you already have MelonLoader), making your YAML, joining a game, what changes in the dungeon, and what to
do when something goes wrong.

---

## Contents

1. [What you need](#1-what-you-need)
2. [Downloads](#2-downloads)
3. [Quick start](#3-quick-start)
4. [Installing with the setup app](#4-installing-with-the-setup-app)
5. [Installing by hand](#5-installing-by-hand)
6. [Making your YAML](#6-making-your-yaml)
7. [Joining a game](#7-joining-a-game)
8. [What changes in the dungeon](#8-what-changes-in-the-dungeon)
9. [Vanilla mode and Archipelago mode](#9-vanilla-mode-and-archipelago-mode)
10. [Your saves and backups](#10-your-saves-and-backups)
11. [Troubleshooting](#11-troubleshooting)
12. [Updating and uninstalling](#12-updating-and-uninstalling)
13. [For the host](#13-for-the-host)
14. [Credits](#14-credits)
15. [For developers](#15-for-developers)

---

## 1. What you need

- **Ancient Dungeon VR on Steam, played as PC VR** (SteamVR). Any headset that runs SteamVR games works,
  including a Quest through Steam Link, Air Link or Virtual Desktop. The Quest standalone version (from the
  Meta store) can't be modded.
- **Windows 10 or 11.**
- **An internet connection** for the install (MelonLoader is downloaded during setup and prepares itself on
  the first start) and to play (the game talks to the Archipelago server).
- Nothing else. The setup app runs on any Windows 10/11 PC as it is.

## 2. Downloads

Everything is on the [latest release](https://github.com/noblesquashy/AncientDungeonVR_Archipelago/releases/latest) page, under **Assets**:

| File | Who needs it |
|---|---|
| `ADVR-Archipelago-Setup-<version>.exe` | **Every player.** The setup app: installs everything, switches between vanilla and Archipelago mode, makes your YAML. |
| `ADVRArchipelago.dll` | Only if you install by hand (section 5). The setup app already contains it. |
| `ancient_dungeon_vr.apworld` | **The host** (the person generating the seed, section 13). |
| `Ancient-Dungeon-VR-default.yaml` | A YAML with the default settings, if you don't use the setup app's YAML maker (section 6). |
| `ADVR-Archipelago-<version>.zip` | All of the above in one download, with this guide and the licence notes. Unzip it first (right-click > Extract All). |

Your browser may warn that the .exe "isn't commonly downloaded". Choose **Keep** (in Edge: the **...** menu next
to the download > Keep > Show more > Keep anyway). It's a small app that isn't signed by a company; see
section 4.

## 3. Quick start

1. Close Ancient Dungeon VR.
2. Download the setup app from the [latest release](https://github.com/noblesquashy/AncientDungeonVR_Archipelago/releases/latest) and run it. Press **Install** on the first tab.
3. On the second tab, type your player name, pick your settings and press **Save my YAML...**.
4. Send the YAML file to the person generating the seed (the host).
5. When the host gives you the room address, start the game, pick an **empty save slot**, answer **Yes,
   Archipelago**, and connect.

The rest of this guide explains each step.

## 4. Installing with the setup app

The setup app works the same whether or not you already have MelonLoader. It looks at your game folder and only
does what's missing.

### Starting the app

Double-click the setup app (`ADVR-Archipelago-Setup-<version>.exe`, or `ADVR Archipelago Setup.exe` in the zip).
Windows may show **"Windows protected your PC"**, because the app
isn't signed by a company. Click **More info**, then **Run anyway**. The app doesn't need administrator rights
and only writes to the game folder.

### The Install tab

The app finds the game through Steam on its own. If it can't (for example the game is on a drive Steam
doesn't list), click **Browse...** and pick the game's folder. In Steam: right-click Ancient Dungeon VR >
**Manage** > **Browse local files** opens it. It's the folder with `Ancient_Dungeon.exe` in it.

The **What's installed** box shows:

| Line | What it tells you |
|---|---|
| Game | Whether the game folder was found. |
| MelonLoader | Not installed, or which version you have. This mod is built and tested with **MelonLoader 0.7.5**. |
| Archipelago plugin | Not installed, or which version you have, and whether this app has a newer one. |
| Mode | **Archipelago** (MelonLoader and its mods load) or **Vanilla** (the game runs untouched). See section 9. |
| .NET runtime | Information only. If none is found, MelonLoader downloads its own on the first start. |

Then press **Install** (it says **Update** or **Reinstall** when things are already there).

#### If you don't have MelonLoader

Install downloads **MelonLoader 0.7.5** from MelonLoader's official GitHub page, checks that the file is
exactly the expected one, unpacks it into the game folder, and installs the Archipelago plugin.

**The first start afterwards is slow.** A black console window opens next to the game, and MelonLoader spends
a few minutes preparing the game (it downloads a few tools and generates files). Let it finish; don't close
it. Later starts take a few seconds. In your headset you may see the SteamVR loading screen for a while.

#### If you already have MelonLoader

- **0.7.5 or newer:** Install only adds the plugin. Your other mods stay as they are.
- **0.7.0 to 0.7.4:** Install asks whether to update MelonLoader to 0.7.5. Yes is recommended. No keeps your
  version and only installs the plugin (it will probably work, but it isn't tested).
- **Older than 0.7 (0.6, 0.5...):** the mod can't run on it, so Install asks to update MelonLoader. No stops the
  install.

Updating MelonLoader keeps your other mods, but some older mods may need their own update for a newer
MelonLoader. Check with their authors if one stops working.

If you have other MelonLoader mods, the app reminds you that vanilla mode switches them off too (section 9).

### Other buttons

| Button | Does |
|---|---|
| **Archipelago mode** / **Vanilla mode** | Switches MelonLoader (and all its mods) on or off. Section 9. |
| **Remove the plugin** | Deletes only the Archipelago plugin. Saves, backups, settings and MelonLoader stay. |
| **Open game folder** | Opens the game's folder. |
| **Open MelonLoader log** | Opens `MelonLoader\Latest.log`, the first thing to look at when something goes wrong (section 11). |

The game must be closed for Install, Remove and the mode buttons; the app tells you if it isn't.

## 5. Installing by hand

Use this if you'd rather not run the setup app.

### If you don't have MelonLoader

1. Download `MelonLoader.x64.zip` from the
   [MelonLoader 0.7.5 release page](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.5).
2. Open the game folder (Steam: right-click the game > **Manage** > **Browse local files**).
3. Unzip `MelonLoader.x64.zip` into the game folder, so that `winhttp.dll` and the `MelonLoader` folder sit
   next to `Ancient_Dungeon.exe`.
4. Start the game once and let MelonLoader finish its first start (a few minutes, see section 4). Close it.
   This creates the `Mods` folder.
5. Download `ADVRArchipelago.dll` from the [latest release](https://github.com/noblesquashy/AncientDungeonVR_Archipelago/releases/latest) (it's also in the zip's
   `Manual install` folder) and copy it into the game's `Mods` folder.

(MelonLoader also has its own installer app on the same page; it does the same thing. Pick version 0.7.5.)

### If you already have MelonLoader

1. Check your version: the first lines of `MelonLoader\Latest.log` in the game folder say, for example,
   `MelonLoader v0.7.5`. You need 0.7 or newer; 0.7.5 is the tested one. To update, unzip the 0.7.5
   `MelonLoader.x64.zip` over your install (step 3 above).
2. Copy `ADVRArchipelago.dll` from the release into the game's `Mods` folder.

To check it worked: start the game, then look in `MelonLoader\Latest.log` for a line like
`[AP] ADVR Archipelago 0.7.1 loaded`.

## 6. Making your YAML

Every Archipelago player gives the host a **YAML file**: your player name plus your settings for your game.

### With the setup app (recommended)

Open the **2. Make my YAML** tab.

1. **Player name:** the name you'll play under, up to 16 characters. You type it again in the game to
   connect, so pick something simple. It must be different from everyone else's name in the multiworld.
2. **Starting point:** Default, or one of the presets below. Changing any setting turns it into Custom.
3. Go through the settings. Each one is explained right under it.
4. The right side shows exactly what will be saved. Press **Save my YAML...** (it suggests your Desktop).
5. Send the file to the host.

### The settings

| Setting | Default | What it does |
|---|---|---|
| Easy Quests | on | The Easy quests on the Acolyte's quest board become checks (about 40). |
| Difficult Quests | off | The Difficult quests become checks too (about 25). Some are long grinds (1000 pots, 500 relics). |
| Allow Progression in Rare Checks | off | Off: luck-based checks (first find of a relic, crystals, aberrant and special enemies, rare points of interest) only hold filler and relic unlocks, so nothing important is stuck behind luck. On: a longer, swingier seed. |
| Heart Containers | 5 | You start every run with one heart. Each Heart Container item adds a heart to every run. |
| Insight Injections | 5 | Extra "10 Insight" items (0 to 10). |
| Coin Donations | 5 | "20 Coin Donation" items (0 to 10), for the Blacksmith's anvil repair and coin augments. |
| Augment Crystal Injections | 0 | Extra "Augment Crystal" items (0 to 10), for the Blacksmith's augment slots. |
| Trap Chance | 0 % | Chance that each filler item becomes a trap: a Damage Trap (half a heart, never lethal) or a Slow Trap (30 seconds). |
| Skip Tutorial Rooms | off | Start a new save's first runs in a normal starting room instead of the tutorial rooms. |
| Starting Coin Donation | none | Coins already in the home base donation glasses at the start: none, 45, or 90 (the anvil repair, so the anvil can be fixed before the first run). |
| Death Link | off | When you die, everyone else with Death Link dies too, and the other way round. |
| Death Link: Give Up Counts | on | With Death Link on, giving up a run (End Run) counts as a death. Closing the game never does. |

**Presets:** **Short** (Easy quests only, no traps), **Everything** (all quests, rare checks can hold
progression, 15 % traps), **Hard** (everything, only 2 Heart Containers, 30 % traps).

### By hand

Download `Ancient-Dungeon-VR-default.yaml` from the release, open it in Notepad, set `name:` to your player
name and change the settings you want (`true`/`false` for on/off, a number for the others, and `none`, `45` or
`90` for Starting Coin Donation; the table above lists them). Then rename the file to your name, for example
`Alex.yaml`. A number outside its range is set to the nearest allowed value, a decimal is rounded, and anything
that isn't a number falls back to the default, so a typo never stops the seed from generating (the generator
prints a warning line for each one it fixed).

## 7. Joining a game

The host generates the seed, starts a room and gives you its **address** and **port** (for example
`archipelago.gg` and `38281`; archipelago.gg shows them together as `archipelago.gg:38281`) and, if they set
one, a **password**.

### The first time

1. Make sure the setup app shows **Mode: Archipelago**. Start the game from Steam.
2. In the main menu, open the save slots and pick an **empty save slot**. Press **Start**.
3. The game asks **"Is Save Slot N an Archipelago save slot?"**. Choose **Yes, Archipelago**.
4. A window with an on-screen keyboard opens. Press a field, then type:
   - **Server:** the room address. It starts filled in with `archipelago.gg`, so for an archipelago.gg room
     leave it as it is.
   - **Port:** the number after the colon, for example `38281`. (Typing `archipelago.gg:38281` in Server and
     leaving Port empty works too.)
   - **Slot name:** your player name, exactly as in your YAML.
   - **Password:** only if the host gave you one.
5. Press **Connect**. Once connected, the save starts and you see **"This save now belongs to this Archipelago
   seed."**

That save slot now belongs to this seed. Your other save slots aren't touched.

### Coming back later

Pick the same save slot and press **Start** or **Continue**. The connect window opens again, filled in with
what you used last. If the room's port changed (archipelago.gg rooms get a new port when they restart), just
type the new port: the save is tied to the seed and your player name, not to the address.

If you choose **No** at the question, that save plays as normal vanilla Ancient Dungeon VR.

### Lost connection

If the connection drops while you play, a message says so and the mod keeps reconnecting. Everything you
find meanwhile is kept and sent once the connection is back.

### Playing on a second PC, or after losing a save

Connect a new, empty save slot to the same room with the same player name. The mod fills the new save in from
the seed: talks you've had, quests (waiting to be claimed on the board), the insight board, the anvil repair,
bestiary entries, relics, weapon parts, augment slots and so on. A message says what was restored.

## 8. What changes in the dungeon

Each run is still a random dungeon, as in the normal game. What's shuffled is your progress.

### Checks: what you do

A **check** is something you do that sends an item to someone (maybe yourself):

- reaching each floor and connector, and beating each floor's boss;
- the first find of each relic;
- quests on the Acolyte's board (depending on your YAML);
- the first kill of each creature (bestiary entries), the first visit to each point of interest;
- talks with the Acolyte and the Blacksmith;
- picking up augment crystals and weapon parts, buying augment slots and coin augments;
- buying upgrades on the Acolyte's insight board.

### Items: what you receive

- **Floors and connectors are locked.** You start with only the Overgrown Gatehouse. A locked way down is
  sealed, and a message says which item opens it (for example "Infested Dungeon Floor").
- **Relics are locked.** A relic you haven't checked yet shows as the **Archipelago logo**. Grab it to send its
  check (in a shop, buy it first at its normal price). Then it shows as itself: if its item has arrived, grab it
  again to take it; if not, it stays a see-through ghost. A logo's name says whose item it holds ("Bob's item").
  When the shopkeeper makes everything free, each logo relic is still checked one grab at a time.
- **Food is locked** until its item arrives (see-through, can't be eaten).
- **Hearts:** every run starts with **one heart**. Each Heart Container item adds a heart to every run.
- **Weapons:** the Crossbow & Dagger, Tome & Wand and Flail & Bomb become usable (at the anvil and in a run)
  once all their part items have arrived (3, 4 and 6 parts).
- **Insight comes only from items.** Killing a new creature or finding a point of interest sends a check but
  pays no insight. Receiving its "Bestiary Entry" or "POI Entry" item pays four times the game's amount; "10
  Insight" items pay 10.
- **Insight upgrades:** buying one on the board costs its normal price and sends a check. Its effect only starts
  once its "Insight Upgrade" item arrives. Several upgrades switch things on: points of interest, secret rooms,
  orbs, sacrifice statues, more foods, golden slimes, golden pots, slot machines. The board shows whose item each
  purchase sends.
- **Augment crystals** come from "Augment Crystal" items. **Coin donations** add 20 coins to the home base
  donation glasses (for the anvil repair and coin augments).
- **One-time items:** coins, heals and traps are applied during your next run.

Some rooms always have a choose-one pedestal (two relics, take one), even without the Dilemmatic Pedestals
upgrade. That's the normal game.

### Messages

- Each check gives **one** message: "Found Heart Container (Quest: Good Luck!)" for your own item, or "Alex sent
  Hookshot to Sam (Relic: Bone Dice)" for someone else's.
- Items from other players: "Received Heart Container from Sam".
- Ordinary messages float a little **above** your view, one at a time.
- Important messages show **straight ahead** and go first: connection problems, things that are locked or
  refused, traps, Death Link and the goal.

### The goal

Defeat **The Beast** in The Cradle, at the bottom of the dungeon.

### Not part of Archipelago

The **Arena** (Horde mode) and **Soul Delves** play as normal and never send checks or receive items. Soul
Delves are blocked in Archipelago saves. Gold keys, beast-blood augments and anything that needs The Beast
beaten first aren't part of this version. Co-op inside Ancient Dungeon VR isn't supported yet.

### Known quirk

The run-end screen after a death or giving up counts insight the normal way. That number isn't what you get:
your real insight (shown at the board and in the save slot menu) comes only from items.

## 9. Vanilla mode and Archipelago mode

MelonLoader starts because the game loads one file from its folder (`winhttp.dll`). The setup app's mode
buttons rename that file, so nothing is ever deleted:

- **Archipelago mode:** MelonLoader and every MelonLoader mod load with the game.
- **Vanilla mode:** the game starts completely untouched. MelonLoader and **all** its mods are off.

You can also stay in Archipelago mode and play normal saves: the mod only acts on save slots joined to a seed
and leaves every other save alone. Vanilla mode is for when you want the game exactly as it ships.

If you have other MelonLoader mods and want them on while the Archipelago mod is off, use **Remove the plugin**
(or set `Enabled = false` under `[ADVRArchipelago]` in `UserData\MelonPreferences.cfg`).

## 10. Your saves and backups

- The mod **never deletes** anything. It only acts on save slots you joined to a seed.
- It makes a **full backup** of a save slot when the slot is joined to a seed, the first time each session an
  Archipelago save loads, before it fills in a save from the seed, and **before the game deletes a slot** (any
  slot, vanilla ones included).
- Backups are in the game folder, in `UserData\ADVRArchipelago\save_backups`. Each folder there is one slot at
  one moment, named with the date and time.
- To restore one: close the game and copy the backup's files back into
  `%USERPROFILE%\AppData\LocalLow\Erthu\Ancient_Dungeon\Slot_N`. The folder numbers start at 0: the menu's slot
  1 is `Slot_0`, slot 2 is `Slot_1`, slot 3 is `Slot_2`.
- Your seed's own record (items received, checks sent) is in `UserData\ADVRArchipelago\seeds`.

## 11. Troubleshooting

**Windows blocks the setup app** ("Windows protected your PC"): click More info > Run anyway. If your antivirus
quarantines it, allow it or install by hand (section 5).

**The game takes ages to start, with a black window:** that's MelonLoader's first start. Wait for it.

**The game starts, but there's no Archipelago question for a new save:**
- Check the setup app says **Mode: Archipelago** and the plugin is installed.
- Open the MelonLoader log (setup app button, or `MelonLoader\Latest.log`). Look for `[AP] ADVR Archipelago ...
  loaded`. If it isn't there, reinstall with the setup app.
- The question only comes for an **empty** save slot. A save that already has normal progress plays as normal.

**"Unable to reach the server":** check the address and port, and that the room is running. archipelago.gg
rooms go to sleep after a while without players; opening the room's web page wakes them up (and may give a new
port).

**Connection refused (wrong slot or password):** the player name must match your YAML exactly (capital
letters count). Ask the host for the password.

**"Warning: seed made with apworld X, plugin expects Y":** the seed was generated with a different version of
the Ancient Dungeon VR world than your mod expects. Ask the host which release they used and install the same
one.

**After a game update:** MelonLoader regenerates its files on the next start (slow once, like the first
start). If the mod stops working after an update, check for a new release.

**Something else:** open `MelonLoader\Latest.log` (the mod's lines start with `[AP]`) and send it to whoever
gave you the mod, with a short description of what happened.

## 12. Updating and uninstalling

**Updating:** download the new release and run its setup app. Install says **Update** when the plugin is older.
Your saves and seeds carry over.

**Removing the mod:** setup app > **Remove the plugin**. Your saves stay; Archipelago saves just stop
connecting.

**Removing MelonLoader too:** with the game closed, delete `winhttp.dll` (or `winhttp.dll.off`) and the
`MelonLoader` folder from the game folder. The `Mods`, `Plugins`, `UserData` and `UserLibs` folders can go
too; `UserData\ADVRArchipelago` holds the save backups, so keep a copy if you want them. Steam's "Verify
integrity of game files" doesn't remove MelonLoader.

## 13. For the host

You generate the seed and run the room as for any Archipelago game with a custom world:

1. Use **Archipelago 0.6.7 or newer**.
2. Install the world: download `ancient_dungeon_vr.apworld` from the [latest release](https://github.com/noblesquashy/AncientDungeonVR_Archipelago/releases/latest) and double-click it (the Archipelago Launcher installs
   it), or copy it into your Archipelago install's `custom_worlds` folder.
3. Put every player's YAML into the `Players` folder (`Ancient-Dungeon-VR-default.yaml` from the release works
   as is, as "Player1", "Player2"...; once the world is installed, the Launcher's options tools know the game too).
4. Generate. Host the room yourself or upload the result to archipelago.gg (Upload a game file > Create New
   Room); a custom world doesn't stop archipelago.gg from hosting it.
5. Give the Ancient Dungeon VR players the room address and password.

Use the apworld from the same release as the players' setup app, so the world and the mod match.

## 14. Credits

- [Archipelago](https://archipelago.gg), the multiworld randomizer framework.
- The Archipelago logo used in the game: **Archipelago logo © 2022 Krista Corkos and Christopher Wilson**,
  licensed under [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/). No commercial use.
- [MelonLoader](https://github.com/LavaGang/MelonLoader) by LavaGang (Apache License 2.0). It isn't included in
  this release: the setup app downloads the official release and checks it.
- Ancient Dungeon VR by Erthu. This is an unofficial fan mod, not made or supported by the game's developer.

## 15. For developers

How the mod is built and tested: [DEVELOPMENT.md](DEVELOPMENT.md).
