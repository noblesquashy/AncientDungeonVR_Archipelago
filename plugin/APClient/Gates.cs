using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>
    /// AP barriers, built on the game's own barrier objects:
    ///  - Main descent after a boss (CollapsedTransitionMultiplayerHelper, the co-op "wait for
    ///    the party" blocker): needs Progressive Depth >= tier of the current floor, since every
    ///    after-boss descent goes down exactly one tier.
    ///  - Connector gates (ConnectorGate.leadsTo = Entangled Thicket / Maggot Caves / Scorched
    ///    Archives): need that floor's Connector Key. The save-file unlock is ignored in AP mode.
    ///  - Side openings after a boss (SideOpeningTransitionBarrier) stay blocked while the
    ///    connector they lead to is locked.
    /// If the player still ends up on a floor they shouldn't reach, it is logged as a BREACH
    /// (test diagnostic, nothing else happens).
    /// </summary>
    public static class Gates
    {
        static float _lastRefuseMsg;

        public static bool MainDescentLocked()
        {
            if (!APClientMod.Enabled) return false;
            var info = Floors.Get(Checks.CurrentFloor());
            return info != null && info.Tier < 5 && APState.Depth < info.Tier;
        }

        public static string MainDescentHint()
        {
            var info = Floors.Get(Checks.CurrentFloor());
            int need = info?.Tier ?? 1;
            return $"Archipelago: descent sealed\nNeeds Progressive Depth {need} (have {APState.Depth})";
        }

        public static bool ConnectorLocked(DUNGEON_FLOOR connector)
            => APClientMod.Enabled && APData.ConnectorKeyItem.ContainsKey(connector) && !APState.HasConnectorKey(connector);

        public static void RefuseMessage(string text)
        {
            if (Time.unscaledTime - _lastRefuseMsg < 6f) return;
            _lastRefuseMsg = Time.unscaledTime;
            Messages.Show(text);
        }

        public static void ReportBreachIfLocked(FloorInfo entered)
        {
            int allowedTier = APState.Depth + 1;
            bool tooDeep = entered.Tier > allowedTier;
            bool lockedConnector = entered.Kind == FloorKind.Connector && !APState.HasConnectorKey(entered.Floor);
            if (tooDeep || lockedConnector)
            {
                APClientMod.Log.Warning($"[AP] BREACH: entered {entered.Floor} (tier {entered.Tier}) with depth={APState.Depth}, keys=[{APState.KeysSummary}]");
                Messages.Show($"(test) Barrier was bypassed into {entered.Label}");
            }
        }

        // ---------- per-frame upkeep (called ~2x per second) ----------

        static readonly HashSet<IntPtr> _blockedByUs = new();
        /// <summary>Which floor each descent helper was spawned on (helpers of floors above linger).</summary>
        public static readonly Dictionary<IntPtr, DUNGEON_FLOOR> HelperFloor = new();
        static readonly HashSet<IntPtr> _gatesOpenedByUs = new();

        public static void Tick()
        {
            if (!APClientMod.Enabled || GameHandler.INSTANCE == null) return;
            TickMainDescent();
            TickConnectorGates();
        }

        static void TickMainDescent()
        {
            bool locked = MainDescentLocked();
            var current = Checks.CurrentFloor();
            foreach (var helper in UnityEngine.Object.FindObjectsByType<CollapsedTransitionMultiplayerHelper>(FindObjectsSortMode.None))
            {
                var ptr = helper.Pointer;
                if (HelperFloor.TryGetValue(ptr, out var spawnedOn) && spawnedOn != current) continue;
                try
                {
                    if (locked)
                    {
                        if (_blockedByUs.Add(ptr))
                            APClientMod.Log.Msg($"[AP] sealing main descent (helper {ptr}) on {Checks.CurrentFloor()}");
                        helper.ToggleBlockers(true);
                        if (helper.multiplayerText != null) helper.multiplayerText.text = MainDescentHint();
                    }
                    else if (_blockedByUs.Remove(ptr))
                    {
                        APClientMod.Log.Msg($"[AP] unsealing main descent (helper {ptr})");
                        helper.ToggleBlockers(false);
                        if (helper.multiplayerText != null) helper.multiplayerText.text = "";
                        Messages.Show("The descent is open!");
                    }
                }
                catch (Exception e) { APClientMod.Log.Warning("[AP] main descent tick: " + e.Message); }
            }
            foreach (var handler in UnityEngine.Object.FindObjectsByType<CollapsedTransitionHandler>(FindObjectsSortMode.None))
            {
                try
                {
                    if (locked && handler.multiplayerBlocker != null && !handler.multiplayerBlocker.activeSelf)
                    {
                        APClientMod.Log.Msg("[AP] enabling CollapsedTransitionHandler.multiplayerBlocker");
                        handler.multiplayerBlocker.SetActive(true);
                    }
                }
                catch (Exception e) { APClientMod.Log.Warning("[AP] handler tick: " + e.Message); }
            }
        }

        static void TickConnectorGates()
        {
            foreach (var gate in UnityEngine.Object.FindObjectsByType<ConnectorGate>(FindObjectsSortMode.None))
            {
                try
                {
                    var to = gate.leadsTo;
                    if (!APData.ConnectorKeyItem.ContainsKey(to) || ConnectorLocked(to) || gate.IsOpen) continue;
                    if (_gatesOpenedByUs.Add(gate.Pointer))
                    {
                        APClientMod.Log.Msg($"[AP] key held for {to}: opening gate via ApplySaved(ALL_BROKEN={ConnectorGate.ALL_BROKEN})");
                        gate.ApplySaved(ConnectorGate.ALL_BROKEN);
                        Messages.Show($"{Floors.Label(to)} gate unlocked!");
                    }
                }
                catch (Exception e) { APClientMod.Log.Warning("[AP] gate tick: " + e.Message); }
            }
        }
    }

    // ---------- main descent ----------

    [HarmonyPatch(typeof(CollapsedTransitionMultiplayerHelper), nameof(CollapsedTransitionMultiplayerHelper.ToggleBlockers))]
    static class ToggleBlockersHook
    {
        static void Prefix(ref bool enable)
        {
            if (!enable && Gates.MainDescentLocked()) enable = true;
        }
    }

    [HarmonyPatch(typeof(CollapsedTransitionMultiplayerHelper), nameof(CollapsedTransitionMultiplayerHelper.EvaluatePartyGate))]
    static class EvaluatePartyGateHook
    {
        static void Postfix(ref bool __result, Il2CppTMPro.TextMeshPro pHintText)
        {
            if (!Gates.MainDescentLocked()) return;
            __result = false;
            if (pHintText != null) pHintText.text = Gates.MainDescentHint();
        }
    }

    // ---------- connector gates ----------

    [HarmonyPatch(typeof(ConnectorGate), nameof(ConnectorGate.IsGateUnlockedInSave))]
    static class GateUnlockedInSaveHook
    {
        static bool Prefix(DUNGEON_FLOOR connector, ref bool __result)
        {
            if (!APClientMod.Enabled || !APData.ConnectorKeyItem.ContainsKey(connector)) return true;
            __result = APState.HasConnectorKey(connector);
            return false;
        }
    }

    [HarmonyPatch(typeof(ConnectorGate), nameof(ConnectorGate.IsPieceOpenInSave))]
    static class PieceOpenInSaveHook
    {
        static bool Prefix(DUNGEON_FLOOR connector, ref bool __result)
        {
            if (!APClientMod.Enabled || !APData.ConnectorKeyItem.ContainsKey(connector)) return true;
            __result = APState.HasConnectorKey(connector);
            return false;
        }
    }

    static class GateRefusal
    {
        public static bool Allow(ConnectorGate gate, string via)
        {
            var to = gate.leadsTo;
            if (!Gates.ConnectorLocked(to)) return true;
            APClientMod.Log.Msg($"[AP] refused {via} on gate to {to} (no key)");
            try { gate.Refuse(gate.transform.position); } catch { }
            Gates.RefuseMessage($"{Floors.Label(to)} is sealed. Needs {APData.ConnectorKeyItem[to]}");
            return false;
        }
    }

    [HarmonyPatch(typeof(ConnectorGate), nameof(ConnectorGate.OpenPiece))]
    static class OpenPieceHook
    {
        static bool Prefix(ConnectorGate __instance) => GateRefusal.Allow(__instance, "OpenPiece");
    }

    [HarmonyPatch(typeof(ConnectorGate), nameof(ConnectorGate.RpcOpenPiece))]
    static class RpcOpenPieceHook
    {
        static bool Prefix(ConnectorGate __instance) => GateRefusal.Allow(__instance, "RpcOpenPiece");
    }

    [HarmonyPatch(typeof(ConnectorGate), nameof(ConnectorGate.TryKey))]
    static class TryKeyHook
    {
        static bool Prefix(ConnectorGate __instance, ref bool __result)
        {
            if (GateRefusal.Allow(__instance, "TryKey")) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(ConnectorGate), nameof(ConnectorGate.ApplySaved))]
    static class ApplySavedHook
    {
        static bool Prefix(ConnectorGate __instance, int saved)
        {
            if (!Gates.ConnectorLocked(__instance.leadsTo)) return true;
            APClientMod.Log.Msg($"[AP] blocked ApplySaved({saved}) on gate to {__instance.leadsTo} (no key)");
            return false;
        }
    }

    /// <summary>
    /// The game calls Refuse when the player pushes/hits a closed gate. That's the moment to explain why.
    /// </summary>
    [HarmonyPatch(typeof(ConnectorGate), nameof(ConnectorGate.Refuse))]
    static class RefuseHook
    {
        static void Postfix(ConnectorGate __instance)
        {
            try
            {
                var to = __instance.leadsTo;
                if (!Gates.ConnectorLocked(to)) return;
                APClientMod.Log.Msg($"[AP] gate refused player: {to} (no key)");
                Gates.RefuseMessage($"{Floors.Label(to)} is sealed. Needs {APData.ConnectorKeyItem[to]}");
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] RefuseHook: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(CollapsedTransitionMultiplayerHelper), nameof(CollapsedTransitionMultiplayerHelper.Spawned))]
    static class DescentHelperSpawnedHook
    {
        static void Postfix(CollapsedTransitionMultiplayerHelper __instance)
        {
            try
            {
                var floor = Checks.CurrentFloor();
                Gates.HelperFloor[__instance.Pointer] = floor;
                APClientMod.Log.Msg($"[AP] descent helper {__instance.Pointer} spawned on {floor}");
            }
            catch { }
        }
    }

    // ---------- side openings after a boss ----------

    [HarmonyPatch(typeof(SideOpeningTransitionBarrier), nameof(SideOpeningTransitionBarrier.SetBlocked))]
    static class SideOpeningHook
    {
        static void Prefix(SideOpeningTransitionBarrier __instance, ref bool pBlocked)
        {
            if (pBlocked || !APClientMod.Enabled) return;
            try
            {
                var target = __instance._targetFloor;
                if (target == null) return;
                var floor = target.worldGeneratorFloor;
                if (Gates.ConnectorLocked(floor))
                {
                    pBlocked = true;
                    if (__instance._hintText != null) __instance._hintText.text = $"Archipelago: needs {APData.ConnectorKeyItem[floor]}";
                }
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] SideOpeningHook: " + e.Message); }
        }
    }
}
