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
    /// Game objects are tracked by their native pointer; the tables are cleared at each run start,
    /// so a pointer the game reuses for a new object can't inherit an old object's state.
    /// </summary>
    public static class Gates
    {
        static float _lastRefuseMsg;

        /// <summary>True if AP mode is on and this run floor has no unlock yet.</summary>
        public static bool Locked(DUNGEON_FLOOR floor)
            => APClientMod.Enabled && Floors.Get(floor) != null && !APState.HasUnlock(floor);

        /// <summary>Floors the current floor's holes can lead to.</summary>
        public static DUNGEON_FLOOR[] DropTargets() => Floors.Get(Checks.CurrentFloor())?.DropsTo ?? Array.Empty<DUNGEON_FLOOR>();

        /// <summary>Fallback for a hole whose target the game didn't tell us: every drop target of the current floor is locked.</summary>
        public static bool DescentLocked()
        {
            if (!APClientMod.Enabled) return false;
            var t = DropTargets();
            return t.Length > 0 && t.All(Locked);
        }

        /// <summary>"Needs X Floor or Y Floor", for messages and hint texts.</summary>
        public static string NeedsText(IEnumerable<DUNGEON_FLOOR> floors) => "Needs " + string.Join(" or ", floors.Select(Floors.UnlockItem));

        /// <summary>"X is sealed. Needs X Floor", at most once every 6 s (the game refuses repeatedly while pushed).</summary>
        public static void SealedMessage(DUNGEON_FLOOR to)
        {
            if (Time.unscaledTime - _lastRefuseMsg < 6f) return;
            _lastRefuseMsg = Time.unscaledTime;
            Messages.Show($"{Floors.Label(to)} is sealed. {NeedsText(new[] { to })}");
        }

        /// <summary>Forget every tracked game object (called at run start).</summary>
        public static void ForgetObjects()
        {
            HelperFloor.Clear();
            _helperTarget.Clear();
            _targetUnknownLogged.Clear();
            _blockedByUs.Clear();
            _gatesOpenedByUs.Clear();
            SideOpeningHook.Held.Clear();
        }

        /// <summary>Test diagnostic: warns if the player got onto a locked floor anyway.</summary>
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

        /// <summary>Asks each floor generator near the hole where it leads.</summary>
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

        /// <summary>The unlock item(s) this hole is waiting for.</summary>
        public static string HelperNeeds(CollapsedTransitionMultiplayerHelper helper)
        {
            var t = TargetOf(helper);
            return Floors.Get(t) != null ? NeedsText(new[] { t }) : NeedsText(DropTargets().Where(Locked));
        }

        // ---------- per-frame upkeep (called ~2x per second) ----------

        static readonly HashSet<IntPtr> _blockedByUs = new();
        static readonly HashSet<IntPtr> _gatesOpenedByUs = new();

        /// <summary>Twice a second: seal or open holes, gates and side openings as unlocks arrive.</summary>
        public static void Tick()
        {
            if (!APClientMod.Enabled || GameHandler.INSTANCE == null) return;
            TickMainDescent();
            TickConnectorGates();
            TickSideOpenings();
        }

        /// <summary>Releases side openings held shut once their floor is unlocked.</summary>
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

        /// <summary>Seals each hole whose target is locked, and reopens it when the unlock arrives.</summary>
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
                        var needs = HelperNeeds(helper);
                        if (_blockedByUs.Add(ptr))
                        {
                            APClientMod.Log.Msg($"[AP] SEALED way down to {t} (helper {ptr}) on {Checks.CurrentFloor()}");
                            Messages.Show($"The way down to {label} is sealed. {needs}");
                        }
                        helper.ToggleBlockers(true); // re-asserted every tick: the game re-opens it on its own
                        if (helper.multiplayerText != null) helper.multiplayerText.text = "Archipelago: sealed\n" + needs;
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

        /// <summary>Opens connector gates whose unlock has arrived.</summary>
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

    /// <summary>Run start: forget old objects, and make the save's open gates match the AP unlocks.</summary>
    [HarmonyPatch(typeof(RunRouteSession), nameof(RunRouteSession.StartNewRun))]
    static class StartNewRunHook
    {
        static void Prefix(WorldGraphUnlockState pUnlocks)
        {
            if (!APClientMod.Enabled) return;
            Gates.ForgetObjects();
            if (pUnlocks?.gatesOpen == null) return;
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

    /// <summary>Remembers which floor each hole was spawned on (holes of the floor above linger).</summary>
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

    /// <summary>Keeps a sealed hole shut when the game tries to open it.</summary>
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

    /// <summary>The save's gate unlocks are replaced by the AP unlocks (both questions the game asks).</summary>
    static class SaveUnlockOverride
    {
        public static bool Prefix(DUNGEON_FLOOR connector, ref bool __result)
        {
            if (!APClientMod.Enabled || Floors.Get(connector) == null) return true;
            __result = APState.HasUnlock(connector);
            return false;
        }
    }

    [HarmonyPatch(typeof(ConnectorGate), nameof(ConnectorGate.IsGateUnlockedInSave))]
    static class GateUnlockedInSaveHook
    {
        static bool Prefix(DUNGEON_FLOOR connector, ref bool __result) => SaveUnlockOverride.Prefix(connector, ref __result);
    }

    [HarmonyPatch(typeof(ConnectorGate), nameof(ConnectorGate.IsPieceOpenInSave))]
    static class PieceOpenInSaveHook
    {
        static bool Prefix(DUNGEON_FLOOR connector, ref bool __result) => SaveUnlockOverride.Prefix(connector, ref __result);
    }

    /// <summary>Stops a locked gate from opening by any route; Refuse plays the game's own
    /// "no" feedback, and RefuseHook then explains why.</summary>
    static class GateRefusal
    {
        public static bool Allow(ConnectorGate gate, string via)
        {
            var to = gate.leadsTo;
            if (!Gates.Locked(to)) return true;
            APClientMod.Log.Msg($"[AP] refused {via} on gate to {to} (locked)");
            try { gate.Refuse(gate.transform.position); }
            catch { Gates.SealedMessage(to); }
            return false;
        }
    }

    /// <summary>Gate opening routes, each refused while the floor is locked.</summary>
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

    /// <summary>Using a key on a locked gate fails.</summary>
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

    /// <summary>Stops the save's opened state from opening a locked gate.</summary>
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
                Gates.SealedMessage(to);
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] RefuseHook: " + e.Message); }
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
}
