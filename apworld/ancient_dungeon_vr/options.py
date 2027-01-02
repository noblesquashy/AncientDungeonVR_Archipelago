import logging
import math
import typing
from dataclasses import dataclass
from fractions import Fraction

from Options import Choice, DeathLink, OptionGroup, PerGameCommonOptions, Range, Toggle


def _number(data: typing.Any) -> float | None:
    """A YAML value read as a number ("2", 2.5, "2.5", "5/2", "-1"), or None if it isn't one."""
    if isinstance(data, bool):
        return None
    if isinstance(data, (int, float)):
        return None if isinstance(data, float) and math.isnan(data) else float(data)
    if isinstance(data, str):
        text = data.strip()
        try:
            return float(Fraction(text))  # "5", "2.5", "5/2", "-1"
        except (ValueError, ZeroDivisionError):
            try:
                number = float(text)  # "inf", "1e3"
                return None if math.isnan(number) else number
            except ValueError:
                return None
    return None


def _warn(cls: type, data: typing.Any, used: typing.Any, why: str) -> None:
    logging.warning(f"Ancient Dungeon VR: {getattr(cls, 'display_name', cls.__name__)}: {data!r} {why}; using {used}.")


class SafeRange(Range):
    """
    A number option that never stops generation over a bad value (user, 2027-01-01): below the minimum becomes the
    minimum, above the maximum becomes the maximum, decimals and fractions are rounded to the nearest whole number,
    and anything that isn't a number becomes the default. Archipelago's own words still work (random,
    random-low/middle/high, random-range-X-Y, low, high, default); a random-range outside the range is clamped.
    """

    @classmethod
    def from_any(cls, data: typing.Any) -> Range:
        if isinstance(data, bool):
            data = str(data).lower()  # YAML true/false: Archipelago's meaning (default / 0), or the default
        if isinstance(data, str) and data.strip().lower().startswith("random-range-"):
            parts = data.strip().lower().split("-")
            low, high = _number(parts[-2]) if len(parts) >= 4 else None, _number(parts[-1])
            if low is None or high is None:
                _warn(cls, data, cls.default, "isn't a valid random-range")
                return cls(cls.default)
            low, high = sorted((cls._fit(low), cls._fit(high)))
            kind = parts[2] if len(parts) == 5 and parts[2] in ("low", "middle", "high") else None
            return super().from_text(f"random-range-{kind + '-' if kind else ''}{low}-{high}")
        if isinstance(data, str) and _number(data) is None:
            try:
                return super().from_text(data.strip().lower())  # random, low, high, default, true, false
            except Exception:
                _warn(cls, data, cls.default, "isn't a number")
                return cls(cls.default)
        number = _number(data)
        if number is None:
            _warn(cls, data, cls.default, "isn't a number")
            return cls(cls.default)
        value = cls._fit(number)
        if value != number:
            _warn(cls, data, value, f"isn't a whole number from {cls.range_start} to {cls.range_end}")
        return cls(value)

    @classmethod
    def from_text(cls, text: str) -> Range:
        return cls.from_any(text)

    @classmethod
    def _fit(cls, number: float) -> int:
        if number <= cls.range_start:
            return cls.range_start
        if number >= cls.range_end:
            return cls.range_end
        return int(math.floor(number + 0.5))


class SafeChoice(Choice):
    """
    A choice whose choices are amounts (their names are the numbers): the same rules as SafeRange. Below the smallest
    becomes the smallest, above the largest becomes the largest, and anything else that isn't one of the choices
    becomes the default.
    """

    @classmethod
    def from_any(cls, data: typing.Any) -> Choice:
        text = str(data).strip().lower()
        if text == "default":
            return cls(cls.default)
        if text in cls.options or text == "random":
            return super().from_text(text)
        number = _number(data)
        values = sorted(cls.options.values())
        if number is not None and number in values:
            return cls(int(number))
        used = cls.default
        if number is not None and number < values[0]:
            used = values[0]
        elif number is not None and number > values[-1]:
            used = values[-1]
        _warn(cls, data, cls.get_option_name(used), f"isn't one of {', '.join(cls.options)}")
        return cls(used)

    @classmethod
    def from_text(cls, text: str) -> Choice:
        return cls.from_any(text)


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


class HeartContainers(SafeRange):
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


class InsightInjections(SafeRange):
    """
    How many "10 Insight" filler items are shuffled in (0 for none). Insight is only ever paid by items: every
    Bestiary Entry and POI Entry pays four times the game's amount, which already covers the whole insight
    board; these are extra.
    """

    display_name = "Insight Injections"
    range_start = 0
    range_end = 10
    default = 5


class CoinDonations(SafeRange):
    """
    How many "20 Coin Donation" filler items are shuffled in (0 for none). Each adds 20 coins to the home base
    donation glasses, which pay for the Blacksmith's anvil repair (90 coins) and the coin augments.
    """

    display_name = "Coin Donations"
    range_start = 0
    range_end = 10
    default = 5


class AugmentCrystalInjections(SafeRange):
    """
    How many extra "Augment Crystal" items are shuffled in (0 for none), on top of one for each crystal check.
    Crystals buy the Blacksmith's augment slots.
    """

    display_name = "Augment Crystal Injections"
    range_start = 0
    range_end = 10
    default = 0


class StartingCoinDonation(SafeChoice):
    """
    Coins already in the home base donation glasses when the save starts. 90 is the Blacksmith's anvil repair, so
    with 90 the anvil can be repaired before the first run; 45 is half of it.
    """

    display_name = "Starting Coin Donation"
    option_none = 0
    option_45 = 45
    option_90 = 90
    default = 0


class SkipTutorialRooms(Toggle):
    """
    A new save's first runs start in the game's tutorial rooms, which are always the same. Turn this on to start
    those runs in a normal starting room instead.
    """

    display_name = "Skip Tutorial Rooms"
    default = 0


class TrapChance(SafeRange):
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
    starting_coin_donation: StartingCoinDonation


option_groups = [
    OptionGroup("Checks", [EasyQuests, DifficultQuests, RareCheckProgression]),
    OptionGroup("Items", [HeartContainers, InsightInjections, CoinDonations, AugmentCrystalInjections, TrapChance]),
    OptionGroup("Game", [SkipTutorialRooms, StartingCoinDonation]),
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
