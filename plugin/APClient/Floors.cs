using System;
using System.Collections.Generic;
using Il2Cpp;

namespace ADVRArchipelago
{
    public enum FloorKind { Main, Alternative, Connector }

    public sealed class FloorInfo
    {
        public int Index;            // stable index used in AP ids: never reorder
        public DUNGEON_FLOOR Floor;
        public string Label;
        public FloorKind Kind;
        public bool HasBoss;
        /// <summary>Floors reached by dropping down: the holes after the boss, or the end of a connector.</summary>
        public DUNGEON_FLOOR[] DropsTo;
        /// <summary>Floors reached through a side opening or a connector gate. Route map only: the
        /// plugin reads the target from each gate and opening itself.</summary>
        public DUNGEON_FLOOR[] SideTo;

        /// <summary>AP item that unlocks this floor: "X Connector" or "X Floor". Null for the start floor.</summary>
        public string UnlockItem => Floor == Floors.StartFloor ? null
            : Kind == FloorKind.Connector ? $"{Label} Connector" : $"{Label} Floor";
    }

    /// <summary>
    /// The run's floors, mirrored from gamedata/world/world_graph.json (ea0.1.11.2). A fixed table
    /// because AP location and item ids are derived from Index.
    ///
    /// Connectors have no boss: they are extra paths that skip a boss or lead to other bosses. The
    /// Gatehouse has the Entangled Thicket gate inside it, and the Thicket ends in a drop to the
    /// Sunken Courtyard. After the Gatehouse boss you either drop to the Infested Dungeon or take
    /// the Maggot Caves side opening to the Noxious Sewers. Every floor entry is a drop.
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
            F(0, OG, "Overgrown Gatehouse", FloorKind.Main, true, drops: new[] { ID }, side: new[] { ET, MC }),
            F(1, ET, "Entangled Thicket", FloorKind.Connector, false, drops: new[] { SC }),
            F(2, MC, "Maggot Caves", FloorKind.Connector, false, drops: new[] { NS }),
            F(3, SC, "Sunken Courtyard", FloorKind.Alternative, true, drops: new[] { FL, WR }),
            F(4, ID, "Infested Dungeon", FloorKind.Main, true, drops: new[] { FL }),
            F(5, NS, "Noxious Sewers", FloorKind.Alternative, true, drops: new[] { FL, WR }),
            F(6, FL, "Forgotten Library", FloorKind.Main, true, drops: new[] { GM }, side: new[] { SA }),
            F(7, SA, "Scorched Archives", FloorKind.Connector, false, drops: new[] { LD }),
            F(8, WR, "Whispering Rooms", FloorKind.Alternative, true, drops: new[] { GM, LD }),
            F(9, GM, "Gloaming Mines", FloorKind.Main, true, drops: new[] { TC }),
            F(10, LD, "Luminous Depths", FloorKind.Alternative, true, drops: new[] { TC }),
            F(11, TC, "The Cradle", FloorKind.Main, true),
        };

        static readonly Dictionary<DUNGEON_FLOOR, FloorInfo> ByFloor = new();
        static readonly Dictionary<string, FloorInfo> ByItem = new();

        /// <summary>Fills the lookup tables.</summary>
        static Floors()
        {
            foreach (var f in All)
            {
                ByFloor[f.Floor] = f;
                if (f.UnlockItem != null) ByItem[f.UnlockItem] = f;
            }
        }

        static FloorInfo F(int i, DUNGEON_FLOOR floor, string label, FloorKind kind, bool boss,
            DUNGEON_FLOOR[] drops = null, DUNGEON_FLOOR[] side = null)
            => new() { Index = i, Floor = floor, Label = label, Kind = kind, HasBoss = boss,
                       DropsTo = drops ?? Array.Empty<DUNGEON_FLOOR>(), SideTo = side ?? Array.Empty<DUNGEON_FLOOR>() };

        /// <summary>Table entry for a floor, or null for the home base and other non-run floors.</summary>
        public static FloorInfo Get(DUNGEON_FLOOR floor) => ByFloor.TryGetValue(floor, out var f) ? f : null;

        /// <summary>Display name, e.g. "Sunken Courtyard".</summary>
        public static string Label(DUNGEON_FLOOR floor) => Get(floor)?.Label ?? floor.ToString();

        /// <summary>Unlock item name, or null for the start floor.</summary>
        public static string UnlockItem(DUNGEON_FLOOR floor) => Get(floor)?.UnlockItem;

        /// <summary>The floor an unlock item opens, or null if the item is something else.</summary>
        public static FloorInfo ByUnlockItem(string item) => ByItem.TryGetValue(item, out var f) ? f : null;
    }
}
