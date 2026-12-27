using System.Collections.Generic;

namespace ADVRArchipelago
{
    /// <summary>
    /// What sits at the checks the game shows as things you can look at: AP-logo relics and the insight
    /// board. The game shows the check's item instead of its own name and description (user, 2026-12-26:
    /// "the check grabbing the relic unlocks should be listed, overwriting the relic name and description";
    /// the board likewise, price kept). Asked once per connection with LocationScouts, which makes no hints.
    /// Only locations this seed has are asked: the server refuses the whole request otherwise.
    /// </summary>
    public static class Scouts
    {
        static readonly Dictionary<long, APConnection.NetworkItem> _items = new();

        public static void Init()
        {
            APConnection.OnConnected += Ask;
            APConnection.OnLocationInfo += Got;
        }

        static void Ask()
        {
            _items.Clear();
            var ids = new List<long>();
            foreach (var l in GameData.Locations)
                if ((l.Category == "relic" || l.Category == "insight_upgrade") && APConnection.SlotLocations.Contains(l.Id))
                    ids.Add(l.Id);
            APConnection.ScoutLocations(ids);
        }

        static void Got(List<APConnection.NetworkItem> items)
        {
            foreach (var it in items) _items[it.Location] = it;
            APClientMod.Log.Msg($"[AP] scouted {items.Count} relic and insight board checks (no hints made)");
        }

        public static bool TryGet(LocationEntry loc, out APConnection.NetworkItem item)
        {
            item = default;
            return loc != null && _items.TryGetValue(loc.Id, out item);
        }

        /// <summary>The item's name, as its own game calls it.</summary>
        public static string Title(APConnection.NetworkItem it) => APConnection.ItemName(it.Item, it.Player);

        /// <summary>Whose it is and how much it matters, e.g. "Your progression item", "Bob's useful item".</summary>
        public static string Describe(APConnection.NetworkItem it)
        {
            var whose = it.Player == APConnection.Slot ? "Your" : APConnection.PlayerName(it.Player) + "'s";
            var kind = (it.Flags & 1) != 0 ? "progression item" : (it.Flags & 2) != 0 ? "useful item"
                     : (it.Flags & 4) != 0 ? "trap" : "item";
            return $"{whose} {kind}";
        }
    }
}
