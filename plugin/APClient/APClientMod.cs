using System;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(ADVRArchipelago.APClientMod), "ADVR Archipelago", "0.0.1", "ADVR-AP")]
[assembly: MelonGame("ErThu", "Ancient_Dungeon")]

namespace ADVRArchipelago
{
    /// <summary>
    /// Minimal proof of concept: shows that C# can reach the game.
    /// - logs when it loads and when scenes change
    /// - polls the local player and logs cash / keys / health whenever they change
    /// - Harmony-hooks a game method (PlayerLiving.OnCurrentCashChanged) and logs each call
    /// Every line starts with "[AP]" in MelonLoader\Latest.log.
    /// </summary>
    public class APClientMod : MelonMod
    {
        internal static MelonLogger.Instance Log;

        private float _nextPoll;
        private string _lastState = "";
        private bool _reportedPollError;

        public override void OnInitializeMelon()
        {
            Log = LoggerInstance;
            Log.Msg("[AP] ADVR Archipelago plugin loaded (proof of concept)");
            // [HarmonyPatch] classes in this assembly are applied automatically by MelonLoader.
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            Log.Msg($"[AP] scene loaded: {sceneName} (index {buildIndex})");
        }

        public override void OnUpdate()
        {
            if (Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + 2f;

            try
            {
                var game = GameHandler.INSTANCE;
                if (game == null) { Report("GameHandler not ready"); return; }

                // GameHandler.playerLiving is the local player (the object Lua sees as "player")
                var player = game.playerLiving;
                if (player == null) { Report("no local player yet"); return; }

                Report($"cash={player.CurrentCash} keys={player.CurrentKeys} health={player.Health}/{player.MaxHealth}");
            }
            catch (Exception e)
            {
                if (!_reportedPollError)
                {
                    _reportedPollError = true;
                    Log.Error("[AP] poll failed (reported once): " + e);
                }
            }
        }

        /// <summary>Log only when the state text changes, so the log stays readable.</summary>
        private void Report(string state)
        {
            if (state == _lastState) return;
            _lastState = state;
            Log.Msg("[AP] " + state);
        }
    }

    [HarmonyPatch(typeof(PlayerLiving), nameof(PlayerLiving.OnCurrentCashChanged))]
    internal static class CashChangedHook
    {
        private static void Postfix(PlayerLiving __instance)
        {
            try
            {
                APClientMod.Log.Msg($"[AP] hook: OnCurrentCashChanged -> cash={__instance.CurrentCash}");
            }
            catch (Exception e)
            {
                APClientMod.Log.Error("[AP] hook failed: " + e.Message);
            }
        }
    }
}
