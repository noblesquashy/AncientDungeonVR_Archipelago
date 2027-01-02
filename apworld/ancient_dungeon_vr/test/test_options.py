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


class TestStartingCoinDonation(AncientDungeonVRTestBase):
    options = {"starting_coin_donation": 90}

    def test_in_slot_data(self) -> None:
        self.assertEqual(self.world.fill_slot_data()["starting_coin_donation"], 90)


class TestSafeNumbers(AncientDungeonVRTestBase):
    """A bad number in a YAML never stops generation (user, 2027-01-01)."""

    def test_range_values(self) -> None:
        from ..options import HeartContainers, TrapChance
        cases = {
            -3: 0, "-1": 0, 99: 5, "12": 5, 2.4: 2, "2.5": 3, "7/2": 4, "1/3": 0, 3: 3, "3": 3,
            "lots": 5, "": 5, None: 5, "1/0": 5, "nan": 5, "inf": 5, "default": 5, "high": 5, "low": 0,
            True: 5, False: 0, "random-range--5-99": None, "random-range-2-3": None,
        }
        for data, expected in cases.items():
            with self.subTest(data=data):
                value = HeartContainers.from_any(data).value
                if expected is None:
                    self.assertTrue(0 <= value <= 5)
                else:
                    self.assertEqual(value, expected)
        self.assertEqual(TrapChance.from_any(150).value, 100)
        self.assertTrue(0 <= TrapChance.from_any("random").value <= 100)

    def test_choice_values(self) -> None:
        from ..options import StartingCoinDonation
        cases = {"none": 0, "45": 45, 45: 45, "90": 90, 90.0: 90, -5: 0, 500: 90, 60: 0, "half": 0, "default": 0}
        for data, expected in cases.items():
            with self.subTest(data=data):
                self.assertEqual(StartingCoinDonation.from_any(data).value, expected)
        self.assertIn(StartingCoinDonation.from_any("random").value, (0, 45, 90))


class TestBadYamlNumbers(AncientDungeonVRTestBase):
    options = {"heart_containers": -2, "trap_chance": "12.7", "coin_donations": "many", "starting_coin_donation": 1000}

    def test_generates_with_fixed_values(self) -> None:
        data = self.world.fill_slot_data()
        self.assertEqual((data["heart_containers"], data["trap_chance"], data["coin_donations"],
                          data["starting_coin_donation"]), (0, 13, 5, 90))
