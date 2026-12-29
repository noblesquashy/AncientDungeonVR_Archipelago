using System;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>
    /// Soul Delves are fully off in the first pass (user, 2026-12-26). A Soul Delve is one of the
    /// Seer's 8 "memories" (gamedata/challenges/*_delve): a challenge run started from the Seer's
    /// own run screen (SeerUI, a UIPrepareBase of its own; normal runs never go through it).
    ///
    /// Layers, so one missed path doesn't let a delve through:
    ///  1. The Seer's screen shows the game's own "locked" panel with our text (cosmetic).
    ///  2. Selecting a delve (ChallengeUIEntry.OnClick, SeerUI.SetSelectedChallenge,
    ///     ChallengeInterpreter.RegisterSelectedChallenge) and starting it (SeerUI.StartRun) are skipped.
    ///  3. Finishing one (ChallengeDiskRepresentation.CompleteChallenge, TryAwardCrystal) is skipped,
    ///     so the delve quests (Lost Soul, Laid to Rest, Unsealed Souls) and delve crystals can't happen.
    ///  4. If a delve run is running anyway (GameHandler.GetCurrentGameMode() == Challenge, e.g. a
    ///     vanilla co-op host started one, or an old saved delve was continued), AP checks are paused.
    /// On for saves bound to an AP seed (SaveGuard); other saves keep their delves. No separate setting:
    /// delves are not part of the first apworld.
    /// </summary>
    public static class SoulDelves
    {
        const string Text = "Soul Delves are disabled in Archipelago.";
        const float MessageGap = 3f;

        static float _lastMessage = -10f;
        static bool _inDelve;

        /// <summary>True while the current run is a Soul Delve (checks are paused then).</summary>
        public static bool InDelve => _inDelve;

        public static void Init(HarmonyLib.Harmony harmony)
        {
            if (!APClientMod.Enabled) return;
            int ok = 0;
            void Patch(Type t, string method, string prefix = null, string postfix = null)
            {
                HarmonyMethod Get(string n) => n == null ? null : new HarmonyMethod(AccessTools.Method(typeof(SoulDelves), n));
                bool found = false;
                foreach (var mi in AccessTools.GetDeclaredMethods(t))
                {
                    if (mi.Name != method) continue;
                    found = true;
                    try { harmony.Patch(mi, prefix: Get(prefix), postfix: Get(postfix)); ok++; }
                    catch (Exception e) { APClientMod.Log.Warning($"[AP] soul delves: can't patch {t.Name}.{method}: {e.Message}"); }
                }
                if (!found) APClientMod.Log.Warning($"[AP] soul delves: {t.Name}.{method} not found");
            }

            Patch(typeof(SeerUI), "StartRun", prefix: nameof(BlockStart));
            Patch(typeof(SeerUI), "SetSelectedChallenge", prefix: nameof(BlockSelect));
            Patch(typeof(ChallengeUIEntry), "OnClick", prefix: nameof(BlockSelect));
            Patch(typeof(ChallengeInterpreter), "RegisterSelectedChallenge", prefix: nameof(BlockRegister));
            Patch(typeof(ChallengeInterpreter.ChallengeDiskRepresentation), "CompleteChallenge", prefix: nameof(BlockFinish));
            Patch(typeof(ChallengeInterpreter.ChallengeDiskRepresentation), "TryAwardCrystal", prefix: nameof(BlockFinish));
            Patch(typeof(SeerUI), "RefreshUi", postfix: nameof(LockScreen));
            Patch(typeof(SeerUI), "Spawned", postfix: nameof(LockScreen));
            APClientMod.Log.Msg($"[AP] soul delves blocked ({ok} hooks)");
        }

        /// <summary>Slow tick: notices a delve run that started anyway.</summary>
        public static void Tick()
        {
            bool now;
            try { now = GameHandler.INSTANCE != null && GameHandler.GetCurrentGameMode() == GameMode.Challenge; }
            catch { now = false; }
            now &= APClientMod.Active;
            if (now == _inDelve) return;
            _inDelve = now;
            if (now)
            {
                APClientMod.Log.Warning("[AP] a Soul Delve run is active: checks paused until it ends");
                Messages.Notice("Soul Delve run: Archipelago checks are paused. Leave this run to continue.");
            }
            else APClientMod.Log.Msg("[AP] Soul Delve run ended: checks resume");
        }

        static void Tell(string what)
        {
            APClientMod.Log.Msg($"[AP] soul delves: blocked {what}");
            if (Time.unscaledTime - _lastMessage < MessageGap) return;
            _lastMessage = Time.unscaledTime;
            Messages.Notice(Text);
        }

        // Every block lets the game through on a save AP doesn't own (SaveGuard): those play as vanilla.
        static bool BlockStart() { if (!APClientMod.Active) return true; Tell("SeerUI.StartRun"); return false; }
        static bool BlockSelect() { if (!APClientMod.Active) return true; Tell("selecting a delve"); return false; }

        /// <summary>Clearing the selection (null) is harmless and lets the game reset its state.</summary>
        static bool BlockRegister(ChallengeInterpreter.ChallengeDiskRepresentation challenge)
        {
            if (challenge == null || !APClientMod.Active) return true;
            Tell("RegisterSelectedChallenge " + challenge.id);
            return false;
        }

        static bool BlockFinish(MethodBase __originalMethod)
        {
            if (!APClientMod.Active) return true;
            APClientMod.Log.Warning($"[AP] soul delves: blocked {__originalMethod.Name}");
            return false;
        }

        /// <summary>Postfix: show the Seer screen's own locked panel (made for multiplayer) with our text.</summary>
        static void LockScreen(SeerUI __instance)
        {
            try
            {
                if (__instance == null || !APClientMod.Active) return;
                if (__instance.regularUiParent != null) __instance.regularUiParent.SetActive(false);
                if (__instance.challengeDetails != null) __instance.challengeDetails.SetActive(false);
                if (__instance.lockedMultiplayerBackground != null) __instance.lockedMultiplayerBackground.SetActive(true);
                if (__instance.lockedMultiplayerText != null) __instance.lockedMultiplayerText.text = Text;
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] soul delves: can't lock the Seer screen: " + e.Message); }
        }
    }
}
