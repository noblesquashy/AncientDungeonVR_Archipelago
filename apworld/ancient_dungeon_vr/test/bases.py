from test.bases import WorldTestBase

from ..world import AncientDungeonVRWorld


class AncientDungeonVRTestBase(WorldTestBase):
    game = "Ancient Dungeon VR"
    world: AncientDungeonVRWorld
