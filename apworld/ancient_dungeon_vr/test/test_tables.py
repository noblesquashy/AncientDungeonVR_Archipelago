import unittest

from ..game_data import ITEMS, LOCATIONS
from ..items import ITEM_NAME_TO_ID
from ..locations import LOCATION_NAME_TO_ID


class TestTables(unittest.TestCase):
    """The JSON tables are shared with the game plugin; ids must stay unique and inside our blocks."""

    def test_unique(self) -> None:
        self.assertEqual(len(LOCATION_NAME_TO_ID), len(LOCATIONS))
        self.assertEqual(len(set(LOCATION_NAME_TO_ID.values())), len(LOCATIONS))
        self.assertEqual(len(ITEM_NAME_TO_ID), len(ITEMS))
        self.assertEqual(len(set(ITEM_NAME_TO_ID.values())), len(ITEMS))

    def test_id_ranges(self) -> None:
        for location_id in LOCATION_NAME_TO_ID.values():
            self.assertTrue(7_770_000 <= location_id < 7_780_000, location_id)
        for item_id in ITEM_NAME_TO_ID.values():
            self.assertTrue(7_780_000 <= item_id < 7_800_000, item_id)

    def test_retired_item_ids_unused(self) -> None:
        # Plugin 0.1-0.3 used these; an old client must never mistake a new item for them.
        for retired in (7_780_001, 7_780_011, 7_780_012, 7_780_013, 7_780_101):
            self.assertNotIn(retired, ITEM_NAME_TO_ID.values())

    def test_items_fit_without_quests(self) -> None:
        placed = sum(e["count"] for e in ITEMS if e["name"] != "Heart Container") + 5
        without_quests = sum(1 for e in LOCATIONS if e["category"] != "quest")
        self.assertLessEqual(placed, without_quests)
