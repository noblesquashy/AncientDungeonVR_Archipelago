using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Il2Cpp;

namespace ADVRArchipelago
{
    /// <summary>
    /// Insight and the Acolyte's insight board (user, 2026-12-26).
    ///
    /// - Doing things in game never pays insight; only received items do: "Bestiary Entry: X" pays the game's
    ///   own amount for that creature, "POI Entry: X" the POI's, "10 Insight" / "25 Insight" their number.
    ///   The game doesn't store insight: PlayerLiving.Insight works it out each time as insight earned from
    ///   discoveries - prices of IsBought upgrades (live test 2026-12-26: the board showed 22 - 3 = 19 while
    ///   the save's player_insight said 49; the slot menu said 22 - 95 = -73 with three upgrade items in).
    ///   So the getter is answered instead: insight of received items - prices of upgrades bought on the
    ///   board. The board doesn't go through the getter (it showed the vanilla count, live test 2026-12-26),
    ///   so it is taken over too: its number shows the AP balance, its buy button follows it, and when the
    ///   game's own count refuses a purchase the AP balance covers, the plugin makes it (OnBuy).
    /// - The board: buying an upgrade (normal price) is a check (Checks.AugmentPost); its effect only starts
    ///   once its "Insight Upgrade: X" item arrives. ProgressDiskRepresentation.IsBought is tied to the item for
    ///   the Acolyte's upgrades, except inside the board's own UI ("raw" mode), which sees real purchases: an
    ///   upgrade shows bought once bought, the next one in its chain opens after buying the one before, and an
    ///   upgrade whose item came first can still be bought (that's its check).
    /// - The first two purchases (Hidden Passages and its four children) can hold anything, and the logic only
    ///   counts enough insight for those five (locations.py EARLY_BOARD). So a deeper purchase is refused while it
    ///   would leave less insight than the unbought early ones cost: they can never become unaffordable.
    /// - The board shows what each purchase sends instead of the upgrade's own text (user, 2026-12-26): the
    ///   board's locations are scouted on connecting (Scouts.cs, no hints made), and GetLocalizedName/Desc of the
    ///   Acolyte's upgrades return the item and whose it is. The price stays.
    /// - Bestiary amounts live in the game's enemy registry; they are written once per launch to
    ///   scout\bestiary_insight.json, to be copied into data\ for tools/build_ap_tables.py.
    /// Arena and Soul Delves are outside AP: there IsBought stays vanilla.
    /// </summary>
    public static class Insight
    {
        const string Npc = "acolyte";

        static int _raw; // > 0 while the board's UI code runs
        static readonly HashSet<string> _asked = new();
        static bool _dumped;
        static readonly Dictionary<string, int> _bestiaryValues = new();

