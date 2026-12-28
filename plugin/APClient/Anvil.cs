using System;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>
    /// The Blacksmith's anvil in an AP save (user, 2026-12-27):
    ///   - a weapon whose part items haven't all arrived can't be worked on: picking it from the rack, buying one
    ///     of its slots and buying or attaching one of its augments are refused (the anvil itself only follows the
    ///     vanilla part pickups and the Blacksmith's talk, third live test);
    ///   - a coin augment can be bought (that is its check), but attached to a slot only once its "Augment
    ///     Unlock" item arrived. Seeds from apworld 0.4.0 on; older seeds have no such items, so nothing is locked;
    ///   - the anvil repair talk ends like every other Blacksmith talk. RepairAnvilForCoins queues the event
    ///     "anvilunlock", but its speech bubble script has no end handler (the others call StoryEventEnded), so it
    ///     stayed his current talk, replayed on every home base visit, until the save was loaded again.
    /// </summary>
    public static class Anvil
    {
        const string AnvilTalk = "anvilunlock", AnvilTalkLastPage = "anvilunlock_end";

        static string _lastSaid;
        static float _lastSaidAt = -10f;
        static string _pageBeforeTrigger;

        public static void Init(HarmonyLib.Harmony harmony)
        {
            int ok = 0;
            void Patch(Type t, string method, string prefix, string postfix = null)
            {
                HarmonyMethod Get(string n) => n == null ? null : new HarmonyMethod(typeof(Anvil).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
                foreach (var mi in AccessTools.GetDeclaredMethods(t))
                    if (mi.Name == method)
                        try { harmony.Patch(mi, prefix: Get(prefix), postfix: Get(postfix)); ok++; }
                        catch (Exception e) { APClientMod.Log.Warning($"[AP] anvil: can't patch {t.Name}.{method}: {e.Message}"); }
            }
            Patch(typeof(ProgressShopBeastBlood), "Pick", nameof(PickPre));
            Patch(typeof(ProgressShopBeastBlood), "OpenSlotBuyForCrystals", nameof(SlotBuyPre));
            Patch(typeof(ProgressShopBeastBlood_ButtonEquipAugment), "OnClick", nameof(AugmentClickPre));
            Patch(typeof(ProgressShopBeastBlood_ButtonEquipAugment), "BuyAugment", nameof(AugmentBuyPre));
            Patch(typeof(WeaponComboInterpreter.WeaponComboDiskRepresentation), "EquipAugment", nameof(EquipPre));
            Patch(typeof(SpeechbubbleNew), "TriggerPressed", nameof(TriggerPre), nameof(TriggerPost));
            APClientMod.Log.Msg($"[AP] anvil hooks installed on {ok} methods");
        }

        /// <summary>The same refusal from two hooks of one press shows once.</summary>
        static void Say(string text)
        {
            if (text == _lastSaid && Time.unscaledTime - _lastSaidAt < 2f) return;
            _lastSaid = text;
            _lastSaidAt = Time.unscaledTime;
            Messages.Show(text);
        }

        static bool RefuseWeapon(WeaponComboInterpreter.WeaponComboDiskRepresentation combo, string what)
        {
            if (!Grants.WeaponLocked(combo, out int have, out int need)) return false;
            APClientMod.Log.Msg($"[AP] anvil: {what} refused, {combo.id} locked ({have}/{need} parts)");
            Say($"{combo.GetLocalizedComboName()} is locked at the anvil until all its parts arrive ({have}/{need})");
            return true;
        }

        /// <summary>The coin augment's unlock item hasn't arrived (null id, other augments and older seeds: false).</summary>
        static bool AugmentLocked(string augmentId, out ItemEntry item)
        {
            item = null;
            if (!APClientMod.Active || string.IsNullOrEmpty(augmentId) || Checks.InSideMode()) return false;
            item = GameData.AugmentItem(augmentId);
            return item != null && Session.WorldAtLeast("0.4.0") && !Session.Has(item);
        }

        static string AugmentName(ItemEntry item) => item.Name.StartsWith("Augment Unlock: ") ? item.Name.Substring(16) : item.Name;

        // ---------- hooks ----------

        static bool PickPre(WeaponComboInterpreter.WeaponComboDiskRepresentation combo)
        {
            try { return !RefuseWeapon(combo, "picking"); } catch { return true; }
        }

        static bool SlotBuyPre(WeaponComboInterpreter.WeaponComboDiskRepresentation combo)
        {
            try { return !RefuseWeapon(combo, "slot purchase"); } catch { return true; }
        }

        static bool AugmentClickPre(ProgressShopBeastBlood_ButtonEquipAugment __instance)
        {
            try
            {
                if (RefuseWeapon(__instance._weaponComboRepresentation, "augment")) return false;
                var pr = __instance._progressDiskRepresentation;
                if (pr == null || !pr.IsBought() || !AugmentLocked(pr.id, out var item)) return true; // buying is the check
                APClientMod.Log.Msg($"[AP] anvil: attaching {pr.id} refused, no {item.Name} yet");
                Say($"{AugmentName(item)} can be attached once its Augment Unlock arrives");
                return false;
            }
            catch { return true; }
        }

        static bool AugmentBuyPre(ProgressShopBeastBlood_ButtonEquipAugment __instance)
        {
            try { return !RefuseWeapon(__instance._weaponComboRepresentation, "augment purchase"); } catch { return true; }
        }

        /// <summary>Catches the attach that follows a purchase: the augment is bought (check sent), not attached.</summary>
        static bool EquipPre(int index, string augmentID)
        {
            try
            {
                if (!AugmentLocked(augmentID, out var item)) return true;
                APClientMod.Log.Msg($"[AP] anvil: {augmentID} not attached to slot {index + 1}, no {item.Name} yet");
                Say($"Bought. {AugmentName(item)} can be attached once its Augment Unlock arrives");
                return false;
            }
            catch { return true; }
        }

        static void TriggerPre(SpeechbubbleNew __instance)
        {
            _pageBeforeTrigger = null;
            // A press while the text is still printing doesn't move on (TriggerPressed checks canContinue).
            try { if (__instance.canContinue) _pageBeforeTrigger = __instance._currentPage?.id; } catch { }
        }

        /// <summary>The player read past the anvil talk's last page: end the event as the other talks do
        /// (StoryEventEnded moves to his next queued talk, if any). Vanilla saves too: it only ends a stuck talk.</summary>
        static void TriggerPost(SpeechbubbleNew __instance)
        {
            if (_pageBeforeTrigger != AnvilTalkLastPage || !APClientMod.Active) return;
            try
            {
                var handler = GameHandler.INSTANCE?.homeBaseStoryHandler;
                var data = handler?.GetStoryData(HomeBaseStoryHandler.BLACKSMITH_ID);
                if (data == null || data.CurrentEvent != AnvilTalk) return;
                APClientMod.Log.Msg("[AP] anvil talk heard: ending it (the game's script never does)");
                handler.StoryEventEnded(HomeBaseStoryHandler.BLACKSMITH_ID, __instance);
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] anvil talk end: " + e.Message); }
        }
    }
}
