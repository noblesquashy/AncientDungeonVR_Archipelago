using System;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;

namespace ADVRArchipelago
{
    /// <summary>
    /// Starting a save from the main menu (user, 2026-12-27). Picking a slot in the save slot window only
    /// reloads the game into it; the save is entered with Start (UIMainMenu.CloseMainMenu) or a Continue
    /// button (ContinueLastRun). Both pass through here the first time this session (the game's own
    /// _enteredOnceThisSession; in-game uses of CloseMainMenu, like the run preparation, come later):
    ///   - a fresh save:  "Is this an Archipelago save slot?" Yes: the connect window. No: vanilla.
    ///   - a bound save:  the connect window, prefilled; it opens once connected to the same seed and slot.
    ///   - vanilla progress: straight in, as vanilla.
    /// If the windows can't be built, the save starts with the last used settings (the 0.5 behaviour).
    /// </summary>
    public static class SlotGate
    {
        static bool _passing;
        static Action _proceed;
        static int _slot = -1;

        public static void Init(HarmonyLib.Harmony harmony)
        {
            int ok = 0;
            void Patch(string method, string prefix, string postfix = null)
            {
                HarmonyMethod Get(string n) => n == null ? null : new HarmonyMethod(typeof(SlotGate).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
                foreach (var mi in AccessTools.GetDeclaredMethods(typeof(UIMainMenu)))
                    if (mi.Name == method)
                        try { harmony.Patch(mi, prefix: Get(prefix), postfix: Get(postfix)); ok++; }
                        catch (Exception e) { APClientMod.Log.Warning($"[AP] slot gate: can't patch UIMainMenu.{method}: {e.Message}"); }
            }
            Patch("CloseMainMenu", nameof(StartPre));
            Patch("ContinueLastRun", nameof(ContinuePre));
            Patch("OpenMainMenu", null, nameof(MenuOpenedPost));
            APClientMod.Log.Msg($"[AP] slot gate installed on {ok} methods");
        }

        static bool StartPre(UIMainMenu __instance) => Gate(__instance, () => __instance.CloseMainMenu(), "start");

        static bool ContinuePre(UIMainMenu __instance, bool arena) => Gate(__instance, () => __instance.ContinueLastRun(arena), "continue");

        static void MenuOpenedPost()
        {
            try { ApMenu.CloseAll(); } catch { }
        }

        static bool Gate(UIMainMenu menu, Action proceed, string what)
        {
            if (_passing || !APClientMod.Enabled || menu == null) return true;
            try
            {
                if (menu._enteredOnceThisSession) return true; // already in the save: an in-game use
                int slot = SaveGuard.LoadedSlot();
                string binding = SaveGuard.LoadedBinding();
                bool fresh = string.IsNullOrEmpty(binding) && SaveGuard.IsFreshSave();
                if (string.IsNullOrEmpty(binding) && !fresh)
                {
                    APClientMod.Log.Msg($"[AP] slot gate ({what}): save slot {slot} has vanilla progress, starts as vanilla");
                    SaveGuard.Choose(slot, SaveGuard.Choice.Vanilla);
                    APClientMod.SaveChosen();
                    return true;
                }
                _slot = slot;
                _proceed = proceed;
                // Asked every time (user): nothing is active behind the window until the player connected.
                SaveGuard.Choose(slot, SaveGuard.Choice.Undecided);
                APClientMod.SaveChosen();
                APClientMod.Log.Msg($"[AP] slot gate ({what}): save slot {slot}, {(fresh ? "fresh" : $"bound to {binding}")}");
                if (ApMenu.Open(menu, slot, fresh ? null : binding)) return false;
                APClientMod.Log.Warning("[AP] slot gate: the Archipelago windows failed to build; using the last used settings");
                Messages.Notice("Archipelago menu unavailable: connecting with the last used settings.");
                APClientMod.ConnectWithLastUsed();
                SaveGuard.Choose(slot, SaveGuard.Choice.Archipelago);
                APClientMod.SaveChosen();
                return true;
            }
            catch (Exception e)
            {
                APClientMod.Log.Error("[AP] slot gate: " + e);
                return true;
            }
        }

        /// <summary>The player answered no: this save plays as vanilla this time.</summary>
        public static void ChoseVanilla()
        {
            APConnection.Stop();
            SaveGuard.Choose(_slot, SaveGuard.Choice.Vanilla);
            Proceed();
        }

        /// <summary>Connected to the right seed (or offline test mode): enter as an Archipelago save.</summary>
        public static void Connected()
        {
            SaveGuard.Choose(_slot, SaveGuard.Choice.Archipelago);
            Proceed();
        }

        static void Proceed()
        {
            APClientMod.SaveChosen();
            var go = _proceed;
            _proceed = null;
            if (go == null) return;
            _passing = true;
            try { go(); }
            catch (Exception e) { APClientMod.Log.Error("[AP] slot gate: starting the save failed: " + e); }
            finally { _passing = false; }
        }
    }
}
