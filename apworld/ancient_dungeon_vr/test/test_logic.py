from .bases import AncientDungeonVRTestBase


class TestFloorLogic(AncientDungeonVRTestBase):
    options = {"heart_containers": 5}

    def test_start(self) -> None:
        self.assertTrue(self.can_reach_region("Overgrown Gatehouse"))
        self.assertTrue(self.can_reach_location("Overgrown Gatehouse Boss"))
        self.assertFalse(self.can_reach_region("Entangled Thicket"))

    def test_connector_then_floor(self) -> None:
        self.collect_by_name("Sunken Courtyard Floor")
        self.assertFalse(self.can_reach_region("Sunken Courtyard"))
        self.collect_by_name("Entangled Thicket Connector")
        self.assertTrue(self.can_reach_region("Sunken Courtyard"))

    def test_hearts_gate_deep_floors(self) -> None:
        # 2 hearts for the fourth floor, 3 for The Cradle (user, 2026-12-27); the third floor needs none
        self.collect_by_name(["Infested Dungeon Floor", "Forgotten Library Floor", "Gloaming Mines Floor",
                              "The Cradle Floor"])
        self.assertTrue(self.can_reach_region("Forgotten Library"))
        self.assertFalse(self.can_reach_region("Gloaming Mines"))
        hearts = self.get_items_by_name("Heart Container")
        self.collect(hearts[0])
        self.assertTrue(self.can_reach_region("Gloaming Mines"))
        self.assertFalse(self.can_reach_region("The Cradle"))
        self.collect(hearts[1])
        self.assertTrue(self.can_reach_region("The Cradle"))

    def test_scorched_archives_route(self) -> None:
        self.collect_by_name(["Infested Dungeon Floor", "Forgotten Library Floor", "Luminous Depths Floor"])
        self.collect(self.get_items_by_name("Heart Container")[:2])
        self.assertFalse(self.can_reach_region("Luminous Depths"))
        self.collect_by_name("Scorched Archives Connector")
        self.assertTrue(self.can_reach_region("Luminous Depths"))

    def test_floor_checks_need_the_whole_route(self) -> None:
        """A floor's bestiary, POI, crystal and boss checks open only with every unlock on some route there."""
        library = [loc.name for loc in self.multiworld.get_region("Forgotten Library", self.player).locations]
        self.assertTrue(any(n.startswith("Bestiary: ") for n in library))
        self.assertTrue(any(n.startswith("POI: ") for n in library))

        def reachable() -> list[str]:
            return [n for n in library if self.can_reach_location(n)]

        self.collect_by_name(["Forgotten Library Floor", "Insight Upgrade: A Point of Interest"])
        self.collect(self.get_item_by_name("Heart Container"))
        self.assertEqual(reachable(), [], "the floor item alone (no way down to it)")
        self.collect_by_name("Sunken Courtyard Floor")
        self.assertEqual(reachable(), [], "Sunken Courtyard needs its connector too")
        self.collect_by_name("Entangled Thicket Connector")
        self.assertEqual(reachable(), library, "Thicket -> Courtyard -> Library")

    def test_every_floor_check_follows_its_floor(self) -> None:
        for region in self.multiworld.get_regions(self.player):
            if region.name in ("Home Base", "Overgrown Gatehouse", "Menu"):
                continue
            for loc in region.locations:
                with self.subTest(loc.name):
                    self.assertFalse(self.can_reach_location(loc.name), "reachable with no items")

    def test_goal_needs_cradle(self) -> None:
        # Leave out the goal event too: collect_all_but also collects pre-placed (event) items.
        self.collect_all_but(["The Cradle Floor", "Victory"])
        self.assertBeatable(False)
        self.collect_by_name("The Cradle Floor")
        self.assertBeatable(True)