        public static void Init(HarmonyLib.Harmony harmony)
        {
            HarmonyMethod Get(string n) => new(typeof(Insight).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            int ok = 0;
            foreach (var mi in AccessTools.GetDeclaredMethods(typeof(ProgressHandler.ProgressDiskRepresentation)))
                if ((mi.Name == "IsBought" || mi.Name == "IsBoughtByAllPlayers") && mi.ReturnType == typeof(bool))
                    try { harmony.Patch(mi, postfix: Get(nameof(BoughtPost))); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] insight: can't patch {mi.Name}: {e.Message}"); }

            var rawOn = Get(nameof(RawOn));
            var rawOff = Get(nameof(RawOff));
            void Raw(Type t, params string[] names)
            {
                foreach (var mi in AccessTools.GetDeclaredMethods(t))
                    if (Array.IndexOf(names, mi.Name) >= 0)
                        try { harmony.Patch(mi, prefix: rawOn, postfix: rawOff); ok++; }
                        catch (Exception e) { APClientMod.Log.Warning($"[AP] insight: can't patch {t.Name}.{mi.Name}: {e.Message}"); }
            }
            Raw(typeof(ProgressShopInsight), "Start", "OnPlayerPresenceChanged", "UpdateShopToItem", "SetupShop",
                "_Start_b__28_0");
            foreach (var mi in AccessTools.GetDeclaredMethods(typeof(ProgressShopInsight)))
            {
                if (mi.Name == "Buy")
                    try { harmony.Patch(mi, prefix: Get(nameof(BuyPre)), postfix: Get(nameof(BuyPost))); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] insight: can't patch Buy: {e.Message}"); }
                else if (mi.Name is "Start" or "SetupShop" or "UpdateShopToItem" or "OnPlayerPresenceChanged")
                    try { harmony.Patch(mi, postfix: Get(nameof(ShopRefreshPost))); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] insight: can't patch {mi.Name}: {e.Message}"); }
            }
            // the hover text too: it shows "???" unless IsUnlocked (predecessor bought), live test 2026-12-26
            Raw(typeof(ProgressItemUI), "UpdateInfosInsight", "OnButtonPress", "OnPointerEnter", "OnPointerExit");
            Raw(typeof(ProgressShopInsight), "ShowHoverInfo");
            foreach (var mi in AccessTools.GetDeclaredMethods(typeof(ProgressHandler.ProgressDiskRepresentation)))
            {
                var post = mi.Name == "GetLocalizedName" ? nameof(NamePost) : mi.Name == "GetLocalizedDesc" ? nameof(DescPost) : null;
                if (post == null || mi.ReturnType != typeof(string)) continue;
                try { harmony.Patch(mi, postfix: Get(post)); ok++; }
                catch (Exception e) { APClientMod.Log.Warning($"[AP] insight: can't patch {mi.Name}: {e.Message}"); }
            }
            var getter = AccessTools.PropertyGetter(typeof(PlayerLiving), "Insight");
            if (getter != null)
                try { harmony.Patch(getter, postfix: Get(nameof(InsightPost))); ok++; }
                catch (Exception e) { APClientMod.Log.Warning($"[AP] insight: can't patch PlayerLiving.Insight: {e.Message}"); }
            APClientMod.Log.Msg($"[AP] insight hooks installed on {ok} methods");
        }

        /// <summary>Start of every frame: a patched method that threw can't leave raw mode stuck on.</summary>
        public static void FrameReset() => _raw = 0;

        static void RawOn() => _raw++;

        // ---------- the board's first two purchases ----------

        const int EarlyDepth = 2; // locations.py EARLY_BOARD_DEPTH
        static Dictionary<string, LocationEntry> _board;

        static Dictionary<string, LocationEntry> Board()
        {
            if (_board != null) return _board;
            _board = new Dictionary<string, LocationEntry>();
            foreach (var l in GameData.Locations)
                if (l.Category == "insight_upgrade") _board[l.Key] = l;
            return _board;
        }

        static int Depth(string id)
        {
            int d = 0;
            for (var key = id; key != null && Board().TryGetValue(key, out var l) && d < 50; key = l.After) d++;
            return d;
        }

        public static bool IsEarly(string id) => Board().ContainsKey(id) && Depth(id) <= EarlyDepth;

        /// <summary>Insight the early upgrades not bought yet still cost.</summary>
        static int EarlyReserve()
        {
            var gh = GameHandler.INSTANCE;
            if (gh?.progressHandler?.progressesOnDisk == null) return 0;
            int reserve = 0;
            foreach (var pr in gh.progressHandler.progressesOnDisk)
                if (pr != null && pr.npcId == Npc && IsEarly(pr.id) && !Purchased(pr)) reserve += pr.price;
            return reserve;
        }

        static ProgressHandler.ProgressDiskRepresentation _buying; // allowed by BuyPre, finished by BuyPost

        /// <summary>Runs before the board's Buy (raw mode on until its postfix). Pays from the AP balance: false
        /// refuses the purchase (too little insight, or insight kept for the early upgrades).</summary>
        static bool BuyPre(ProgressShopInsight __instance)
        {
            _raw++;
            _buying = null;
            try
            {
                if (!APClientMod.Active || Checks.InSideMode()) return true;
                var pr = __instance?._currentSelectedProgressItem?.progressRepresentation;
                if (pr == null || pr.npcId != Npc || !Board().ContainsKey(pr.id) || pr.IsBought() || !pr.IsUnlocked())
                    return true; // not ours, or the game refuses it anyway
                int balance = Balance();
                if (balance < 0) return true;
                if (balance < pr.price)
                {
                    Messages.Show($"Not enough insight: {balance} of {pr.price}");
                    return false;
                }
                int reserve = IsEarly(pr.id) ? 0 : EarlyReserve();
                if (balance - pr.price < reserve)
                {
                    Messages.Show($"Keep {reserve} insight for the first five upgrades on the board, or buy them first");
                    APClientMod.Log.Msg($"[AP] insight: refused {pr.id} ({pr.price}), balance {balance}, early ones need {reserve}");
                    return false;
                }
                _buying = pr;
                return true;
            }
            catch (Exception e)
            {
                APClientMod.Log.Warning("[AP] insight buy check: " + e.Message);
                return true;
            }
        }

        /// <summary>After the board's Buy: if the game's own count refused what the AP balance pays for, buy it.</summary>
        static void BuyPost(ProgressShopInsight __instance)
        {
            if (_raw > 0) _raw--;
            var pr = _buying;
            _buying = null;
            if (pr == null) return;
            try
            {
                if (!Purchased(pr))
                {
                    pr.OnBuy(); // the game's own purchase step (Checks.AugmentPost sends the check)
                    APClientMod.Log.Msg($"[AP] insight: bought {pr.id} from the AP balance (the game's own count was short)");
                    try { __instance.buyParticles?.Play(); } catch { }
                    try { GameHandler.INSTANCE?.RefreshHomeBaseUIs(); } catch { }
                    try { __instance.UpdateShopToItem(__instance._currentSelectedProgressItem); } catch { }
                }
                _cacheFrame = -1;
                ShowBalance(__instance);
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] insight buy: " + e.Message); }
        }

        static readonly System.Text.RegularExpressions.Regex Number = new(@"-?\d+(?![^<]*>)"); // a number outside rich-text tags like <sprite=0>

        /// <summary>The board's insight number shows the AP balance; its buy button follows it.</summary>
        static void ShowBalance(ProgressShopInsight shop)
        {
            if (shop == null || !APClientMod.Active || Checks.InSideMode()) return;
            int b = Balance();
            if (b < 0) return;
            var txt = shop.txtAmountCurrency;
            if (txt != null)
            {
                var old = txt.text ?? "";
                var now = Number.IsMatch(old) ? Number.Replace(old, b.ToString(), 1) : b.ToString();
                if (now != old) txt.text = now;
            }
            var pr = shop._currentSelectedProgressItem?.progressRepresentation;
            if (shop.buyButton != null && pr != null && pr.npcId == Npc && Board().ContainsKey(pr.id))
            {
                _raw++;
                try { shop.buyButton.interactable = !pr.IsBought() && pr.IsUnlocked() && b >= pr.price; }
                finally { _raw--; }
            }
        }

        static void ShopRefreshPost(ProgressShopInsight __instance)
        {
            try { ShowBalance(__instance); } catch { }
        }
        static void RawOff() { if (_raw > 0) _raw--; }

        /// <summary>Bought on the board (the save's real purchase), whatever the item says.</summary>
        public static bool Purchased(ProgressHandler.ProgressDiskRepresentation pr)
        {
            _raw++;
            try { return pr.IsBought(); }
            finally { _raw--; }
        }

        static void BoughtPost(ProgressHandler.ProgressDiskRepresentation __instance, ref bool __result)
        {
            try
            {
                if (_raw > 0 || !APClientMod.Active || __instance == null || __instance.npcId != Npc) return;
                if (Checks.InSideMode()) return;
                var item = GameData.UpgradeItem(__instance.id);
                if (item == null) return;
                bool vanilla = __result;
                __result = Session.Has(item);
                // Test build: which upgrades the game asks about, outside the board (does the dungeon read
                // IsBought, or its own list of purchases?). Once per upgrade per launch.
                if (_asked.Add(__instance.id))
                    APClientMod.Log.Msg($"[AP] insight: game asked IsBought({__instance.id}): purchased {vanilla}, AP says {__result}");
            }
            catch { }
        }

        // ---------- what the board's purchases send ----------

        static bool _textLogged;

        /// <summary>The check behind a board upgrade, or behind a coin augment not bought yet (once bought, the
        /// augment's own text is back: it is still the augment the player equips).</summary>
        static bool Scouted(ProgressHandler.ProgressDiskRepresentation pr, out APConnection.NetworkItem item)
        {
            item = default;
            if (!APClientMod.Active || pr == null || Checks.InSideMode()) return false;
            if (pr.npcId == Npc) return Board().TryGetValue(pr.id, out var loc) && Scouts.TryGet(loc, out item);
            var aug = GameData.Location("augment", $"{pr.npcId}:{pr.id}");
            return aug != null && !Session.IsChecked(aug) && Scouts.TryGet(aug, out item);
        }

        static void NamePost(ProgressHandler.ProgressDiskRepresentation __instance, ref string __result)
        {
            try
            {
                if (!Scouted(__instance, out var it)) return;
                var vanilla = __result;
                __result = Scouts.Whose(it);
                if (!_textLogged) { _textLogged = true; APClientMod.Log.Msg($"[AP] insight: board text \"{vanilla}\" -> \"{__result}\""); }
            }
            catch { }
        }

        static void DescPost(ProgressHandler.ProgressDiskRepresentation __instance, ref string __result)
        {
            try
            {
                if (!Scouted(__instance, out var it)) return;
                __result = Scouts.Title(it);
            }
            catch { }
        }

        // ---------- what items pay ----------

        /// <summary>Insight an item pays, or -1 while the game's amount can't be read yet.</summary>
        public static int ValueOf(ItemEntry item)
        {
            if (item == null) return 0;
            int scale = item.Category == "bestiary_entry" || item.Category == "poi_entry" ? EntryScale : 1;
            int v = GameAmount(item);
            return v < 0 ? -1 : v * scale;
        }

        /// <summary>Bestiary and POI entries pay this many times the game's amount: the seed's
        /// entry_insight_scale (apworld 0.2.0: 4, so the entries alone pay for the whole board); 1 for older seeds.</summary>
        public static int EntryScale => Session.SlotInt("entry_insight_scale", Session.Offline ? 4 : 1);

        static int GameAmount(ItemEntry item)
        {
            if (item.Insight >= 0) return item.Insight;
            if (item.Category != "bestiary_entry") return 0;
            if (_bestiaryValues.TryGetValue(item.Key, out var v)) return v;
            try
            {
                var reg = GameHandler.INSTANCE?.enemyRegistry;
                if (reg == null) return -1;
                var entry = reg.GetEntryFromId(item.Key);
                v = entry != null ? entry.insightOnFind : 0;
                _bestiaryValues[item.Key] = v;
                return v;
            }
            catch { return -1; }
        }

        // ---------- every half second ----------

        public static void Tick(DUNGEON_FLOOR floor)
        {
            if (!APClientMod.Active || Checks.InSideMode()) return;
            if (!_dumped) DumpBestiaryValues();
            if (floor == DUNGEON_FLOOR.HOME_BASE)
                try
                {
                    foreach (var shop in UnityEngine.Object.FindObjectsByType<ProgressShopInsight>(UnityEngine.FindObjectsSortMode.None))
                        ShowBalance(shop);
                }
                catch { }
            int b = Balance();
            if (b >= 0 && b != _lastLogged)
            {
                APClientMod.Log.Msg($"[AP] insight: {_lastLogged} -> {b} (received {_received} - spent {_spent})");
                _lastLogged = b;
            }
        }

        static int _cacheFrame = -1, _cached = -1, _received, _spent, _lastLogged = -1;

        /// <summary>Insight of received items - prices of upgrades bought on the board; -1 while unknown
        /// (no session, or the enemy registry not ready). Worked out at most once a frame.</summary>
        public static int Balance()
        {
            int frame = UnityEngine.Time.frameCount;
            if (frame == _cacheFrame) return _cached;
            _cacheFrame = frame;
            _cached = -1;
            try
            {
                var gh = GameHandler.INSTANCE;
                if (gh?.progressHandler?.progressesOnDisk == null || Session.Data == null) return -1;
                int received = 0;
                foreach (var id in Session.Data.Received)
                {
                    int v = ValueOf(GameData.ItemById(id));
                    if (v < 0) return -1;
                    received += v;
                }
                int spent = 0;
                foreach (var pr in gh.progressHandler.progressesOnDisk)
                    if (pr != null && pr.npcId == Npc && Purchased(pr)) spent += pr.price;
                _received = received;
                _spent = spent;
                _cached = Math.Max(0, received - spent);
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] insight balance: " + e.Message); }
            return _cached;
        }

        /// <summary>Postfix on PlayerLiving.Insight (local player): the AP balance.</summary>
        static void InsightPost(PlayerLiving __instance, ref int __result)
        {
            try
            {
                if (!APClientMod.Active || Checks.InSideMode() || __instance == null) return;
                var local = GameHandler.INSTANCE?.playerLiving;
                if (local == null || __instance.Pointer != local.Pointer) return;
                int b = Balance();
                if (b >= 0) __result = b;
            }
            catch { }
        }

        /// <summary>Every creature's insight amount, for the apworld's tables (data\bestiary_insight.json).</summary>
        static void DumpBestiaryValues()
        {
            try
            {
                var entries = GameHandler.INSTANCE?.enemyRegistry?.enemyRegistryEntries;
                if (entries == null) return;
                _dumped = true;
                var sb = new StringBuilder("{\n");
                bool first = true;
                foreach (var e in entries)
                {
                    if (e == null || string.IsNullOrEmpty(e.registryId)) continue;
                    _bestiaryValues[e.registryId] = e.insightOnFind;
                    sb.Append(first ? "" : ",\n").Append($"  \"{e.registryId}\": {{\"insight\": {e.insightOnFind}, \"inBestiary\": {(e.showInBestiary ? "true" : "false")}}}");
                    first = false;
                }
                sb.Append("\n}\n");
                var dir = Path.Combine(Session.Dir, "scout");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "bestiary_insight.json"), sb.ToString());
                APClientMod.Log.Msg($"[AP] insight: wrote {_bestiaryValues.Count} bestiary amounts to scout\\bestiary_insight.json");
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] insight: bestiary amounts not written: " + e.Message); }
        }
    }
}
