using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;

namespace ADVRArchipelago
{
    /// <summary>
    /// Test diagnostics: logs calls to the game methods around floor transitions and gates,
    /// so one play session shows which of them fire, in what order, with which arguments.
    /// Logs the first 8 calls of each method, then every 100th.
    /// </summary>
    public static class Probe
    {
        static readonly (Type type, string[] methods)[] Targets =
        {
            (typeof(CollapsedTransitionMultiplayerHelper), new[] { "Spawned", "ToggleBlockers", "LockAsBlockedPath", "Rpc_DisableTransition", "OnEnteredFirstRoom", "SealWayToWhisperingRooms", "EvaluatePartyGate", "LockTransitionsForFloor" }),
            (typeof(CollapsedTransitionHandler), new[] { "Start", "EnableTotallyCollapsedPart", "OutliveFloorAbove" }),
            (typeof(SideOpeningTransitionBarrier), new[] { "Spawn", "SetBlocked", "OnEnteredFirstRoom", "LockAsBlockedPath", "OnHostCommittedToSideOpening" }),
            (typeof(ConnectorGate), new[] { "Spawned", "ApplySaved", "OpenPiece", "RpcOpenPiece", "TryKey", "Refuse", "SwapLocks" }),
            (typeof(WorldGeneratorEvolved), new[] { "AttachNextDungeonAndGenerate", "AttachBySide", "LeaveConnectorFromHost", "LeaveConnector", "WatchConnectorEnd", "OpenArenaHole", "StartGatherAtArenaHole", "StartGatherAtSideOpening", "AttachPoiFloorFromHost" }),
            (typeof(BossRoom), new[] { "RpcGenerateNextDungeons", "BossDeathEvent", "OnBossSpawnedNetwork" }),
            (typeof(RunRouteSession), new[] { "RecordFloorEntered", "StartNewRun", "Restore" }),
        };

        static readonly Dictionary<string, int> _counts = new();

        public static void Install(HarmonyLib.Harmony harmony)
        {
            var postfix = new HarmonyMethod(typeof(Probe).GetMethod(nameof(Postfix), BindingFlags.Static | BindingFlags.NonPublic));
            int ok = 0;
            foreach (var (type, names) in Targets)
            {
                foreach (var name in names)
                {
                    var methods = AccessTools.GetDeclaredMethods(type).Where(m => m.Name == name).ToList();
                    if (methods.Count == 0) { APClientMod.Log.Warning($"[AP] probe: {type.Name}.{name} not found"); continue; }
                    foreach (var m in methods)
                    {
                        try { harmony.Patch(m, postfix: postfix); ok++; }
                        catch (Exception e) { APClientMod.Log.Warning($"[AP] probe: can't patch {type.Name}.{name}: {e.Message}"); }
                    }
                }
            }
            APClientMod.Log.Msg($"[AP] probe installed on {ok} methods");
        }

        static void Postfix(MethodBase __originalMethod, object[] __args)
        {
            try
            {
                var key = __originalMethod.DeclaringType?.Name + "." + __originalMethod.Name;
                _counts.TryGetValue(key, out var n);
                _counts[key] = ++n;
                if (n > 8 && n % 100 != 0) return;
                var args = __args == null ? "" : string.Join(", ", __args.Select(Describe));
                APClientMod.Log.Msg($"[AP] probe #{n} {key}({args}) floor={Checks.CurrentFloor()}");
            }
            catch { }
        }

        static string Describe(object a)
        {
            try
            {
                return a switch
                {
                    null => "null",
                    WorldGeneratorEvolved w => "gen:" + w.worldGeneratorFloor,
                    UnityEngine.Object o => o.GetType().Name,
                    string s => "\"" + (s.Length > 40 ? s.Substring(0, 40) + "…" : s) + "\"",
                    _ => a.ToString(),
                };
            }
            catch { return "?"; }
        }
    }
}
