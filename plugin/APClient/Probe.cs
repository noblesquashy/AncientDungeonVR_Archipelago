using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;

namespace ADVRArchipelago
{
    /// <summary>
    /// Test diagnostic, off by default (Probe = true in MelonPreferences.cfg): logs calls to the game
    /// methods in Targets (first 8 per method, then every 100th) to find out which ones fire, when.
    /// </summary>
    public static class Probe
    {
        // Current questions: the anvil repair, crystal spawns and pickups, augment slot and beast-blood
        // purchases, POI discovery, and home-base conversations (which NPC, which story beat, the arrow).
        // Earlier lists (floor transitions; weapon parts, lore, the Beast) are in git history.
        static readonly (Type type, string[] methods)[] Targets =
        {
            (typeof(ProgressShopBeastBlood), new[] { "RepairAnvilForCoins", "OpenSlotBuyForCrystals" }),
            (typeof(ProgressShopBeastBlood_ButtonAugmentSlot), new[] { "SetSlotUnlocked" }),
            (typeof(ProgressShopBeastBlood_ButtonEquipAugment), new[] { "BuyAugment" }),
            (typeof(AnvilForge), new[] { "Begin" }),
            (typeof(PropDonationScryingGlass), new[] { "TryMakeDonation" }),
            (typeof(SpecialEventGraph), new[] { "TrySpawnCrystal", "SaveFoundCrystals" }),
            (typeof(SpawnAugmentCrystal), new[] { "Start", "MetRequirement" }),
            (typeof(AugmentCrystalItem), new[] { "OnPickedUp", "SpawnCrystals" }),
            (typeof(WeaponUnlockItem), new[] { "OnPickedUp" }),
            (typeof(POIFoundArea), new[] { "Start", "OnTriggerEnter" }),
            (typeof(ExclamationMarkNPC), new[] { "RefreshState" }),
            (typeof(SpeechbubbleNew), new[] { "SetDialogueForPlayer", "OpenBubble", "DisplayText", "CloseSpeechbubble" }),
            (typeof(HomeBaseStoryHandler), new[] { "ApplyEvents", "AddNewNpc", "StoryEventEnded" }),
            (typeof(HomeBaseStoryHandler.NpcStoryData), new[] { "EnqueueEvent", "TryMoveToNextEvent" }),
            (typeof(KickstarterNpc), new[] { "ChangedNpcVisibility" }),
        };

        const int LogFirst = 25; // calls logged per method, then every 100th

        static readonly Dictionary<string, int> _counts = new();

        /// <summary>Creates the Probe setting and installs the probe if it is on.</summary>
        public static void Init(MelonPreferences_Category cat, HarmonyLib.Harmony harmony)
        {
            var on = cat.CreateEntry("Probe", false, description: "Test diagnostic: log calls to the game methods listed in Probe.cs Targets.");
            if (on.Value) Install(harmony);
        }

        /// <summary>Patches every overload of each target method with the logging postfix.</summary>
        static void Install(HarmonyLib.Harmony harmony)
        {
            HarmonyMethod Get(string n) => new(typeof(Probe).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            var plain = Get(nameof(Postfix));
            var withResult = Get(nameof(PostfixWithResult));
            int ok = 0;
            foreach (var (type, names) in Targets)
            {
                foreach (var name in names)
                {
                    var methods = AccessTools.GetDeclaredMethods(type).Where(m => m.Name == name).ToList();
                    if (methods.Count == 0) { APClientMod.Log.Warning($"[AP] probe: {type.Name}.{name} not found"); continue; }
                    foreach (var m in methods)
                    {
                        var mi = m as MethodInfo;
                        try { harmony.Patch(m, postfix: mi != null && mi.ReturnType != typeof(void) ? withResult : plain); ok++; }
                        catch (Exception e) { APClientMod.Log.Warning($"[AP] probe: can't patch {type.Name}.{name}: {e.Message}"); }
                    }
                }
            }
            APClientMod.Log.Msg($"[AP] probe installed on {ok} methods");
        }

        static void Postfix(MethodBase __originalMethod, object __instance, object[] __args)
            => LogCall(__originalMethod, __instance, __args, "");

        static void PostfixWithResult(MethodBase __originalMethod, object __instance, object[] __args, object __result)
            => LogCall(__originalMethod, __instance, __args, " -> " + Describe(__result));

        /// <summary>Logs one call: method, the object it ran on, arguments, result, current floor.</summary>
        static void LogCall(MethodBase method, object instance, object[] args, string result)
        {
            try
            {
                var key = method.DeclaringType?.Name + "." + method.Name;
                _counts.TryGetValue(key, out var n);
                _counts[key] = ++n;
                if (n > LogFirst && n % 100 != 0) return;
                var on = instance == null ? "" : " on " + Describe(instance);
                var argText = args == null ? "" : string.Join(", ", args.Select(Describe));
                APClientMod.Log.Msg($"[AP] probe #{n} {key}({argText}){result}{on} floor={Checks.CurrentFloor()}");
            }
            catch { }
        }

        /// <summary>Short readable form of an argument.</summary>
        static string Describe(object a)
        {
            try
            {
                return a switch
                {
                    null => "null",
                    WorldGeneratorEvolved w => "gen:" + w.worldGeneratorFloor,
                    UnityEngine.Component c => $"{c.GetType().Name} \"{c.gameObject.name}\"",
                    UnityEngine.Object o => o.GetType().Name,
                    string s => "\"" + (s.Length > 40 ? s.Substring(0, 40) + "…" : s) + "\"",
                    _ => a.ToString(),
                };
            }
            catch { return "?"; }
        }
    }
}
