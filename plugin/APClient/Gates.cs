using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>
    /// AP barriers. Every floor and connector except the start floor has its own unlock item
    /// ("Infested Dungeon Floor", "Maggot Caves Connector" ...); each way into a floor is shut
    /// while that floor is locked. The ways in, all built on the game's own barrier objects:
    ///  - Drops (holes after a boss, the end of a connector; every floor entry is a drop):
    ///    CollapsedTransitionMultiplayerHelper, the co-op "wait for the party" blocker, one per hole.
    ///    Its target floor comes from the game: WorldGeneratorEvolved.WayDownTargetAt(helper position).
    ///    Each hole is sealed on its own, so a floor with two ways down can have one open, one shut.
    ///  - Connector gates (ConnectorGate.leadsTo): the save-file unlock is replaced by the AP unlock.
    ///  - Side openings after a boss (SideOpeningTransitionBarrier._targetFloor).
    ///  - The 15% "early Maggot Caves inside the Gatehouse" rule has no gate; it only fires when the
    ///    save says the gate is open, so StartNewRunHook makes gatesOpen follow the AP unlocks.
    /// If the player still ends up on a locked floor, it is logged as a BREACH (test diagnostic).
    /// </summary>
    public static class Gates
    {
        static float _lastRefuseMsg;
        static readonly DUNGEON_FLOOR[] None = new DUNGEON_FLOOR[0];

        public static bool Locked(DUNGEON_FLOOR floor)
            => APClientMod.Enabled && Floors.Get(floor) != null && !APState.HasUnlock(floor);

        public static DUNGEON_FLOOR[] DropTargets() => Floors.Get(Checks.CurrentFloor())?.DropsTo ?? None;

        /// <summary>Fallback for a hole whose target the game didn't tell us: every drop target of the current floor is locked.</summary>
        public static bool DescentLocked()
        {
            if (!APClientMod.Enabled) return false;
            var t = DropTargets();
            return t.Length > 0 && t.All(Locked);
        }

        public static string NeedsText(IEnumerable<DUNGEON_FLOOR> floors) => "Needs " + string.Join(" or ", floors.Select(Floors.UnlockItem));

        public static void RefuseMessage(string text)
        {
            if (Time.unscaledTime - _lastRefuseMsg < 6f) return;
            _lastRefuseMsg = Time.unscaledTime;
            Messages.Show(text);
        }

        public static void ReportBreachIfLocked(FloorInfo entered)
        {
            if (!Locked(entered.Floor)) return;
            APClientMod.Log.Warning($"[AP] BREACH: entered {entered.Floor} without {entered.UnlockItem}; unlocked=[{APState.UnlocksSummary}]");
            Messages.Show($"(test) Barrier was bypassed into {entered.Label}");
        }

        // ---------- holes: which floor each one leads to ----------

        /// <summary>Which floor each descent helper was spawned on (helpers of floors above linger).</summary>
        public static readonly Dictionary<IntPtr, DUNGEON_FLOOR> HelperFloor = new();
        static readonly Dictionary<IntPtr, DUNGEON_FLOOR> _helperTarget = new();
        static readonly HashSet<IntPtr> _targetUnknownLogged = new();

        /// <summary>The floor this hole leads to, asked from the game; NONE if it can't tell (yet).</summary>
        public static DUNGEON_FLOOR TargetOf(CollapsedTransitionMultiplayerHelper helper)
        {
            var ptr = helper.Pointer;
            if (_helperTarget.TryGetValue(ptr, out var known)) return known;
            var pos = helper.transform.position;
            var t = ResolveWayDown(pos);
            if (Floors.Get(t) != null)
            {
                _helperTarget[ptr] = t;
                APClientMod.Log.Msg($"[AP] way down at {pos} leads to {t}");
            }
            else if (_targetUnknownLogged.Add(ptr))
                APClientMod.Log.Warning($"[AP] way down at {pos}: target unknown, falling back to the current floor's drops [{string.Join(", ", DropTargets())}]");
            return t;
        }

        static DUNGEON_FLOOR ResolveWayDown(Vector3 pos)
        {
            var tried = new List<WorldGeneratorEvolved>();
            void Add(WorldGeneratorEvolved g) { if (g != null && !tried.Any(x => x.Pointer == g.Pointer)) tried.Add(g); }
            try { Add(WorldGeneratorEvolved.GetGeneratorAtRealPosAndHeight(pos)); } catch { }
            try { Add(WorldGeneratorEvolved.GetGeneratorAtRealPos(pos)); } catch { }
            var game = GameHandler.INSTANCE;
            try { Add(game?.currentWorldGenerator); } catch { }
            try
            {
                var list = game?.worldGeneratorList;
                if (list != null) for (int i = 0; i < list.Count; i++) Add(list[i]);
            }
            catch { }
            foreach (var g in tried)
            {
                try
                {
                    var t = g.WayDownTargetAt(pos);
                    if (Floors.Get(t) != null) return t;
                }
                catch { }
            }
            return DUNGEON_FLOOR.NONE;
        }

        /// <summary>Should this hole be shut right now?</summary>
        public static bool HelperLocked(CollapsedTransitionMultiplayerHelper helper)
        {
            if (!APClientMod.Enabled) return false;
            var t = TargetOf(helper);
            if (Floors.Get(t) != null) return Locked(t);
            if (HelperFloor.TryGetValue(helper.Pointer, out var on) && on != Checks.CurrentFloor()) return false;
            return DescentLocked();
        }

        public static string HelperNeeds(CollapsedTransitionMultiplayerHelper helper)
        {
            var t = TargetOf(helper);
            return Floors.Get(t) != null ? NeedsText(new[] { t }) : NeedsText(DropTargets().Where(Locked));
        }

        // ---------- per-frame upkeep (called ~2x per second) ----------

        static readonly HashSet<IntPtr> _blockedByUs = new();
        static readonly HashSet<IntPtr> _gatesOpenedByUs = new();

        public static void Tick()
        {
            if (!APClientMod.Enabled || GameHandler.INSTANCE == null) return;
            TickMainDescent();
            TickConnectorGates();
            TickSideOpenings();
        }

        static void TickSideOpenings()
        {
            foreach (var kv in SideOpeningHook.Held.ToList())
            {
                try
                {
                    var barrier = kv.Value;
                    var target = barrier?._targetFloor;
                    if (barrier == null || target == null) { SideOpeningHook.Held.Remove(kv.Key); continue; }
                    var floor = target.worldGeneratorFloor;
                    if (Locked(floor)) continue;
                    SideOpeningHook.Held.Remove(kv.Key);
                    barrier.SetBlocked(false);
                    if (barrier._hintText != null) barrier._hintText.text = "";
                    APClientMod.Log.Msg($"[AP] released side opening to {floor}");
                    Messages.Show($"The way to {Floors.Label(floor)} is open!");
                }
                catch (Exception e) { SideOpeningHook.Held.Remove(kv.Key); APClientMod.Log.Warning("[AP] side opening tick: " + e.Message); }
            }
        }

        static void TickMainDescent()
        {
            foreach (var helper in UnityEngine.Object.FindObjectsByType<CollapsedTransitionMultiplayerHelper>(FindObjectsSortMode.None))
            {
                var ptr = helper.Pointer;
                try
                {
                    bool locked = HelperLocked(helper);
                    var t = TargetOf(helper);
                    var label = Floors.Get(t) != null ? Floors.Label(t) : "the next floor";
                    if (locked)
                    {
                        if (_blockedByUs.Add(ptr))
                        {
                            APClientMod.Log.Msg($"[AP] SEALED way down to {t} (helper {ptr}) on {Checks.CurrentFloor()}");
                            Messages.Show($"The way down to {label} is sealed. {HelperNeeds(helper)}");
                        }
                        helper.ToggleBlockers(true);
                        if (helper.multiplayerText != null) helper.multiplayerText.text = "Archipelago: sealed\n" + HelperNeeds(helper);
                    }
                    else if (_blockedByUs.Remove(ptr))
                    {
                        APClientMod.Log.Msg($"[AP] unsealing way down to {t} (helper {ptr})");
                        helper.ToggleBlockers(false);
                        if (helper.multiplayerText != null) helper.multiplayerText.text = "";
                        Messages.Show($"The way down to {label} is open!");
                    }
                }
                catch (Exception e) { APClientMod.Log.Warning("[AP] descent tick: " + e.Message); }
            }
        }

        static void TickConnectorGates()
        {
            foreach (var gate in UnityEngine.Object.FindObjectsByType<ConnectorGate>(FindObjectsSortMode.None))
            {
                try
                {
                    var to = gate.leadsTo;
                    if (Floors.Get(to) == null || Locked(to) || gate.IsOpen) continue;
                    if (_gatesOpenedByUs.Add(gate.Pointer))
                    {
                        APClientMod.Log.Msg($"[AP] {Floors.UnlockItem(to)} held: opening gate via ApplySaved(ALL_BROKEN={ConnectorGate.ALL_BROKEN})");
                        gate.ApplySaved(ConnectorGate.ALL_BROKEN);
                        Messages.Show($"{Floors.Label(to)} gate unlocked!");
                    }
                }
                catch (Exception e) { APClientMod.Log.Warning("[AP] gate tick: " + e.Message); }
            }
        }
    }

    // ---------- run start: the save's open gates follow the AP unlocks ----------

    [HarmonyPatch(typeof(RunRouteSession), nameof(RunRouteSession.StartNewRun))]
    static class StartNewRunHook
    {
        static void Prefix(WorldGraphUnlockState pUnlocks)
        {
            if (!APClientMod.Enabled || pUnlocks?.gatesOpen == null) return;
            try
            {
                foreach (var f in Floors.All)
                {
                    if (f.Floor == Floors.StartFloor) continue;
                    if (Gates.Locked(f.Floor)) pUnlocks.gatesOpen.Remove(f.Floor);
                    else if (f.Kind == FloorKind.Connector) pUnlocks.gatesOpen.Add(f.Floor);
                }
                var open = new List<string>();
                foreach (var f in Floors.All) if (pUnlocks.gatesOpen.Contains(f.Floor)) open.Add(f.Floor.ToString());
                APClientMod.Log.Msg($"[AP] run start: gatesOpen set to [{string.Join(", ", open)}]");
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] StartNewRunHook: " + e.Message); }
        }
    }

    // ---------- main descent ----------

    [HarmonyPatch(typeof(CollapsedTransitionMultiplayerHelper), nameof(CollapsedTransitionMultiplayerHelper.ToggleBlockers))]
    static class ToggleBlockersHook
    {
        static void Prefix(CollapsedTransitionMultiplayerHelper __instance, ref bool enable)
        {
            try { if (!enable && Gates.HelperLocked(__instance)) enable = true; }
            catch (Exception e) { APClientMod.Log.Warning("[AP] ToggleBlockersHook: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(CollapsedTransitionMultiplayerHelper), nameof(CollapsedTransitionMultiplayerHelper.EvaluatePartyGate))]
    static class EvaluatePartyGateHook
    {
        /// <summary>The party gate of an after-boss area stays shut only if every hole in that area is sealed;
        /// with one hole open and one sealed, the sealed one is held shut by ToggleBlockersHook.</summary>
        static void Postfix(ref bool __result, WorldGeneratorEvolved pFloor, RoomCreator.RoomFile pAfterBossRoom, Il2CppTMPro.TextMeshPro pHintText)
        {
            if (!__result || !APClientMod.Enabled || pFloor == null || pAfterBossRoom == null) return;
            try
            {
                var inRoom = UnityEngine.Object.FindObjectsByType<CollapsedTransitionMultiplayerHelper>(FindObjectsSortMode.None)
                    .Where(h => pFloor.IsInRoomBounds(h.transform.position, pAfterBossRoom)).ToList();
                if (inRoom.Count == 0 || !inRoom.All(Gates.HelperLocked)) return;
                __result = false;
                if (pHintText != null) pHintText.text = "Archipelago: sealed\n" + Gates.HelperNeeds(inRoom[0]);
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] EvaluatePartyGateHook: " + e.Message); }
        }
    }

    // ---------- connector gates ----------

    [HarmonyPatch(typeof(ConnectorGate), nameof(ConnectorGate.IsGateUnlockedInSave))]
    static class GateUnlockedInSaveHook
    {
        static bool Prefix(DUNGEON_FLOOR connector, ref bool __result)
        {
            if (!APClientMod.Enabled || Floors.Get(connector) == null) return true;
            __result = APState.HasUnlock(connector);
            return false;
        }
    }

    [HarmonyPatch(typeof(ConnectorGate), nameof(ConnectorGate.IsPieceOpenInSave))]
    static class PieceOpenInSaveHook
    {
        static bool Prefix(DUNGEON_FLOOR connector, ref bool __result)
        {
            if (!APClientMod.Enabled || Floors.Get(connector) == null) return true;
            __result = APState.HasUnlock(connector);
            return false;
        }
    }

    static class GateRefusal
    {
        public static bool Allow(ConnectorGate gate, string via)
        {
            var to = gate.leadsTo;
            if (!Gates.Locked(to)) return true;
            APClientMod.Log.Msg($"[AP] refused {via} on gate to {to} (locked)");
            try { gate.Refuse(gate.transform.position); } catch { }
            Gates.RefuseMessage($"{Floors.Label(to)} is sealed. {Gates.NeedsText(new[] { to })}");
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
            if (!Gates.Locked(__instance.leadsTo)) return true;
            APClientMod.Log.Msg($"[AP] blocked ApplySaved({saved}) on gate to {__instance.leadsTo} (locked)");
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
                if (!Gates.Locked(to)) return;
                APClientMod.Log.Msg($"[AP] gate refused player: {to} (locked)");
                Gates.RefuseMessage($"{Floors.Label(to)} is sealed. {Gates.NeedsText(new[] { to })}");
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
                APClientMod.Log.Msg($"[AP] descent helper {__instance.Pointer} spawned on {floor} at {__instance.transform.position}");
                Gates.TargetOf(__instance);
            }
            catch { }
        }
    }

    // ---------- side openings after a boss ----------

    [HarmonyPatch(typeof(SideOpeningTransitionBarrier), nameof(SideOpeningTransitionBarrier.SetBlocked))]
    static class SideOpeningHook
    {
        /// <summary>Side-opening barriers the plugin is holding shut. Released in Gates.TickSideOpenings
        /// once the floor is unlocked: the game stops calling SetBlocked when its gate opens, so a
        /// barrier forced shut would otherwise stay shut (bug found in the 0.2.0 test).</summary>
        public static readonly Dictionary<IntPtr, SideOpeningTransitionBarrier> Held = new();

        static void Prefix(SideOpeningTransitionBarrier __instance, ref bool pBlocked)
        {
            if (pBlocked || !APClientMod.Enabled) return;
            try
            {
                var target = __instance._targetFloor;
                if (target == null) return;
                var floor = target.worldGeneratorFloor;
                if (!Gates.Locked(floor)) return;
                // With a connector gate in front, the locked gate blocks the way, as in the normal game.
                // Forcing the barrier too only put a red wall (and its text) hidden behind the gate.
                if (__instance._connectorGate != null) return;
                pBlocked = true;
                if (!Held.ContainsKey(__instance.Pointer))
                {
                    Held[__instance.Pointer] = __instance;
                    APClientMod.Log.Msg($"[AP] SEALED side opening to {floor}");
                }
                if (__instance._hintText != null) __instance._hintText.text = "Archipelago: " + Gates.NeedsText(new[] { floor });
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] SideOpeningHook: " + e.Message); }
        }
    }

    /// <summary>Logs where each connector gate leads (test diagnostic: is there a gate to the Whispering Rooms?).</summary>
    [HarmonyPatch(typeof(ConnectorGate), nameof(ConnectorGate.Spawned))]
    static class GateSpawnedHook
    {
        static void Postfix(ConnectorGate __instance)
        {
            try { APClientMod.Log.Msg($"[AP] connector gate spawned on {Checks.CurrentFloor()}: leads to {__instance.leadsTo} at {__instance.transform.position}"); }
            catch { }
        }
    }
}
