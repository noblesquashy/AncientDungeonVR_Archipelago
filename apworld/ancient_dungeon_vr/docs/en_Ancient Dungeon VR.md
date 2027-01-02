# Ancient Dungeon VR

## Where is the options page?

The [player options page for this game](../player-options) contains all the options you need to configure and export
a config file. You can also start from the template YAML (`Ancient Dungeon VR.yaml`) or one of its presets.

## What does randomization do to this game?

The dungeon itself is still random every run, as in the normal game. What Archipelago shuffles is your progress:

- **Floors and connectors are locked.** You start with only the Overgrown Gatehouse. Every other floor and connector
  (the Entangled Thicket, the Maggot Caves, the Scorched Archives) opens once its item arrives, for example
  "Infested Dungeon Floor" or "Scorched Archives Connector". A locked way down stays sealed.
- **Relics are locked.** A relic whose check you haven't sent shows as the Archipelago logo, even one you already own.
  Grabbing the logo sends its check (in a shop you buy it first, at its normal price). Then the relic shows as itself:
  if its item (the relic's name) has arrived, grab it again to take it, or leave it; if not, it stays a see-through
  ghost. A logo relic's name only says whose item its check holds ("Bob's item"). All first-pass relics can appear.
- **Food is locked.** Each food (Apple, Potato, Dragonfruit, ...) is see-through and can't be picked up or eaten until
  its item arrives.
- **Hearts.** Every run starts with a single heart. Each "Heart Container" item adds one heart to every run.
- **Weapons.** Picking up a weapon part sends a check. The Crossbow & Dagger, Tome & Wand and Flail & Bomb become usable
  once all their part items have arrived (3, 4 and 6). Until then the run preparation screen shows how many arrived
  and won't select the weapon.
- **Augment crystals.** Picking up a crystal sends a check; your crystal count comes from "Augment Crystal" items.
- **Augment slots.** Buying a slot sends a check. A Tome & Wand or Flail & Bomb slot is refused while buying it would
  leave fewer crystals than the Sword & Knife and Crossbow & Dagger slots you haven't bought yet still cost.
- **Insight comes only from items.** Killing a new creature or finding a POI sends its check but pays no insight.
  Receiving its "Bestiary Entry: X" or "POI Entry: X" item pays four times the insight the game would have given
  (together more than the whole insight board costs), and each "10 Insight" item pays 10. The game-over screen still
  counts insight the vanilla way, but it isn't kept.
- **Coin donations.** Each "20 Coin Donation" item adds 20 coins to the donation glasses at home base, which pay for
  the Blacksmith's anvil repair and the coin augments. They're added when you're next at home base. The Starting
  Coin Donation option puts 45 or 90 coins (the anvil repair) in the glasses from the start.
- **Insight upgrades both ways.** Buying an upgrade on the Acolyte's insight board costs its normal price and sends a
  check. The upgrade itself only takes effect once its "Insight Upgrade: X" item arrives. A fresh save has none, and
  several of them switch things on: POIs (A Point of Interest), secret rooms (Hidden Passages), orbs (Orbs Galore),
  sacrifice statues (Devilish Deals), more foods (Exotic Delicacies, Gourmet Selections), golden slimes, golden pots,
  slot machines and the Heart relics. On the board, an upgrade's name says whose item its check holds ("Bob's item",
  "Your item") and its description names the item. The Blacksmith's coin augments show the same until you buy them.

## What is the goal of Ancient Dungeon VR in Archipelago?

Defeat The Beast at the bottom of the dungeon, in The Cradle.

## Which locations are checks?

- Reaching each floor and connector, and defeating each floor's boss.
- The first find of each relic (148 relics).
- Quests on the Acolyte's quest board: the Easy and Difficult quests are separate options.
- Bestiary entries: the first kill of each creature.
- Points of interest: the first visit to each.
- Talks with the Acolyte and the Blacksmith.
- Augment crystals, weapon parts, augment slots and coin-bought augments.
- The 24 upgrades on the Acolyte's insight board. The next upgrade in a chain opens once you've bought the one before
  it, as in the normal game. The first two purchases (Hidden Passages, then Devilish Deals, Exotic Delicacies, Jackpot
  Junction and Orbs Galore) can hold anything, for any player. Deeper upgrades hold only filler or traps. Until you've
  bought all five early ones, the board won't let you spend the insight they still need on a deeper upgrade. The
  Bestiary and POI entries alone pay more insight than the whole board costs.

Some checks depend on luck (relic finds, crystals, aberrant and special creatures, points of interest that don't always
spawn). By default they only hold filler and relic unlocks, so nothing you need is behind a lucky find; the option
"Allow Progression in Rare Checks" changes that.

Not part of the first version: Soul Delves (blocked in game), Arena (Horde) mode, gold keys, beast-blood augments and
anything that needs The Beast beaten first.

## What items can appear in other players' worlds?

Floor and connector unlocks, relic unlocks, food, Heart Containers, Augment Crystals, weapon parts, insight upgrades,
Bestiary and POI entries (insight), "10 Insight" and "20 Coin Donation" (0 to 10 of each, set in the YAML), plus
filler (10 Coins, a heal) and, if enabled, traps (a Damage Trap that takes half a heart but never kills, and a Slow
Trap that slows you for 30 seconds).

## What does another world's item look like in Ancient Dungeon VR?

Checks are things you do (reach a floor, finish a quest, grab a relic), so other worlds' items have no model of their
own. In the dungeon, a logo relic only says whose item its check holds ("Bob's item"). At home base, the insight board
and the Blacksmith's coin augments say whose item it is and, in their description, which item. A message in your view
says which check you sent; another message names each item you receive.

## Can I play with my normal save?

Archipelago only acts on a save it owns: use an **empty save slot** for each seed. The mod binds that new save to the
seed and leaves every other save untouched and fully vanilla. It never deletes anything: it backs up a save slot
before the game deletes it, and each time an Archipelago save is loaded.

## Can you play multiplayer?

Yes, as a normal Archipelago multiworld. Co-op inside Ancient Dungeon VR is not supported yet: only the player running
the mod sends checks and sees locked items.
