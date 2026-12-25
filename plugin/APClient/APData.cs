using System.Collections.Generic;
using Il2Cpp;

namespace ADVRArchipelago
{
    /// <summary>
    /// AP location and item tables. Ids are derived from Floors.Index so the
    /// future apworld can compute the same numbers:
    ///   location id = LocationBase + floorIndex*100 + sub
    ///     sub 0 = "Reach {floor}" (every floor except the start floor)
    ///     sub 1 = "{floor} Boss" (floors with a boss)
    ///     sub 10..12 = "{floor} Relic 1..3" (first three relics picked up on that floor)
    ///   item ids: see Items below.
    /// </summary>
    public static class APData
    {
        public const long LocationBase = 7_770_000;
        public const long ItemBase = 7_780_000;
        public const int RelicChecksPerFloor = 3;

        public static readonly Dictionary<string, long> Locations = new();

        // item name -> id. Relic items are "Relic: <relic_id>" and get ids at ItemBase + 10000 + n later.
        public static readonly Dictionary<string, long> Items = new()
        {
            ["Progressive Depth"] = ItemBase + 1,
            ["Connector Key: Entangled Thicket"] = ItemBase + 11,
            ["Connector Key: Maggot Caves"] = ItemBase + 12,
            ["Connector Key: Scorched Archives"] = ItemBase + 13,
            ["Coins x10"] = ItemBase + 100,
            ["Key"] = ItemBase + 101,
            ["Heal"] = ItemBase + 102,
        };

        public static readonly Dictionary<DUNGEON_FLOOR, string> ConnectorKeyItem = new()
        {
            [DUNGEON_FLOOR.ENTANGLED_THICKET] = "Connector Key: Entangled Thicket",
            [DUNGEON_FLOOR.MAGGOT_CAVES] = "Connector Key: Maggot Caves",
            [DUNGEON_FLOOR.SCORCHED_ARCHIVES] = "Connector Key: Scorched Archives",
        };

        static APData()
        {
            foreach (var f in Floors.All)
            {
                long b = LocationBase + f.Index * 100;
                if (f.Floor != Floors.StartFloor) Locations[ReachName(f.Floor)] = b;
                if (f.HasBoss) Locations[BossName(f.Floor)] = b + 1;
                for (int n = 1; n <= RelicChecksPerFloor; n++) Locations[RelicName(f.Floor, n)] = b + 9 + n;
            }
        }

        public static string ReachName(DUNGEON_FLOOR f) => $"Reach {Floors.Label(f)}";
        public static string BossName(DUNGEON_FLOOR f) => $"{Floors.Label(f)} Boss";
        public static string RelicName(DUNGEON_FLOOR f, int n) => $"{Floors.Label(f)} Relic {n}";

        public const string GoalLocation = "The Cradle Boss";
    }
}
