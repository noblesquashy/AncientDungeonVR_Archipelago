from dataclasses import dataclass

from Options import DeathLink, OptionGroup, PerGameCommonOptions, Range, Toggle


class EasyQuests(Toggle):
    """
    Adds the Easy quests from the Acolyte's quest board as checks (about 40 of them).
    Completing a quest sends its check; the quest's vanilla reward still unlocks as normal.
    """

    display_name = "Easy Quests"
    default = 1


class DifficultQuests(Toggle):
    """
    Adds the Difficult quests as checks (about 25). Several are long grinds, such as destroying
    one thousand pots or collecting 500 relics in total. Food unlocks become required items when this is on.
    """

    display_name = "Difficult Quests"
    default = 0


class HeartContainers(Range):
    """
    You start every run with a single heart. This many permanent Heart Containers are shuffled into
    the item pool; each one adds a heart to every run from then on.
    Deeper floors expect some of them in logic: one for the fourth floor and two for The Cradle
    (never more than this setting).
    """

    display_name = "Heart Containers"
    range_start = 0
    range_end = 5
    default = 5


class RareCheckProgression(Toggle):
    """
    Some checks depend on luck: the first find of each relic, augment crystals, aberrant and special enemies,
    and points of interest that don't always spawn. When this is off, those checks only hold filler and relic
    unlocks, so nothing you need is ever stuck behind a lucky find. Turn it on for a longer, swingier seed.
    """

    display_name = "Allow Progression in Rare Checks"
    default = 0


class InsightInjections(Range):
    """
    How many "10 Insight" filler items are shuffled in (0 for none). Insight is only ever paid by items: every
    Bestiary Entry and POI Entry pays four times the game's amount, which already covers the whole insight
    board; these are extra.
    """

    display_name = "Insight Injections"
    range_start = 0
    range_end = 10
    default = 5


class CoinDonations(Range):
    """
    How many "20 Coin Donation" filler items are shuffled in (0 for none). Each adds 20 coins to the home base
    donation glasses, which pay for the Blacksmith's anvil repair (90 coins) and the coin augments.
    """

    display_name = "Coin Donations"
    range_start = 0
    range_end = 10
    default = 5


class AugmentCrystalInjections(Range):
    """
    How many extra "Augment Crystal" items are shuffled in (0 for none), on top of one for each crystal check.
    Crystals buy the Blacksmith's augment slots.
    """

    display_name = "Augment Crystal Injections"
    range_start = 0
    range_end = 10
    default = 0


class SkipTutorialRooms(Toggle):
    """
    A new save's first runs start in the game's tutorial rooms, which are always the same. Turn this on to start
    those runs in a normal starting room instead.
    """

    display_name = "Skip Tutorial Rooms"
    default = 0


class TrapChance(Range):
    """
    Percentage chance that each filler item (coins or a heal) is replaced by a trap instead:
    a Damage Trap (loses half a heart, never lethal) or a Slow Trap (slower movement for 30 seconds).
    """

    display_name = "Trap Chance"
    range_start = 0
    range_end = 100
    default = 0


class DeathLinkGiveUp(Toggle):
    """
    With Death Link on: giving up a run (End Run in the inventory) counts as a death and is sent to everyone
    with Death Link. Turn this off to give up without killing anyone. Closing the game during a run never
    sends a death.
    """

    display_name = "Death Link: Give Up Counts"
    default = 1


@dataclass
class AncientDungeonVROptions(PerGameCommonOptions):
    easy_quests: EasyQuests
    difficult_quests: DifficultQuests
    heart_containers: HeartContainers
    rare_check_progression: RareCheckProgression
    insight_injections: InsightInjections
    coin_donations: CoinDonations
    augment_crystal_injections: AugmentCrystalInjections
    trap_chance: TrapChance
    death_link: DeathLink
    death_link_give_up: DeathLinkGiveUp
    skip_tutorial_rooms: SkipTutorialRooms


option_groups = [
    OptionGroup("Checks", [EasyQuests, DifficultQuests, RareCheckProgression]),
    OptionGroup("Items", [HeartContainers, InsightInjections, CoinDonations, AugmentCrystalInjections, TrapChance]),
    OptionGroup("Game", [SkipTutorialRooms]),
    OptionGroup("Multiplayer", [DeathLink, DeathLinkGiveUp]),
]

option_presets = {
    "Short": {
        "easy_quests": True,
        "difficult_quests": False,
        "heart_containers": 5,
        "rare_check_progression": False,
        "trap_chance": 0,
    },
    "Everything": {
        "easy_quests": True,
        "difficult_quests": True,
        "heart_containers": 5,
        "rare_check_progression": True,
        "trap_chance": 15,
    },
    "Hard": {
        "easy_quests": True,
        "difficult_quests": True,
        "heart_containers": 2,
        "rare_check_progression": True,
        "trap_chance": 30,
    },
}