class TestWeaponLogic(AncientDungeonVRTestBase):
    options = {"easy_quests": True}

    def test_part_pickups_need_floors_not_items(self) -> None:
        # Parts spawn by pickup counts, not by owning the previous weapon.
        self.assertTrue(self.can_reach_location("Weapon Part: Crossbow & Dagger 3"))
        self.assertFalse(self.can_reach_location("Weapon Part: Tome & Wand 1"))
        self.collect_by_name("Infested Dungeon Floor")
        self.assertTrue(self.can_reach_location("Weapon Part: Tome & Wand 1"))
        self.assertTrue(self.can_reach_location("Quest: A Pact Sundered"))  # Easy; follows A Contract Breached

    def test_using_a_weapon_needs_its_items(self) -> None:
        self.collect_by_name("Infested Dungeon Floor")
        self.assertFalse(self.can_reach_location("Talk: Blacksmith - Crossbow"))
        self.collect_by_name("Crossbow & Dagger Part")
        self.assertTrue(self.can_reach_location("Talk: Blacksmith - Crossbow"))

    def test_slots_need_crystals(self) -> None:
        # Sword and Crossbow slots: 10 crystals buy all 8 of them (12, 2 free)
        crystals = self.get_items_by_name("Augment Crystal")
        self.collect(crystals[:9])
        self.assertFalse(self.can_reach_location("Augment Slot: Sword & Knife 4"))
        self.collect(crystals[9])
        self.assertTrue(self.can_reach_location("Augment Slot: Sword & Knife 4"))
        self.assertTrue(self.can_reach_location("Augment: Sword & Knife - Honed Edge"))
        self.assertFalse(self.can_reach_location("Augment Slot: Crossbow & Dagger 1"))
        self.collect_by_name("Crossbow & Dagger Part")
        self.assertTrue(self.can_reach_location("Augment Slot: Crossbow & Dagger 1"))

    def test_viscous_coating_is_one_check_in_any_shop(self) -> None:
        # One purchase counts in every shop that sells it (third live test), so it is one check and one item.
        names = [loc.name for loc in self.multiworld.get_locations(self.player) if "Viscous Coating" in loc.name]
        self.assertEqual(names, ["Augment: Viscous Coating"])
        self.assertFalse(self.can_reach_location("Augment: Viscous Coating"))
        self.collect(self.get_items_by_name("Augment Crystal")[:10])
        self.assertTrue(self.can_reach_location("Augment: Viscous Coating"))  # through the Sword shop

    def test_every_coin_augment_has_an_unlock_item(self) -> None:
        from ..items import AUGMENT_ITEMS
        mine = [i.name for i in self.multiworld.itempool if i.player == self.player]
        augments = [loc for loc in self.multiworld.get_locations(self.player) if loc.name.startswith("Augment: ")]
        self.assertEqual(len(augments), 7)
        self.assertEqual(len(AUGMENT_ITEMS), 7)
        for name in AUGMENT_ITEMS.values():
            self.assertEqual(mine.count(name), 1, name)

    def test_tome_and_flail_slots_hold_filler(self) -> None:
        from BaseClasses import LocationProgressType
        for loc in self.multiworld.get_locations(self.player):
            if loc.name.startswith(("Augment Slot: ", "Augment: ")):
                filler = "Tome & Wand" in loc.name or "Flail & Bomb" in loc.name
                expected = LocationProgressType.EXCLUDED if filler else LocationProgressType.DEFAULT
                self.assertEqual(loc.progress_type, expected, loc.name)


