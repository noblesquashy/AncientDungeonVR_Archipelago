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
    Deeper floors expect some of them in logic: one for the third floor, two for the fourth, three for The Cradle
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


class TrapChance(Range):
    """
    Percentage chance that each filler item (coins or a heal) is replaced by a trap instead:
    a Damage Trap (loses half a heart, never lethal) or a Slow Trap (slower movement for a short while).
    """

    display_name = "Trap Chance"
    range_start = 0
    range_end = 100
    default = 0


@dataclass
class AncientDungeonVROptions(PerGameCommonOptions):
    easy_quests: EasyQuests
    difficult_quests: DifficultQuests
    heart_containers: HeartContainers
    rare_check_progression: RareCheckProgression
    trap_chance: TrapChance
    death_link: DeathLink


option_groups = [
    OptionGroup("Checks", [EasyQuests, DifficultQuests, RareCheckProgression]),
    OptionGroup("Items", [HeartContainers, TrapChance]),
    OptionGroup("Multiplayer", [DeathLink]),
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
