using System;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(ADVRArchipelago.APClientMod), "ADVR Archipelago", ADVRArchipelago.APClientMod.Version, "ADVR-AP")]
[assembly: MelonGame("ErThu", "Ancient_Dungeon")]

namespace ADVRArchipelago
{
    /// <summary>
    /// ADVR Archipelago client, offline test build. The "server" is the file inbox in
    /// APState; everything else (checks, item grants, barriers) is the real in-game logic.
    /// Log lines start with "[AP]" in MelonLoader\Latest.log.
    /// </summary>
    public class APClientMod : MelonMod
    {
        public const string Version = "0.3.2";
        internal static MelonLogger.Instance Log;
        static MelonPreferences_Entry<bool> _enabledPref;
        public static bool Enabled => _enabledPref?.Value ?? false;

        float _nextSlowTick;
        float _nextGrantTry;
        DUNGEON_FLOOR _lastFloor = DUNGEON_FLOOR.NONE;

        public override void OnInitializeMelon()
        {
            Log = LoggerInstance;
            var cat = MelonPreferences.CreateCategory("ADVRArchipelago");
            _enabledPref = cat.CreateEntry("Enabled", true, description: "Archipelago mode: barriers, checks and item grants. false = vanilla game.");
            Messages.Init(cat);
            Log.Msg($"[AP] ADVR Archipelago {Version} (offline test build) loaded, enabled={Enabled}");
            APState.Load();
            Probe.Install(HarmonyInstance);
            Scout.Init(cat, HarmonyInstance);
            Log.Msg($"[AP] {APData.Locations.Count} locations defined");
        }

        public override void OnUpdate()
        {
            if (!Enabled) return;
            Messages.Tick();
            if (Time.unscaledTime < _nextSlowTick) return;
            _nextSlowTick = Time.unscaledTime + 0.5f;

            try
            {
                foreach (var name in APState.PollInbox())
                {
                    Log.Msg($"[AP] RECEIVED \"{name}\"");
                    if (!APState.IsOneShot(name)) Messages.Show($"Received: {name}");
                }

                var floor = Checks.PlayerFloor();
                if (floor != _lastFloor)
                {
                    _lastFloor = floor;
                    OnFloorChanged(floor);
                }

                Gates.Tick();
                Scout.Tick();
                TryApplyOneShots(floor);
            }
            catch (Exception e)
            {
                Log.Error("[AP] update failed: " + e);
            }
        }

        public override void OnLateUpdate()
        {
            if (Enabled) Messages.LateTick();
        }

        public override void OnApplicationQuit() => Scout.WriteCounts("game closing");

        void OnFloorChanged(DUNGEON_FLOOR floor)
        {
            Log.Msg($"[AP] current floor -> {floor}");
            Checks.OnPlayerFloorChanged(floor);
            if (floor == DUNGEON_FLOOR.HOME_BASE)
                Messages.Show($"Archipelago test mode. {APState.UnlockCount} of {Floors.All.Count - 1} floors unlocked, checks {APState.CheckedCount}/{APData.Locations.Count}");
            else if (Floors.Get(floor) is FloorInfo info)
                Messages.Show(info.Kind == FloorKind.Connector ? $"{info.Label} (connector)" : info.Label);
        }

        /// <summary>Relics / coins / keys / heals only work inside a run, so they wait until then.</summary>
        void TryApplyOneShots(DUNGEON_FLOOR floor)
        {
            if (Time.unscaledTime < _nextGrantTry) return;
            var game = GameHandler.INSTANCE;
            var player = game?.playerLiving;
            var gen = game?.currentWorldGenerator;
            if (player == null || Floors.Get(floor) == null || gen == null || !gen.hasFinishedGeneration) return;

            var pending = APState.PendingOneShots();
            if (pending.Count == 0) return;
            var (_, name) = pending[0];
            _nextGrantTry = Time.unscaledTime + 1.5f; // one per 1.5 s so popups stay readable

            try
            {
                if (name.StartsWith("Relic: "))
                {
                    var id = name.Substring("Relic: ".Length).Trim();
                    var pickup = game.itemInterpreter.GetPickupById(id);
                    if (pickup == null)
                    {
                        Log.Warning($"[AP] unknown relic id '{id}', skipping");
                        Messages.Show($"Unknown relic {id} (skipped)");
                    }
                    else
                    {
                        // Same path the console's applyupgrade takes: run the relic's Lua onPickup.
                        pickup.Execute("onPickup", new Il2CppReferenceArray<Il2CppSystem.Object>(0));
                        Messages.Show($"Received relic: {pickup.GetLocalizedName()}");
                    }
                }
                else if (name == "Coins x10")
                {
                    player.CurrentCash += 10;
                    Messages.Show("Received: 10 coins");
                }
                else if (name == "Key")
                {
                    player.CurrentKeys += 1;
                    Messages.Show("Received: a key");
                }
                else if (name == "Heal")
                {
                    player.Health = (short)Math.Min(player.Health + 2, player.MaxHealth);
                    Messages.Show("Received: healing");
                }
                Log.Msg($"[AP] applied one-shot \"{name}\"");
            }
            catch (Exception e)
            {
                Log.Error($"[AP] applying \"{name}\" failed: {e}");
                Messages.Show($"Failed to apply {name}");
            }
            APState.MarkOneShotApplied(); // never retry forever; failures are logged
        }
    }
}
