using System;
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
        public const string Version = "0.3.6";
        internal static MelonLogger.Instance Log;
        static MelonPreferences_Entry<bool> _enabledPref;
        public static bool Enabled => _enabledPref?.Value ?? false;

        float _nextSlowTick;
        float _nextGrantTry;
        DUNGEON_FLOOR _lastFloor = DUNGEON_FLOOR.NONE;

        /// <summary>Runs once at game start: settings, AP state, Harmony hooks.</summary>
        public override void OnInitializeMelon()
        {
            Log = LoggerInstance;
            var cat = MelonPreferences.CreateCategory("ADVRArchipelago");
            _enabledPref = cat.CreateEntry("Enabled", true, description: "Archipelago mode: barriers, checks and item grants. false = vanilla game.");
            Messages.Init(cat);
            Log.Msg($"[AP] ADVR Archipelago {Version} (offline test build) loaded, enabled={Enabled}");
            APState.Load();
            Probe.Init(cat, HarmonyInstance);
            Scout.Init(cat, HarmonyInstance);
            Ghosts.Init(cat, HarmonyInstance);
            Log.Msg($"[AP] {APData.Locations.Count} locations defined");
        }

        /// <summary>Every frame: messages; twice a second: inbox, floor changes, barriers, item grants.</summary>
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
                    if (!APData.IsOneShot(name)) Messages.Show($"Received: {name}");
                }

                var floor = Checks.PlayerFloor();
                if (floor != _lastFloor)
                {
                    _lastFloor = floor;
                    OnFloorChanged(floor);
                }

                Gates.Tick();
                Scout.Tick();
                Ghosts.Tick();
                TryApplyOneShots(floor);
            }
            catch (Exception e)
            {
                Log.Error("[AP] update failed: " + e);
            }
        }

        /// <summary>After the game's own Update, so our message placement wins.</summary>
        public override void OnLateUpdate()
        {
            if (!Enabled) return;
            Messages.LateTick();
            if (Ghosts.On) Logos.LateTick();
        }

        /// <summary>Writes the scout log's final counts.</summary>
        public override void OnApplicationQuit() => Scout.WriteCounts("game closing");

        /// <summary>Connector Reach check, plus a message naming the new floor.</summary>
        void OnFloorChanged(DUNGEON_FLOOR floor)
        {
            Log.Msg($"[AP] current floor -> {floor}");
            Checks.OnPlayerFloorChanged(floor);
            if (floor == DUNGEON_FLOOR.HOME_BASE)
                Messages.Show($"Archipelago test mode. {APState.UnlockCount} of {Floors.All.Count - 1} floors unlocked, checks {APState.CheckedCount}/{APData.Locations.Count}");
            else if (Floors.Get(floor) is FloorInfo info)
                Messages.Show(info.Kind == FloorKind.Connector ? $"{info.Label} (connector)" : info.Label);
        }

        /// <summary>Relics, coins, keys and heals only work inside a run, so they wait until then.
        /// One every 1.5 s so the popups stay readable.</summary>
        void TryApplyOneShots(DUNGEON_FLOOR floor)
        {
            if (Time.unscaledTime < _nextGrantTry) return;
            var game = GameHandler.INSTANCE;
            var player = game?.playerLiving;
            var gen = game?.currentWorldGenerator;
            if (player == null || Floors.Get(floor) == null || gen == null || !gen.hasFinishedGeneration) return;

            var name = APState.NextOneShot();
            if (name == null) return;
            _nextGrantTry = Time.unscaledTime + 1.5f;

            try
            {
                if (name.StartsWith(APData.RelicPrefix))
                {
                    var id = name.Substring(APData.RelicPrefix.Length).Trim();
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
                else if (name == APData.Coins)
                {
                    player.CurrentCash += 10;
                    Messages.Show("Received: 10 coins");
                }
                else if (name == APData.Key)
                {
                    player.CurrentKeys += 1;
                    Messages.Show("Received: a key");
                }
                else if (name == APData.Heal)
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
            APState.MarkOneShotApplied(); // also after a failure (logged above), so one bad item can't block the queue
        }
    }
}
