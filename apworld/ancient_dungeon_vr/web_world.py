from BaseClasses import Tutorial
from worlds.AutoWorld import WebWorld

from .options import option_groups, option_presets


class AncientDungeonVRWebWorld(WebWorld):
    game = "Ancient Dungeon VR"
    theme = "stone"

    setup_en = Tutorial(
        "Multiworld Setup Guide",
        "A guide to setting up Ancient Dungeon VR for Archipelago.",
        "English",
        "setup_en.md",
        "setup/en",
        ["ADVR Archipelago group"],
    )
    tutorials = [setup_en]

    option_groups = option_groups
    options_presets = option_presets
