using System.Collections.Generic;
using System.Linq;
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
        /// <summary>Floors reached by dropping down (not through a side opening or a gate):
        /// the holes after the boss, or the end of a connector.</summary>
        public DUNGEON_FLOOR[] DropsTo = new DUNGEON_FLOOR[0];
        /// <summary>Floors reached through a side opening or a connector gate.</summary>
        public DUNGEON_FLOOR[] SideTo = new DUNGEON_FLOOR[0];

        /// <summary>AP item that unlocks this floor: "X Connector" or "X Floor". Null for the start floor.</summary>
        public string UnlockItem => Floor == Floors.StartFloor ? null
            : Kind == FloorKind.Connector ? $"{Label} Connector" : $"{Label} Floor";
    }

    /// <summary>
    /// The run's floors, mirrored from gamedata/world/world_graph.json (ea0.1.11.2).
    /// Kept as a fixed table because AP location/item ids are derived from Index.
    ///
    /// How a run flows (user, 2026-12-25, matches world_graph.json): connectors have no boss;
    /// they are extra paths that skip a boss or lead to other bosses. E.g. the Gatehouse has
    /// the Entangled Thicket gate inside it, and the Thicket ends in a drop to the Sunken
    /// Courtyard. After the Gatehouse boss you either drop to the Infested Dungeon or take the
    /// Maggot Caves side opening to the Noxious Sewers.
    /// </summary>
    public static class Floors
    {
        public static readonly DUNGEON_FLOOR StartFloor = DUNGEON_FLOOR.OVERGROWN_GATEHOUSE;

        const DUNGEON_FLOOR OG = DUNGEON_FLOOR.OVERGROWN_GATEHOUSE, ET = DUNGEON_FLOOR.ENTANGLED_THICKET,
            MC = DUNGEON_FLOOR.MAGGOT_CAVES, SC = DUNGEON_FLOOR.SUNKEN_COURTYARD, ID = DUNGEON_FLOOR.INFESTED_DUNGEON,
            NS = DUNGEON_FLOOR.NOXIOUS_SEWERS, FL = DUNGEON_FLOOR.FORGOTTEN_LIBRARY, SA = DUNGEON_FLOOR.SCORCHED_ARCHIVES,
            WR = DUNGEON_FLOOR.WHISPERING_ROOMS, GM = DUNGEON_FLOOR.GLOAMING_MINES, LD = DUNGEON_FLOOR.LUMINOUS_DEPTHS,
            TC = DUNGEON_FLOOR.THE_CRADLE;

        public static readonly List<FloorInfo> All = new()
        {
            F(0, OG, "Overgrown Gatehouse", FloorKind.Main, 1, true, drops: new[] { ID }, side: new[] { ET, MC }),
            F(1, ET, "Entangled Thicket", FloorKind.Connector, 1, false, drops: new[] { SC }),
            F(2, MC, "Maggot Caves", FloorKind.Connector, 1, false, drops: new[] { NS }),
            F(3, SC, "Sunken Courtyard", FloorKind.Alternative, 2, true, drops: new[] { FL, WR }),
            F(4, ID, "Infested Dungeon", FloorKind.Main, 2, true, drops: new[] { FL }),
            F(5, NS, "Noxious Sewers", FloorKind.Alternative, 2, true, drops: new[] { FL, WR }),
            F(6, FL, "Forgotten Library", FloorKind.Main, 3, true, drops: new[] { GM }, side: new[] { SA }),
            F(7, SA, "Scorched Archives", FloorKind.Connector, 3, false, drops: new[] { LD }),
            F(8, WR, "Whispering Rooms", FloorKind.Alternative, 3, true, drops: new[] { GM, LD }),
            F(9, GM, "Gloaming Mines", FloorKind.Main, 4, true, drops: new[] { TC }),
            F(10, LD, "Luminous Depths", FloorKind.Alternative, 4, true, drops: new[] { TC }),
            F(11, TC, "The Cradle", FloorKind.Main, 5, true),
        };

        private static readonly Dictionary<DUNGEON_FLOOR, FloorInfo> ByFloor = new();

        static Floors()
        {
            foreach (var f in All) ByFloor[f.Floor] = f;
        }

        private static FloorInfo F(int i, DUNGEON_FLOOR floor, string label, FloorKind kind, int tier, bool boss,
            DUNGEON_FLOOR[] drops = null, DUNGEON_FLOOR[] side = null)
            => new() { Index = i, Floor = floor, Label = label, Kind = kind, Tier = tier, HasBoss = boss,
                       DropsTo = drops ?? new DUNGEON_FLOOR[0], SideTo = side ?? new DUNGEON_FLOOR[0] };

        public static FloorInfo Get(DUNGEON_FLOOR floor) => ByFloor.TryGetValue(floor, out var f) ? f : null;

        public static string Label(DUNGEON_FLOOR floor) => Get(floor)?.Label ?? floor.ToString();

        public static string UnlockItem(DUNGEON_FLOOR floor) => Get(floor)?.UnlockItem;

        public static FloorInfo ByUnlockItem(string item) => All.FirstOrDefault(f => f.UnlockItem == item);
    }
}
