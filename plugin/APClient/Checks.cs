using System;
using HarmonyLib;
using Il2Cpp;

namespace ADVRArchipelago
{
    /// <summary>Location checks: reaching a floor, killing its boss, its first relic pickups.</summary>
    public static class Checks
    {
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

        public static DUNGEON_FLOOR CurrentFloor()
        {
            var game = GameHandler.INSTANCE;
            return game == null ? DUNGEON_FLOOR.NONE : game.currentFloor;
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
                if (Gates.MainDescentLocked()) Messages.Show($"The way down is sealed: needs Progressive Depth {info?.Tier} (have {APState.Depth})");
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] BossDeathHook: " + e); }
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
                var floor = Checks.CurrentFloor();
                var relic = __instance.rolledItem?.id ?? "?";
                var info = Floors.Get(floor);
                APClientMod.Log.Msg($"[AP] relic picked up: {relic} on {floor}");
                if (info == null) return;
                int n = APState.NextRelicNumber(floor);
                if (n <= APData.RelicChecksPerFloor) Checks.Send(APData.RelicName(floor, n));
            }
            catch (Exception e) { APClientMod.Log.Error("[AP] RelicPickupHook: " + e); }
        }
    }
}
