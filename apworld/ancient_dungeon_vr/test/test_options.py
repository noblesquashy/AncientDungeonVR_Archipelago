from .bases import AncientDungeonVRTestBase


class TestDefault(AncientDungeonVRTestBase):
    def test_no_difficult_quests(self) -> None:
        names = {location.name for location in self.multiworld.get_locations(self.player)}
        self.assertIn("Quest: Hammer Time", names)
        self.assertNotIn("Quest: Overstuffed", names)

    def test_rare_checks_excluded(self) -> None:
        from BaseClasses import LocationProgressType
        location = self.world.get_location("Crystal: Overgrown Gatehouse 1")
        self.assertEqual(location.progress_type, LocationProgressType.EXCLUDED)
        self.assertEqual(self.world.get_location("Reach The Cradle").progress_type, LocationProgressType.DEFAULT)

    def test_early_floor(self) -> None:
        early = self.multiworld.early_items[self.player]
        self.assertEqual(len(early), 1)
        self.assertIn(next(iter(early)), {"Entangled Thicket Connector", "Infested Dungeon Floor",
                                          "Maggot Caves Connector"})


class TestEverything(AncientDungeonVRTestBase):
    options = {
        "easy_quests": True,
        "difficult_quests": True,
        "rare_check_progression": True,
        "trap_chance": 50,
    }

    def test_food_is_progression(self) -> None:
        self.assertTrue(self.world.create_item("Dragonfruit").advancement)


class TestNoQuestsNoHearts(AncientDungeonVRTestBase):
    options = {
        "easy_quests": False,
        "difficult_quests": False,
        "heart_containers": 0,
    }

    def test_no_quests(self) -> None:
        names = {location.name for location in self.multiworld.get_locations(self.player)}
        self.assertFalse(any(name.startswith("Quest: ") for name in names))
        self.assertNotIn("Heart Container", {item.name for item in self.multiworld.itempool})


class TestFewHearts(AncientDungeonVRTestBase):
    options = {"heart_containers": 2}

    def test_cradle_needs_only_two(self) -> None:
        self.collect_all_but(["Heart Container"])
        self.assertFalse(self.can_reach_region("The Cradle"))
        self.collect_by_name("Heart Container")
        self.assertTrue(self.can_reach_region("The Cradle"))


class TestCrystalInjections(AncientDungeonVRTestBase):
    options = {"augment_crystal_injections": 10}

    def test_extra_crystals_in_pool(self) -> None:
        from ..game_data import LOCATIONS
        mine = [i.name for i in self.multiworld.itempool if i.player == self.player]
        crystal_checks = sum(1 for e in LOCATIONS if e["category"] == "crystal")
        self.assertEqual(mine.count("Augment Crystal"), crystal_checks + 10)
        self.assertTrue(self.world.fill_slot_data()["augment_crystal_injections"] == 10)


class TestSkipTutorialRooms(AncientDungeonVRTestBase):
    options = {"skip_tutorial_rooms": True}

    def test_in_slot_data(self) -> None:
        self.assertEqual(self.world.fill_slot_data()["skip_tutorial_rooms"], 1)