class TestQuestChains(AncientDungeonVRTestBase):
    options = {"easy_quests": True, "difficult_quests": False, "heart_containers": 5}

    def test_hale_and_hearty_follows_feed_the_friend(self) -> None:
        # Hale and Hearty (Easy) only shows up after Feed the Friend (Difficult): a dragonfruit into a pit.
        self.collect_all_but(["Dragonfruit", "Victory"])
        self.assertFalse(self.can_reach_location("Quest: Hale And Hearty"))
        self.collect_by_name("Dragonfruit")
        self.assertTrue(self.can_reach_location("Quest: Hale And Hearty"))
        self.assertTrue(self.world.create_item("Dragonfruit").advancement)

    def test_deep_cut_needs_tier_3_relics(self) -> None:
        from ..rules import TIER_3_RELICS, TIER_3_RELICS_FOR_UR2OP
        self.collect_all_but([*TIER_3_RELICS, "Victory"])
        self.assertFalse(self.can_reach_location("Quest: Deep Cut"))
        self.collect(self.get_items_by_name(TIER_3_RELICS)[:TIER_3_RELICS_FOR_UR2OP])
        self.assertTrue(self.can_reach_location("Quest: Deep Cut"))

    def test_relic_grinds_hold_filler(self) -> None:
        from BaseClasses import LocationProgressType
        self.assertEqual(self.world.get_location("Quest: Reliquary Carry").progress_type,
                         LocationProgressType.EXCLUDED)

    def test_volatile_heart_needs_the_savant(self) -> None:
        # The Savant (no damage through Whispering Rooms) unlocks it, after The Cultivator and The Gatekeeper
        self.collect_all_but(["Whispering Rooms Floor", "Victory"])
        self.assertFalse(self.can_reach_location("Relic: Volatile Heart"))
        self.collect_by_name("Whispering Rooms Floor")
        self.assertTrue(self.can_reach_location("Relic: Volatile Heart"))

    def test_logic_review_answers(self) -> None:
        # user, 2026-12-27: golden food and a Difficult quest first -> filler; beast-blood quests gone
        from BaseClasses import LocationProgressType
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        for quest in ("Merciless Killer", "Eldritch Mage", "Holy Champion", "Savage Soldier"):
            self.assertNotIn(f"Quest: {quest}", names)
        for name in ("Quest: Untouchable Trek", "Quest: Itsy Bitsy", "Bestiary: Clarence", "Bestiary: Arcane Rift"):
            self.assertEqual(self.world.get_location(name).progress_type, LocationProgressType.EXCLUDED, name)
        for name in ("Quest: Hale And Hearty", "Quest: Surprise! Teeth!", "Quest: Crush Capitalism", "Bestiary: Mimic"):
            self.assertEqual(self.world.get_location(name).progress_type, LocationProgressType.DEFAULT, name)


class TestGrindQuests(AncientDungeonVRTestBase):
    options = {"easy_quests": True, "difficult_quests": True, "heart_containers": 5}

    def test_grinds_wait_for_four_places(self) -> None:
        from ..rules import GRIND_ANYWHERE_QUESTS
        from ..locations import LOCATION_DATA
        names = [n for n, d in LOCATION_DATA.items() if d["category"] == "quest" and d["key"] in GRIND_ANYWHERE_QUESTS]
        self.assertEqual(len(names), len(GRIND_ANYWHERE_QUESTS))
        for n in names:
            self.assertFalse(self.can_reach_location(n), n)
        # what the quests need besides floors: secret rooms, golden slimes
        self.collect_by_name(["Insight Upgrade: Hidden Passages", "Insight Upgrade: Shiney Slimey",
                              "Insight Upgrade: Jackpot Junction"])
        self.collect_by_name(["Entangled Thicket Connector", "Sunken Courtyard Floor"])  # 3 places
        for n in names:
            self.assertFalse(self.can_reach_location(n), n)
        self.collect_by_name("Infested Dungeon Floor")  # 4 places
        for n in names:
            self.assertTrue(self.can_reach_location(n), n)


