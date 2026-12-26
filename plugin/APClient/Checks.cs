using System;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>Location checks: reaching a floor, killing its boss, its first relic pickups.</summary>
    public static class Checks
    {
        /// <summary>Sends a location check once, with a message; also completes the goal.</summary>
        public static void Send(string location)
        {
            if (!APState.Check(location)) return;
            Messages.Show($"Check: {location}");
            if (location == APData.GoalLocation && !APState.GoalDone)
            {
                APState.GoalDone = true;
                Messages.Show("GOAL COMPLETE! The Beast is slain.");
            }
        }

        /// <summary>The game's current floor. Inside a connector this stays the floor the connector
        /// hangs off (the game never "enters" a connector): use PlayerFloor for connectors.</summary>
        public static DUNGEON_FLOOR CurrentFloor()
        {
            var game = GameHandler.INSTANCE;
            return game == null ? DUNGEON_FLOOR.NONE : game.currentFloor;
        }

        /// <summary>Floor at a world position, connector-aware: a connector if the position lies in a
        /// connector's rooms, else the game's current floor.</summary>
        static DUNGEON_FLOOR FloorAt(Vector3 position)
        {
            try
            {
                var g = WorldGeneratorEvolved.GetGeneratorAtRealPosAndHeight(position) ?? WorldGeneratorEvolved.GetGeneratorAtRealPos(position);
                if (g != null && Floors.Get(g.worldGeneratorFloor)?.Kind == FloorKind.Connector) return g.worldGeneratorFloor;
            }
            catch { }
            return CurrentFloor();
        }

        /// <summary>Where the local player is, connector-aware.</summary>
        public static DUNGEON_FLOOR PlayerFloor()
        {
            var player = GameHandler.INSTANCE?.playerLiving;
            if (player == null) return CurrentFloor();
            return FloorAt(player.transform.position);
        }

        /// <summary>Connectors are never "entered" by the game (no RecordFloorEntered), so their
        /// Reach check fires when the player's position is first inside one.</summary>
        public static void OnPlayerFloorChanged(DUNGEON_FLOOR floor)
        {
            var info = Floors.Get(floor);
            if (info == null || info.Kind != FloorKind.Connector) return;
            APClientMod.Log.Msg($"[AP] floor entered: {floor} (connector, by position)");
            Gates.ReportBreachIfLocked(info);
            Send(APData.ReachName(floor));
        }
    }

    [HarmonyPatch(typeof(RunRouteSession), nameof(RunRouteSession.RecordFloorEntered))]
    static class FloorEnteredHook
    {
        static void Postfix(DUNGEON_FLOOR pFloor)
        {
            if (!APClientMod.Enabled) return;
            try
            {
                APClientMod.Log.Msg($"[AP] floor entered: {pFloor}");
                var info = Floors.Get(pFloor);
                if (info == null) return;
                Gates.ReportBreachIfLocked(info);
                if (pFloor != Floors.StartFloor) Checks.Send(APData.ReachName(pFloor));
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] FloorEnteredHook: " + e); }
        }
    }

    [HarmonyPatch(typeof(BossRoom), nameof(BossRoom.BossDeathEvent))]
    static class BossDeathHook
    {
        static void Postfix()
        {
            if (!APClientMod.Enabled) return;
            try
            {
                var floor = Checks.CurrentFloor();
                APClientMod.Log.Msg($"[AP] boss died on {floor}");
                var info = Floors.Get(floor);
                if (info != null && info.HasBoss) Checks.Send(APData.BossName(floor));
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] BossDeathHook: " + e); }
        }
    }

    /// <summary>The goal: The Beast's last stage dies. BossDeathEvent may not fire for it
    /// (OnBossSpawnedNetwork never did for The Beast), so it gets its own hook.</summary>
    [HarmonyPatch(typeof(BossBeastStage3), nameof(BossBeastStage3.BossBeastStage3_DeathEvent))]
    static class BeastDeathHook
    {
        static void Postfix()
        {
            if (!APClientMod.Enabled) return;
            try
            {
                APClientMod.Log.Msg("[AP] The Beast died (stage 3)");
                Checks.Send(APData.GoalLocation);
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] BeastDeathHook: " + e); }
        }
    }

    [HarmonyPatch(typeof(ItemUpgrade), nameof(ItemUpgrade.PickUpUpgrade))]
    static class RelicPickupHook
    {
        static void Postfix(ItemUpgrade __instance)
        {
            if (!APClientMod.Enabled) return;
            try
            {
                // Where the player stands: inside a connector the relic's own position reads as the
                // parent floor (fresh-save test, 2026-12-25).
                var floor = Checks.PlayerFloor();
                var relic = __instance.rolledItem?.id ?? "?";
                string name;
                try { name = __instance.GetLocalizedName(); } catch { name = "?"; }
                var info = Floors.Get(floor);
                APClientMod.Log.Msg($"[AP] relic picked up: {relic} \"{name}\" on {floor}");
                if (Ghosts.IsGhost(__instance)) { APClientMod.Log.Warning("[AP] a ghost relic was picked up anyway"); return; }
                // Names the relic itself, so a test can tell which relic sent the floor's check.
                Messages.Show($"Grabbed relic: {name}"); // id only in the log (user, 2026-12-26)
                if (info == null) return;
                int n = APState.NextRelicNumber(floor);
                if (n <= APData.RelicChecksPerFloor) Checks.Send(APData.RelicName(floor, n));
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] RelicPickupHook: " + e); }
        }
    }
}
