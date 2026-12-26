using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>
    /// Ghost test (user request, 2026-12-26): makes every potato and a random set of relics
    /// see-through and impossible to grab, as a first try of the "locked relic" look from the check
    /// design (unowned relics show as transparent ghosts until their unlock item arrives).
    ///
    /// Which relics: each relic id gets a look once per game launch: GhostRelicPercent (33) become
    /// ghosts, LogoRelicPercent (33) show the 2D AP logo instead of their model (Logos.cs), the rest
    /// stay normal. The decision is logged ("[AP] relic look: ...").
    /// How it looks: relic models come from ItemCreator (the game extrudes the 23x23 sprite into
    /// blocks), which has its own SetTransparent; food falls back to making its materials
    /// transparent with the game's ScryingGlassItem.SetMaterialTransparent.
    /// How it blocks: isGrabbable = false, plus prefixes that skip the grab, use, pickup and eat
    /// methods for ghosts (we don't yet know which layer the game checks, so the log says which
    /// one stopped the grab). Local only: other players in co-op still see normal items.
    /// Settings: GhostTest (on/off, covers the logo relics too), GhostRelicPercent, LogoRelicPercent.
    /// </summary>
    public static class Ghosts
    {
        const float Alpha = 0.35f;
        const float LockedMessageGap = 2f;

        static MelonPreferences_Entry<bool> _pref;
        static MelonPreferences_Entry<int> _percent, _logoPercent;
        enum Look { Normal, Ghost, Logo }
        public static bool On => APClientMod.Enabled && (_pref?.Value ?? false);

        static readonly System.Random _rng = new();
        static readonly Dictionary<string, Look> _relicLook = new();      // relic id -> look this launch
        static readonly HashSet<IntPtr> _ghosts = new();                   // item instances currently ghosted
        static readonly Dictionary<IntPtr, float> _lastLockedMessage = new();
        static readonly Dictionary<IntPtr, (IntPtr mat, int queue)> _applied = new(); // ghost material we set, per item
        static readonly Dictionary<IntPtr, int> _reapplied = new();

        /// <summary>Creates the settings and installs the blocking hooks if the test is on.</summary>
        public static void Init(MelonPreferences_Category cat, HarmonyLib.Harmony harmony)
        {
            _pref = cat.CreateEntry("GhostTest", true, description: "Test: all potatoes and a random set of relics are see-through and can't be grabbed.");
            _percent = cat.CreateEntry("GhostRelicPercent", 33, description: "Ghost test: percent of relic ids that become ghosts (decided per game launch).");
            _logoPercent = cat.CreateEntry("LogoRelicPercent", 33, description: "Ghost test: percent of relic ids shown as the 2D AP logo instead of their model.");
            if (!On) return;
            Install(harmony);
            APClientMod.Log.Msg($"[AP] ghost test on: all potatoes, {_percent.Value}% of relics ghosts, {_logoPercent.Value}% AP logos");
        }

        public static bool IsGhost(Il2CppSystem.Object o) => o != null && _ghosts.Contains(o.Pointer);

        // ---------- which items ----------

        static Look RelicLook(string id)
        {
            if (!_relicLook.TryGetValue(id, out var look))
            {
                int roll = _rng.Next(100);
                look = roll < _percent.Value ? Look.Ghost : roll < _percent.Value + _logoPercent.Value ? Look.Logo : Look.Normal;
                _relicLook[id] = look;
                APClientMod.Log.Msg($"[AP] relic look: {id} -> {look}");
            }
            return look;
        }

        // ---------- scan (twice a second, from APClientMod.OnUpdate) ----------

        /// <summary>Finds spawned relics and food and applies or removes the ghost state. Re-applied
        /// every scan, so a relic the game re-rolls or re-renders is caught again.</summary>
        public static void Tick()
        {
            if (!On || GameHandler.INSTANCE == null) return;
            var seen = new HashSet<IntPtr>();

            foreach (var relic in UnityEngine.Object.FindObjectsByType<ItemUpgrade>(FindObjectsSortMode.None))
            {
                try
                {
                    var id = relic.rolledItem?.id;
                    if (string.IsNullOrEmpty(id) || relic._pickedUp) continue;
                    seen.Add(relic.Pointer);
                    var look = RelicLook(id);
                    if (look == Look.Ghost) MakeGhost(relic, relic.Creator);
                    else if (_ghosts.Contains(relic.Pointer)) Restore(relic, relic.Creator);
                    if (look == Look.Logo) Logos.Apply(relic);
                    else if (Logos.Has(relic)) Logos.Remove(relic);
                }
                catch (Exception e) { APClientMod.Log.Warning("[AP] ghost relic scan: " + e.Message); }
            }

            foreach (var food in UnityEngine.Object.FindObjectsByType<ItemFood>(FindObjectsSortMode.None))
            {
                try
                {
                    if (food.type != ItemFood.FOOD_TYPE.POTATO || food._wasEaten) continue;
                    seen.Add(food.Pointer);
                    MakeGhost(food, food.GetComponentInChildren<ItemCreator>());
                }
                catch (Exception e) { APClientMod.Log.Warning("[AP] ghost food scan: " + e.Message); }
            }

            _ghosts.IntersectWith(seen); // forget destroyed items
            foreach (var k in new List<IntPtr>(_applied.Keys)) if (!seen.Contains(k)) { _applied.Remove(k); _reapplied.Remove(k); }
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
                // Test 2026-12-26: a relic from a locked (key) chest stayed opaque, though ghosted,
                // maybe because the chest's reveal left _isTransparent set on a solid model. So also
                // compare the material with the one we applied, and re-apply when it changed.
                var mr = creator.GetComponent<MeshRenderer>();
                var mat = mr != null ? mr.sharedMaterial : null;
                bool changed = mat != null && _applied.TryGetValue(item.Pointer, out var a)
                               && (a.mat != mat.Pointer || a.queue != mat.renderQueue);
                if (!creator._isTransparent || changed || (fresh && mat != null))
                {
                    if (creator._isTransparent) creator.SetTransparent(false, 1f); // flag out of step with the look
                    creator.SetTransparent(true, Alpha);
                    mat = mr != null ? mr.sharedMaterial : null;
                    if (mat != null) _applied[item.Pointer] = (mat.Pointer, mat.renderQueue);
                    if (!fresh)
                    {
                        _reapplied.TryGetValue(item.Pointer, out var n);
                        _reapplied[item.Pointer] = ++n;
                        if (n <= 3) APClientMod.Log.Msg($"[AP] ghost look re-applied on {Describe(item)} (#{n}, material {mat?.name}, queue {mat?.renderQueue})");
                    }
                }
            }
            else if (fresh)
            {
                foreach (var r in item.GetComponentsInChildren<Renderer>())
                    foreach (var m in r.materials) ScryingGlassItem.SetMaterialTransparent(m, Alpha);
            }
            if (fresh)
            {
                var m = creator != null ? creator.GetComponent<MeshRenderer>()?.sharedMaterial : null;
                APClientMod.Log.Msg($"[AP] ghosted {Describe(item)}{(m != null ? $" (material {m.name}, queue {m.renderQueue})" : "")}");
            }
        }

        /// <summary>Back to normal (a ghost relic re-rolled into a normal one).</summary>
        static void Restore(ItemBase item, ItemCreator creator)
        {
            _ghosts.Remove(item.Pointer);
            _applied.Remove(item.Pointer);
            item.isGrabbable = true;
            item.canBePutInInventory = true;
            if (creator != null && creator._isTransparent) creator.SetTransparent(false, 1f);
            APClientMod.Log.Msg($"[AP] un-ghosted {Describe(item)}");
        }

        public static string Describe(Il2CppSystem.Object o)
        {
            try
            {
                // TryCast, not "is": a Harmony __instance is wrapped as the patched method's type.
                if (o.TryCast<ItemUpgrade>() is ItemUpgrade u) return $"relic \"{u.GetLocalizedName()}\" ({u.rolledItem?.id})";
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
                if (o.TryCast<ItemFood>() is ItemFood f)
                {
                    var n = f.type.ToString().ToLowerInvariant();
                    return char.ToUpperInvariant(n[0]) + n.Substring(1);
                }
                if (o.TryCast<ItemUpgrade>() is ItemUpgrade u) return u.GetLocalizedName();
                if (o.TryCast<ItemBase>() is ItemBase b) return b.GetLocalizedName();
            }
            catch { }
            return "item";
        }

        // ---------- blocking hooks ----------

        /// <summary>Patches the grab/use/pickup/eat methods with Block, the outline getters with NoOutline.</summary>
        static void Install(HarmonyLib.Harmony harmony)
        {
            HarmonyMethod Get(string n) => new(typeof(Ghosts).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            var block = Get(nameof(Block));
            var noOutline = Get(nameof(NoOutline));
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
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] ghost: can't patch {t.Name}.{m}: {e.Message}"); }
                }
            // Shops: the counter's BuyItem takes the coins when the trigger is pressed, before the
            // relic's own grab code runs (test 2026-12-26: coins spent on a ghost, relic not taken).
            var blockBuy = Get(nameof(BlockBuy));
            foreach (var m in new[] { "TriggerPressed_BuyItem", "TryBuyFromMockController" })
                foreach (var mi in AccessTools.GetDeclaredMethods(typeof(BuyItem)))
                {
                    if (mi.Name != m) continue;
                    try { harmony.Patch(mi, prefix: blockBuy); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] ghost: can't patch BuyItem.{m}: {e.Message}"); }
                }
            foreach (var t in new[] { typeof(ItemUpgrade), typeof(ItemBase) })
            {
                var getter = AccessTools.DeclaredPropertyGetter(t, "ShowsGrabOutline");
                if (getter == null) continue;
                try { harmony.Patch(getter, postfix: noOutline); ok++; }
                catch (Exception e) { APClientMod.Log.Warning($"[AP] ghost: can't patch {t.Name}.ShowsGrabOutline: {e.Message}"); }
            }
            APClientMod.Log.Msg($"[AP] ghost hooks installed on {ok} methods");
        }

        /// <summary>Prefix: skip the original for ghosts, and say which item and which method.</summary>
        static bool Block(MethodBase __originalMethod, BaseInteract __instance)
        {
            try
            {
                if (!On || !IsGhost(__instance)) return true;
                var now = Time.unscaledTime;
                _lastLockedMessage.TryGetValue(__instance.Pointer, out var last);
                if (now - last > LockedMessageGap)
                {
                    _lastLockedMessage[__instance.Pointer] = now;
                    APClientMod.Log.Msg($"[AP] ghost blocked {__originalMethod.DeclaringType?.Name}.{__originalMethod.Name} on {Describe(__instance)}");
                    Messages.Show($"Locked: {DisplayName(__instance)}");
                }
                return false;
            }
            catch { return true; }
        }

        /// <summary>Prefix on the shop counter: no buying a ghost (so no coins are taken).</summary>
        static bool BlockBuy(MethodBase __originalMethod, BuyItem __instance)
        {
            try
            {
                var item = __instance.SpawnedItemReference;
                if (!On || item == null || !IsGhost(item)) return true;
                var now = Time.unscaledTime;
                _lastLockedMessage.TryGetValue(item.Pointer, out var last);
                if (now - last > LockedMessageGap)
                {
                    _lastLockedMessage[item.Pointer] = now;
                    APClientMod.Log.Msg($"[AP] ghost blocked BuyItem.{__originalMethod.Name} on {Describe(item)}");
                    Messages.Show($"Locked: {DisplayName(item)}");
                }
                return false;
            }
            catch { return true; }
        }

        /// <summary>Postfix: no grab outline on ghosts.</summary>
        static void NoOutline(BaseInteract __instance, ref bool __result)
        {
            try { if (__result && On && IsGhost(__instance)) __result = false; } catch { }
        }
    }
}