class TestInsightUpgrades(AncientDungeonVRTestBase):
    options = {"easy_quests": True, "difficult_quests": True, "heart_containers": 5}

    def test_pois_need_a_point_of_interest(self) -> None:
        self.assertFalse(self.can_reach_location("POI: Hidden Cellar"))
        self.collect_by_name("Insight Upgrade: A Point of Interest")
        self.assertTrue(self.can_reach_location("POI: Hidden Cellar"))

    def test_foods_need_their_upgrade(self) -> None:
        self.collect_by_name("Dragonfruit")
        self.assertFalse(self.can_reach_location("Quest: Feed The Friend"))
        self.collect_by_name("Insight Upgrade: Exotic Delicacies")
        self.assertTrue(self.can_reach_location("Quest: Feed The Friend"))

    def test_upgrade_milestones_open_later_quests(self) -> None:
        # Jackpot! only shows on the board once Jackpot Junction is active
        self.assertFalse(self.can_reach_location("Quest: Jackpot!"))
        self.collect_by_name("Insight Upgrade: Jackpot Junction")
        self.assertTrue(self.can_reach_location("Quest: Jackpot!"))

    def test_statue_relics_need_statues_or_secret_rooms(self) -> None:
        self.assertFalse(self.can_reach_location("Relic: Heavy Yoke"))
        self.collect_by_name("Insight Upgrade: Hidden Passages")
        self.assertTrue(self.can_reach_location("Relic: Heavy Yoke"))

    def test_golden_slime_needs_shiney_slimey(self) -> None:
        self.assertFalse(self.can_reach_location("Bestiary: Golden Slime (Special)"))
        self.collect_by_name("Insight Upgrade: Shiney Slimey")
        self.assertTrue(self.can_reach_location("Bestiary: Golden Slime (Special)"))

    def test_board_early_checks_open_deep_checks_filler(self) -> None:
        from BaseClasses import LocationProgressType
        board = [loc for loc in self.multiworld.get_locations(self.player) if loc.name.startswith("Insight Board: ")]
        self.assertEqual(len(board), 24)
        early = {"Insight Board: Hidden Passages", "Insight Board: Devilish Deals", "Insight Board: Exotic Delicacies",
                 "Insight Board: Jackpot Junction", "Insight Board: Orbs Galore"}
        insight = self.world.create_item("Bestiary Entry: Overgrown Slime")
        for loc in board:
            if loc.name in early:
                self.assertEqual(loc.progress_type, LocationProgressType.DEFAULT, loc.name)
            else:
                self.assertEqual(loc.progress_type, LocationProgressType.EXCLUDED, loc.name)
                self.assertFalse(loc.item_rule(insight), loc.name)

    def test_early_board_needs_insight(self) -> None:
        self.assertFalse(self.can_reach_location("Insight Board: Hidden Passages"))
        from ..items import INSIGHT_ITEMS
        from ..locations import EARLY_BOARD_INSIGHT
        counted = [i for i in self.multiworld.itempool
                   if i.player == self.player and i.advancement and i.name in INSIGHT_ITEMS]
        self.assertGreaterEqual(sum(INSIGHT_ITEMS[i.name] for i in counted), EARLY_BOARD_INSIGHT)
        self.collect(counted)
        self.assertTrue(self.can_reach_location("Insight Board: Hidden Passages"))
        self.assertTrue(self.can_reach_location("Insight Board: Devilish Deals"))

    def test_pool_carries_enough_insight(self) -> None:
        # entries pay 4x the game's amount (user, 2026-12-27): together they pay for the whole board
        from ..items import INSIGHT_ITEMS
        from ..locations import LOCATION_DATA
        board = sum(d["price"] for d in LOCATION_DATA.values() if d["category"] == "insight_upgrade")
        mine = [i for i in self.multiworld.itempool if i.player == self.player]
        entries = sum(INSIGHT_ITEMS[i.name] for i in mine if i.name.startswith(("Bestiary Entry: ", "POI Entry: ")))
        self.assertGreaterEqual(entries, board)
        self.assertEqual(INSIGHT_ITEMS["Bestiary Entry: Overgrown Slime"], 4)

    def test_yaml_counts_of_insight_and_coin_donations(self) -> None:
        from ..game_data import LOCATIONS
        mine = [i.name for i in self.multiworld.itempool if i.player == self.player]
        self.assertEqual(mine.count("10 Insight"), self.world.options.insight_injections.value)
        self.assertEqual(mine.count("20 Coin Donation"), self.world.options.coin_donations.value)
        crystal_checks = sum(1 for e in LOCATIONS if e["category"] == "crystal")
        self.assertEqual(mine.count("Augment Crystal"),
                         crystal_checks + self.world.options.augment_crystal_injections.value)
        self.assertNotIn("25 Insight", mine)

    def test_cleared_out_needs_restock_and_four_places(self) -> None:
        # buy 4 items from one shop: the restock upgrade and coins from several floors (user, 2026-12-26)
        self.assertFalse(self.can_reach_location("Quest: Cleared Out"))
        self.collect_by_name(["Entangled Thicket Connector", "Sunken Courtyard Floor", "Maggot Caves Connector"])
        self.assertFalse(self.can_reach_location("Quest: Cleared Out"), "4 places, no restock")
        self.collect_by_name("Insight Upgrade: Business Sense(less)")
        self.assertTrue(self.can_reach_location("Quest: Cleared Out"))
