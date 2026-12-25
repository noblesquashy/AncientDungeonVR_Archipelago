using System.Collections.Generic;
using Il2Cpp;

namespace ADVRArchipelago
{
    public enum FloorKind { Main, Alternative, Connector }

    public sealed class FloorInfo
    {
        public int Index;            // stable index used in AP ids, never reorder
        public DUNGEON_FLOOR Floor;
        public string Label;
        public FloorKind Kind;
        public int Tier;
        public bool HasBoss;
    }

    /// <summary>
    /// The run's floors, mirrored from gamedata/world/world_graph.json (ea0.1.11.2).
    /// Kept as a fixed table because AP location/item ids are derived from Index.
    /// </summary>
    public static class Floors
    {
        public static readonly DUNGEON_FLOOR StartFloor = DUNGEON_FLOOR.OVERGROWN_GATEHOUSE;

        public static readonly List<FloorInfo> All = new()
        {
            F(0, DUNGEON_FLOOR.OVERGROWN_GATEHOUSE, "Overgrown Gatehouse", FloorKind.Main, 1, true),
            F(1, DUNGEON_FLOOR.ENTANGLED_THICKET, "Entangled Thicket", FloorKind.Connector, 1, false),
            F(2, DUNGEON_FLOOR.MAGGOT_CAVES, "Maggot Caves", FloorKind.Connector, 1, false),
            F(3, DUNGEON_FLOOR.SUNKEN_COURTYARD, "Sunken Courtyard", FloorKind.Alternative, 2, true),
            F(4, DUNGEON_FLOOR.INFESTED_DUNGEON, "Infested Dungeon", FloorKind.Main, 2, true),
            F(5, DUNGEON_FLOOR.NOXIOUS_SEWERS, "Noxious Sewers", FloorKind.Alternative, 2, true),
            F(6, DUNGEON_FLOOR.FORGOTTEN_LIBRARY, "Forgotten Library", FloorKind.Main, 3, true),
            F(7, DUNGEON_FLOOR.SCORCHED_ARCHIVES, "Scorched Archives", FloorKind.Connector, 3, false),
            F(8, DUNGEON_FLOOR.WHISPERING_ROOMS, "Whispering Rooms", FloorKind.Alternative, 3, true),
            F(9, DUNGEON_FLOOR.GLOAMING_MINES, "Gloaming Mines", FloorKind.Main, 4, true),
            F(10, DUNGEON_FLOOR.LUMINOUS_DEPTHS, "Luminous Depths", FloorKind.Alternative, 4, true),
            F(11, DUNGEON_FLOOR.THE_CRADLE, "The Cradle", FloorKind.Main, 5, true),
        };

        private static readonly Dictionary<DUNGEON_FLOOR, FloorInfo> ByFloor = new();

        static Floors()
        {
            foreach (var f in All) ByFloor[f.Floor] = f;
        }

        private static FloorInfo F(int i, DUNGEON_FLOOR floor, string label, FloorKind kind, int tier, bool boss)
            => new() { Index = i, Floor = floor, Label = label, Kind = kind, Tier = tier, HasBoss = boss };

        public static FloorInfo Get(DUNGEON_FLOOR floor) => ByFloor.TryGetValue(floor, out var f) ? f : null;

        public static string Label(DUNGEON_FLOOR floor) => Get(floor)?.Label ?? floor.ToString();
    }
}
