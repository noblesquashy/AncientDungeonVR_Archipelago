using System.Collections.Generic;
using Il2Cpp;

namespace ADVRArchipelago
{
    /// <summary>
    /// AP location and item tables. Ids are derived from Floors.Index so the future apworld can
    /// compute the same numbers:
    ///   location id = LocationBase + floorIndex*100 + sub
    ///     sub 0      "Reach {floor}"       every floor except the start floor
    ///     sub 1      "{floor} Boss"        floors with a boss
    ///     sub 10..12 "{floor} Relic 1..3"  first three relics picked up on that floor
    ///   item id     = ItemBase + 100.. (one-shot items), ItemBase + 200 + floorIndex (floor unlocks)
    /// The floor-based relic checks belong to the offline test build; the final design gives each
    /// relic its own check (notes/archipelago.md, "Check and item design").
    /// </summary>
    public static class APData
    {
        public const long LocationBase = 7_770_000;
        public const long ItemBase = 7_780_000;
        public const int RelicChecksPerFloor = 3;
        public const string GoalLocation = "The Cradle Boss";

        // One-shot items: applied once inside a run, in the order they arrive.
        public const string RelicPrefix = "Relic: "; // "Relic: <relic_id>", id = folder name in gamedata/items
        public const string Coins = "Coins x10";
        public const string Key = "Key";
        public const string Heal = "Heal";

        /// <summary>True for items applied once inside a run, rather than held (like floor unlocks).</summary>
        public static bool IsOneShot(string item)
            => item.StartsWith(RelicPrefix) || item == Coins || item == Key || item == Heal;

        public static readonly Dictionary<string, long> Locations = new();

        // Relic items will get ids at ItemBase + 10000 + n. Ids 1 and 11-13 (Progressive Depth and
        // Connector Keys of plugin 0.1.x) are retired: don't reuse them.
        public static readonly Dictionary<string, long> Items = new()
        {
            [Coins] = ItemBase + 100,
            [Key] = ItemBase + 101,
            [Heal] = ItemBase + 102,
        };

        /// <summary>Builds the item and location tables from the floor table.</summary>
        static APData()
        {
            foreach (var f in Floors.All)
            {
                if (f.UnlockItem != null) Items[f.UnlockItem] = ItemBase + 200 + f.Index;

                long b = LocationBase + f.Index * 100;
                if (f.Floor != Floors.StartFloor) Locations[ReachName(f.Floor)] = b;
                if (f.HasBoss) Locations[BossName(f.Floor)] = b + 1;
                for (int n = 1; n <= RelicChecksPerFloor; n++) Locations[RelicName(f.Floor, n)] = b + 9 + n;
            }
        }

        /// <summary>AP location names, shared by the tables and the checks.</summary>
        public static string ReachName(DUNGEON_FLOOR f) => $"Reach {Floors.Label(f)}";
        public static string BossName(DUNGEON_FLOOR f) => $"{Floors.Label(f)} Boss";
        public static string RelicName(DUNGEON_FLOOR f, int n) => $"{Floors.Label(f)} Relic {n}";
    }
}
