using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>
    /// Relics and food you don't own yet (check and item design, notes/archipelago.md):
    ///
    /// Relic, by the state of its AP location ("Relic: X") and its unlock item ("X") (user, 2026-12-26):
    ///   not found            -> the 2D AP logo in place of the model (Logos.cs), named after the check's item
    ///                           (Scouts.cs), owned or not. Grabbing it sends the check; nothing is taken. In
    ///                           a shop it is bought first, for its normal price: the counter's own purchase
    ///                           takes the coins, then the check is sent; grabbing it unbought does nothing.
    ///                           Then it shows as below (bought: free to take once owned).
    ///   found, not owned     -> a see-through ghost that can't be grabbed or bought.
    ///   found, owned         -> the normal relic, to take or leave.
    /// Relics outside the first pass (Horde-only, after the Beast) are left alone.
    /// Food: see-through and impossible to grab or eat until its item ("Potato", ...) arrives. Picking
    /// food up is never a check (user, 2026-12-26).
    ///
    /// How it looks: relic models come from ItemCreator (the game extrudes the sprite into blocks), which
    /// has its own SetTransparent; food falls back to the game's ScryingGlassItem.SetMaterialTransparent.
    /// How it blocks: isGrabbable = false, plus prefixes on the grab, use, pickup, eat and shop-buy methods.
    /// Local only: other players in co-op see normal items. Off in Arena and Soul Delves.
    /// </summary>
    public static class ItemLocks
    {
        const float Alpha = 0.35f;
        const float LockedMessageGap = 2f;

        public enum Look { Normal, Ghost, Logo }

        public static bool On => APClientMod.Active && !Checks.InSideMode();

        static readonly HashSet<IntPtr> _ghosts = new();
        static readonly Dictionary<IntPtr, float> _lastLockedMessage = new();
        static readonly Dictionary<IntPtr, (IntPtr mat, int queue)> _applied = new();
        static bool _plainNames; // the relic's own name, for the log and lock messages
        // A logo relic just bought or grabbed: the same trigger press would go on to take it (live test
        // 2026-12-26), so it stays put for a moment; a fresh grab takes it (user: "grab it or leave it").
        static readonly Dictionary<IntPtr, float> _justFound = new();
        const float FoundPause = 1f;
        // Relics whose hand-over (PickUpUpgrade) we refused while finding them. A choose-one pedestal hands the
        // relic over from its own grab path (test 2026-12-27: Sharpened Eagle Talon, owned, check sent, the other
        // relic withered, then no grab took it, no message), so the next real grab gives it ourselves.
        static readonly HashSet<IntPtr> _swallowed = new();
        // Shop items made free by the shopkeeper (hit him: Shopkeeper -> BuyItem.RpcFreeItem -> MarkBought, the
        // same MarkBought as a purchase). Fourth live test: all three logo relics "bought" and checked at once.
        // User: grab the checks you want, then the relics under them. So a freed logo relic is no purchase:
        // it stays a logo relic, found by a grab like any other.
        static readonly HashSet<IntPtr> _freed = new();
        static bool _ourPickUp;

        public static void Init(HarmonyLib.Harmony harmony) => Install(harmony);

        public static bool IsGhost(Il2CppSystem.Object o) => o != null && _ghosts.Contains(o.Pointer);

        // ---------- which look ----------

        public static Look RelicLook(string relicId)
        {
            var item = GameData.RelicItem(relicId);
            if (item == null) return Look.Normal; // not an AP relic
            var loc = GameData.Location("relic", relicId);
            if (loc != null && !Session.IsChecked(loc)) return Look.Logo;
            return Session.Has(item) ? Look.Normal : Look.Ghost;
        }

        static bool FoodLocked(ItemFood food)
        {
            var item = GameData.FoodItem(food.type);
            return item != null && !Session.Has(item);
        }

        // ---------- scan (twice a second, from APClientMod.OnUpdate) ----------

        /// <summary>Finds spawned relics and food and applies their look. Re-applied every scan, so a
        /// relic the game re-rolls or re-renders is caught again, and an unlock shows at once.</summary>
        public static void Tick()
        {
            if (GameHandler.INSTANCE == null) return;
            if (!On && _ghosts.Count == 0 && !Logos.Any) return; // vanilla save: nothing to look at or undo
            var seen = new HashSet<IntPtr>();
            var counters = new Dictionary<IntPtr, BuyItem>(); // shop item -> its counter
            if (On)
                foreach (var bi in UnityEngine.Object.FindObjectsByType<BuyItem>(FindObjectsSortMode.None))
                    if (bi != null && bi.SpawnedItemReference != null) counters[bi.SpawnedItemReference.Pointer] = bi;

            foreach (var relic in UnityEngine.Object.FindObjectsByType<ItemUpgrade>(FindObjectsSortMode.None))
            {
                try
                {
                    var id = relic.rolledItem?.id;
                    if (string.IsNullOrEmpty(id) || relic._pickedUp) continue;
                    seen.Add(relic.Pointer);
                    var look = On ? RelicLook(id) : Look.Normal;
                    if (look == Look.Logo && counters.TryGetValue(relic.Pointer, out var counter) && counter.IsBought
                        && !_freed.Contains(relic.Pointer))
                    {
                        FindLogoRelic(relic, "bought"); // paid for (backup for the buy hooks below)
                        look = RelicLook(id);
                    }
                    if (look == Look.Ghost) MakeGhost(relic, relic.Creator);
                    else if (_ghosts.Contains(relic.Pointer)) Restore(relic, relic.Creator);
                    if (look == Look.Logo) Logos.Apply(relic);
                    else if (Logos.Has(relic)) Logos.Remove(relic);
                }
                catch (Exception e) { APClientMod.Log.Warning("[AP] relic lock scan: " + e.Message); }
            }

            foreach (var food in UnityEngine.Object.FindObjectsByType<ItemFood>(FindObjectsSortMode.None))
            {
                try
                {
                    if (food._wasEaten) continue;
                    seen.Add(food.Pointer);
                    if (On && FoodLocked(food)) MakeGhost(food, food.GetComponentInChildren<ItemCreator>());
                    else if (_ghosts.Contains(food.Pointer)) Restore(food, food.GetComponentInChildren<ItemCreator>());
                }
                catch (Exception e) { APClientMod.Log.Warning("[AP] food lock scan: " + e.Message); }
            }

            _ghosts.IntersectWith(seen); // forget destroyed items
            foreach (var k in new List<IntPtr>(_justFound.Keys)) if (!seen.Contains(k)) _justFound.Remove(k);
            _swallowed.IntersectWith(seen);
            _freed.IntersectWith(seen);
            foreach (var k in new List<IntPtr>(_applied.Keys)) if (!seen.Contains(k)) _applied.Remove(k);
            Logos.Forget(seen);
        }

        /// <summary>See-through and not grabbable. Cheap when already applied.</summary>
        static void MakeGhost(ItemBase item, ItemCreator creator)
        {
            bool fresh = _ghosts.Add(item.Pointer);
            item.isGrabbable = false;
            item.canBePutInInventory = false;
            if (creator != null)
            {
                // A relic revealed by a locked chest kept a solid material though flagged transparent
                // (test 2026-12-26), so compare with the material we applied and re-apply on change.
                var mr = creator.GetComponent<MeshRenderer>();
                var mat = mr != null ? mr.sharedMaterial : null;
                bool changed = mat != null && _applied.TryGetValue(item.Pointer, out var a)
                               && (a.mat != mat.Pointer || a.queue != mat.renderQueue);
                if (!creator._isTransparent || changed || (fresh && mat != null))
                {
                    if (creator._isTransparent) creator.SetTransparent(false, 1f);
                    creator.SetTransparent(true, Alpha);
                    mat = mr != null ? mr.sharedMaterial : null;
                    if (mat != null) _applied[item.Pointer] = (mat.Pointer, mat.renderQueue);
                }
            }
            else if (fresh)
            {
                foreach (var r in item.GetComponentsInChildren<Renderer>())
                    foreach (var m in r.materials) ScryingGlassItem.SetMaterialTransparent(m, Alpha);
            }
            if (fresh) APClientMod.Log.Msg($"[AP] locked look on {Describe(item)}");
        }

        /// <summary>Back to normal (its item arrived, or the relic re-rolled).</summary>
        static void Restore(ItemBase item, ItemCreator creator)
        {
            _ghosts.Remove(item.Pointer);
            _applied.Remove(item.Pointer);
            item.isGrabbable = true;
            item.canBePutInInventory = true;
            if (creator != null && creator._isTransparent) creator.SetTransparent(false, 1f);
            else if (creator == null)
                foreach (var r in item.GetComponentsInChildren<Renderer>())
                    foreach (var m in r.materials) ScryingGlassItem.SetMaterialTransparent(m, 1f);
            APClientMod.Log.Msg($"[AP] unlocked look on {Describe(item)}");
        }

        public static string Describe(Il2CppSystem.Object o)
        {
            try
            {
                // TryCast, not "is": a Harmony __instance is wrapped as the patched method's type.
                if (o.TryCast<ItemUpgrade>() is ItemUpgrade u) return $"relic \"{PlainName(u)}\" ({u.rolledItem?.id})";
                if (o.TryCast<ItemFood>() is ItemFood f) return $"food {f.type}";
                if (o.TryCast<ItemBase>() is ItemBase b) return b.GetLocalizedName();
            }
            catch { }
            return "item";
        }

        /// <summary>Name for in-game messages: no ids (user, 2026-12-26), those stay in the log.</summary>
        public static string DisplayName(Il2CppSystem.Object o)
        {
            try
            {
                if (o.TryCast<ItemFood>() is ItemFood f) return GameData.FoodItem(f.type)?.Name ?? f.type.ToString();
                if (o.TryCast<ItemUpgrade>() is ItemUpgrade u) return PlainName(u);
                if (o.TryCast<ItemBase>() is ItemBase b) return b.GetLocalizedName();
            }
            catch { }
            return "item";
        }

        static string PlainName(ItemUpgrade u)
        {
            _plainNames = true;
            try { return u.GetLocalizedName(); }
            finally { _plainNames = false; }
        }

        /// <summary>The check behind a logo relic, if scouted.</summary>
        static bool LogoCheck(ItemUpgrade relic, out APConnection.NetworkItem item)
        {
            item = default;
            if (_plainNames || !On || relic == null) return false;
            var id = relic.rolledItem?.id;
            if (string.IsNullOrEmpty(id) || IsGhost(relic) || RelicLook(id) != Look.Logo) return false;
            return Scouts.TryGet(GameData.Location("relic", id), out item);
        }

        /// <summary>Postfixes: a logo relic only says whose item its check sends ("Bob's item"), name and description.</summary>
        static void LogoNamePost(ItemUpgrade __instance, ref string __result)
        {
            try { if (LogoCheck(__instance, out var it)) __result = Scouts.Whose(it); } catch { }
        }

        static void LogoDescPost(ItemUpgrade __instance, ref string __result)
        {
            try { if (LogoCheck(__instance, out var it)) __result = Scouts.Whose(it); } catch { }
        }

        // ---------- blocking hooks ----------

        static void Install(HarmonyLib.Harmony harmony)
        {
            HarmonyMethod Get(string n) => new(typeof(ItemLocks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            var block = Get(nameof(Block));
            (Type t, string m)[] blocked =
            {
                (typeof(ItemUpgrade), "OnGripStart"),
                (typeof(ItemUpgrade), "OnUseStart"),
                (typeof(ItemUpgrade), "PickUpUpgrade"),
                (typeof(ItemBase), "OnGripStart"),
                (typeof(BaseInteract), "GripStartAfterAuthorityGained"),
                (typeof(ItemFood), "Eat"),
            };
            int ok = 0;
            foreach (var (t, m) in blocked)
                foreach (var mi in AccessTools.GetDeclaredMethods(t))
                {
                    if (mi.Name != m) continue;
                    try { harmony.Patch(mi, prefix: block); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] locks: can't patch {t.Name}.{m}: {e.Message}"); }
                }
            // Locked food is not grabbable (MakeGhost), so the grab hooks above never run for it and no "Locked"
            // message showed (friends test 2027-01-01). Touching it or pressing the trigger on it says so instead.
            var foodTouch = Get(nameof(FoodTouch));
            foreach (var (t, m) in new[] { (typeof(ItemBase), "OnTouchStart"), (typeof(BaseInteract), "OnUseStart") })
                foreach (var mi in AccessTools.GetDeclaredMethods(t))
                {
                    if (mi.Name != m || mi.GetParameters().Length != (m == "OnUseStart" ? 0 : 1)) continue; // OnTouchStart(bool), OnUseStart()
                    try { harmony.Patch(mi, prefix: foodTouch); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] locks: can't patch {t.Name}.{m}: {e.Message}"); }
                }
            // Shops: the counter's BuyItem takes the coins when the trigger is pressed, before the relic's
            // own grab code runs (test 2026-12-26: coins spent on a ghost, relic not taken).
            var blockBuy = Get(nameof(BlockBuy));
            foreach (var m in new[] { "TriggerPressed_BuyItem", "TryBuyFromMockController" })
                foreach (var mi in AccessTools.GetDeclaredMethods(typeof(BuyItem)))
                {
                    if (mi.Name != m) continue;
                    try { harmony.Patch(mi, prefix: blockBuy, postfix: Get(nameof(AfterBuy))); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] locks: can't patch BuyItem.{m}: {e.Message}"); }
                }
            foreach (var mi in AccessTools.GetDeclaredMethods(typeof(BuyItem)))
                if (mi.Name == "RpcFreeItem" && mi.GetParameters().Length == 0)
                    try { harmony.Patch(mi, prefix: Get(nameof(FreeItemPre))); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] locks: can't patch BuyItem.RpcFreeItem: {e.Message}"); }
            foreach (var mi in AccessTools.GetDeclaredMethods(typeof(BuyItem)))
                if (mi.Name == "RpcOnBuyItem" || mi.Name == "MarkBought")
                    try { harmony.Patch(mi, postfix: Get(nameof(AfterBuy))); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] locks: can't patch BuyItem.{mi.Name}: {e.Message}"); }
            foreach (var mi in AccessTools.GetDeclaredMethods(typeof(ItemUpgrade)))
            {
                var post = mi.Name == "GetLocalizedName" ? nameof(LogoNamePost) : mi.Name == "GetLocalizedDesc" ? nameof(LogoDescPost) : null;
                if (post == null || mi.ReturnType != typeof(string)) continue;
                try { harmony.Patch(mi, postfix: Get(post)); ok++; }
                catch (Exception e) { APClientMod.Log.Warning($"[AP] locks: can't patch ItemUpgrade.{mi.Name}: {e.Message}"); }
            }
            foreach (var t in new[] { typeof(PodestChooseOne), typeof(PodestChooseOneForEveryPlayer) })
                foreach (var mi in AccessTools.GetDeclaredMethods(t))
                    if (mi.Name is "ObjectPickedUp" or "RelicGranted" or "RelicRequested")
                        try { harmony.Patch(mi, prefix: Get(nameof(PedestalLog))); ok++; }
                        catch (Exception e) { APClientMod.Log.Warning($"[AP] locks: can't patch {t.Name}.{mi.Name}: {e.Message}"); }
            var noOutline = Get(nameof(NoOutline));
            foreach (var t in new[] { typeof(ItemUpgrade), typeof(ItemBase) })
            {
                var getter = AccessTools.DeclaredPropertyGetter(t, "ShowsGrabOutline");
                if (getter == null) continue;
                try { harmony.Patch(getter, postfix: noOutline); ok++; }
                catch (Exception e) { APClientMod.Log.Warning($"[AP] locks: can't patch {t.Name}.ShowsGrabOutline: {e.Message}"); }
            }
            APClientMod.Log.Msg($"[AP] item lock hooks installed on {ok} methods");
        }

        /// <summary>A logo relic was touched: send its check, then it shows as it is: the real relic if owned,
        /// else a ghost.</summary>
        static void FindLogoRelic(ItemUpgrade relic, string how)
        {
            var id = relic.rolledItem?.id;
            var loc = GameData.Location("relic", id);
            APClientMod.Log.Msg($"[AP] AP-logo relic {how}: {id}");
            if (loc != null) Checks.Send(loc);
            if (Logos.Has(relic)) Logos.Remove(relic);
            _justFound[relic.Pointer] = Time.unscaledTime;
            if (RelicLook(id) == Look.Ghost) MakeGhost(relic, relic.Creator);
        }

        /// <summary>Prefix: logo relics send their check, ghosts are refused; the original is skipped for both.</summary>
        static bool Block(MethodBase __originalMethod, BaseInteract __instance)
        {
            try
            {
                if (!On || __instance == null || _ourPickUp) return true;
                string method = __originalMethod.Name;
                var asRelic = __instance.TryCast<ItemUpgrade>();
                if (asRelic is ItemUpgrade relic && relic.rolledItem != null
                    && !IsGhost(relic) && RelicLook(relic.rolledItem.id) == Look.Logo)
                {
                    var counter = CounterOf(relic);
                    if (counter != null && !counter.IsBought) return false; // in a shop: buy it first
                    FindLogoRelic(relic, $"grabbed ({method})");
                    if (method == "PickUpUpgrade") _swallowed.Add(relic.Pointer);
                    return false;
                }
                if (_justFound.TryGetValue(__instance.Pointer, out var found) && Time.unscaledTime - found < FoundPause)
                {
                    if (method == "PickUpUpgrade" && asRelic != null)
                    {
                        _swallowed.Add(asRelic.Pointer);
                        APClientMod.Log.Msg($"[AP] hand-over of {Describe(asRelic)} refused in the find pause (will give it on the next grab)");
                    }
                    return false; // the press that found it doesn't also take it
                }
                if (asRelic != null && _justFound.ContainsKey(asRelic.Pointer))
                    APClientMod.Log.Msg($"[AP] grab on found relic {Describe(asRelic)}: {method}, ghost {IsGhost(asRelic)}, grabbable {asRelic.isGrabbable}, pickedUp {asRelic._pickedUp}, owed {_swallowed.Contains(asRelic.Pointer)}");
                if (asRelic != null && _swallowed.Contains(asRelic.Pointer) && !IsGhost(asRelic) && method != "PickUpUpgrade")
                {
                    _swallowed.Remove(asRelic.Pointer);
                    APClientMod.Log.Msg($"[AP] giving {Describe(asRelic)} (its hand-over was refused when it was found)");
                    _ourPickUp = true;
                    try { asRelic.PickUpUpgrade(asRelic.transform.position); }
                    catch (Exception e) { APClientMod.Log.Warning("[AP] giving the relic failed: " + e.Message); }
                    finally { _ourPickUp = false; }
                    return false;
                }
                if (!IsGhost(__instance)) return true;
                Refused(__instance, __originalMethod.Name);
                return false;
            }
            catch { return true; }
        }

        /// <summary>Prefix: a touch or trigger press on locked food shows "Locked: Apple" (once per 2 s per item). The
        /// trigger press on it is skipped; a touch goes on (it only highlights).</summary>
        static bool FoodTouch(MethodBase __originalMethod, BaseInteract __instance)
        {
            try
            {
                if (!On || __instance == null || !IsGhost(__instance) || __instance.TryCast<ItemFood>() == null) return true;
                Refused(__instance, __originalMethod.Name);
                return __originalMethod.Name != "OnUseStart";
            }
            catch { return true; }
        }

        /// <summary>Log only: what a choose-one pedestal does when a relic on it is grabbed.</summary>
        static void PedestalLog(MethodBase __originalMethod, object[] __args)
        {
            try
            {
                var what = __args != null && __args.Length > 0 && __args[0] is Il2CppSystem.Object o ? Describe(o) : "?";
                APClientMod.Log.Msg($"[AP] choose-one pedestal: {__originalMethod.DeclaringType?.Name}.{__originalMethod.Name}({what})");
            }
            catch { }
        }

        /// <summary>Prefix on the shop counter: a ghost is refused (no coins taken). A logo relic is sold as
        /// usual: the counter checks and takes the coins; AfterBuy then sends its check.</summary>
        static bool BlockBuy(MethodBase __originalMethod, BuyItem __instance)
        {
            try
            {
                var item = __instance.SpawnedItemReference;
                if (!On || item == null) return true;
                if (!IsGhost(item)) return true;
                Refused(item, "BuyItem." + __originalMethod.Name);
                return false;
            }
            catch { return true; }
        }

        /// <summary>Postfix on the counter's buy steps: once a logo relic is paid for, its check is sent and
        /// it turns into a ghost (or stays the real relic if owned), now free to take.</summary>
        static void AfterBuy(BuyItem __instance)
        {
            try
            {
                if (!On || __instance == null || !__instance.IsBought) return;
                if (__instance.SpawnedItemReference is ItemBase freed && _freed.Contains(freed.Pointer)) return;
                if (__instance.SpawnedItemReference?.TryCast<ItemUpgrade>() is ItemUpgrade relic && relic.rolledItem != null
                    && !IsGhost(relic) && RelicLook(relic.rolledItem.id) == Look.Logo)
                    FindLogoRelic(relic, "bought");
            }
            catch { }
        }

        /// <summary>Prefix: the shopkeeper frees this counter's item (before its MarkBought runs).</summary>
        static void FreeItemPre(BuyItem __instance)
        {
            try
            {
                var item = __instance?.SpawnedItemReference;
                if (item == null) return;
                _freed.Add(item.Pointer);
                APClientMod.Log.Msg($"[AP] shop item freed by the shopkeeper: {(item.TryCast<ItemUpgrade>()?.rolledItem?.id ?? item.name)}");
            }
            catch { }
        }

        static BuyItem CounterOf(ItemUpgrade relic)
        {
            foreach (var bi in UnityEngine.Object.FindObjectsByType<BuyItem>(FindObjectsSortMode.None))
                if (bi != null && bi.SpawnedItemReference != null && bi.SpawnedItemReference.Pointer == relic.Pointer) return bi;
            return null;
        }

        static void Refused(Il2CppSystem.Object item, string where)
        {
            var now = Time.unscaledTime;
            _lastLockedMessage.TryGetValue(item.Pointer, out var last);
            if (now - last <= LockedMessageGap) return;
            _lastLockedMessage[item.Pointer] = now;
            APClientMod.Log.Msg($"[AP] locked item refused ({where}): {Describe(item)}");
            Messages.Notice($"Locked: {DisplayName(item)}");
        }

        /// <summary>Postfix: no grab outline on ghosts.</summary>
        static void NoOutline(BaseInteract __instance, ref bool __result)
        {
            try { if (__result && On && IsGhost(__instance)) __result = false; } catch { }
        }
    }
}
