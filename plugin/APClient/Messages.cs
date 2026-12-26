using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>
    /// AP messages, drawn with the game's own message popup (GameHandler.ShowMessageInWorld,
    /// i.e. the WorldMessagePopup prefab), so font, colours and background stay the game's.
    /// User feedback 2026-12-25: keep the game's look, no other fonts; sit MessageAngle (30)
    /// degrees above the horizontal instead of at the game's usual popup spot; one at a time.
    /// How: while we call ShowMessageInWorld, a prefix on WorldMessagePopup.InitPopup raises the
    /// position the game picked to MessageAngle around the head (same distance and direction),
    /// and turns its facing vector by the same rotation. Settings live in
    /// UserData\MelonPreferences.cfg [ADVRArchipelago].
    /// </summary>
    public static class Messages
    {
        const float ShowSeconds = 4f;
        const float ShortSeconds = 2.5f;   // when a backlog builds up
        const float GapSeconds = 0.4f;

        static MelonPreferences_Entry<float> _angle;
        static readonly Queue<string> _pending = new();
        static float _nextShow;

        internal static bool OurCall;      // true while we are inside ShowMessageInWorld
        internal static bool InitSeen;
        static WorldMessagePopup _last;
        static Vector3 _lastPlaced;
        static float _checkAt;
        static bool _reported;

        public static void Init(MelonPreferences_Category cat)
        {
            _angle = cat.CreateEntry("MessageAngle", 30f, description: "Degrees above horizontal for AP messages (the game's own popup, raised).");
        }

        public static float Angle => _angle?.Value ?? 30f;

        public static void Show(string text)
        {
            APClientMod.Log.Msg("[AP] MSG " + text);
            if (_pending.Count < 50) _pending.Enqueue(text);
        }

        public static void Tick()
        {
            float now = Time.unscaledTime;
            ReportPlacementOnce(now);
            if (_pending.Count == 0 || now < _nextShow) return;
            var game = GameHandler.INSTANCE;
            if (game == null || Camera.main == null) return;

            var text = _pending.Dequeue();
            float secs = _pending.Count >= 2 ? ShortSeconds : ShowSeconds;
            OurCall = true;
            InitSeen = false;
            try { game.ShowMessageInWorld(text, secs); }
            catch (Exception e) { APClientMod.Log.Warning("[AP] ShowMessageInWorld failed: " + e.Message); }
            finally { OurCall = false; }
            if (!InitSeen) APClientMod.Log.Warning("[AP] message popup was not raised (InitPopup not called during ShowMessageInWorld)");
            _nextShow = now + secs + GapSeconds;
        }

        /// <summary>Same distance and compass direction from the head, but MessageAngle degrees up.
        /// Returns the raised position and the rotation that turns the old direction into the new one.</summary>
        static bool RaisedFrom(Vector3 position, out Vector3 raisedPos, out Quaternion turn)
        {
            raisedPos = position;
            turn = Quaternion.identity;
            var cam = Camera.main;
            if (cam == null) return false;
            var head = cam.transform.position;
            var v = position - head;
            float dist = v.magnitude;
            var flat = new Vector3(v.x, 0f, v.z);
            if (dist < 0.05f || flat.sqrMagnitude < 1e-4f) flat = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            flat.Normalize();
            if (dist < 0.05f) dist = 1.5f;
            float a = Angle * Mathf.Deg2Rad;
            var raised = (flat * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * dist;
            turn = Quaternion.FromToRotation(v.sqrMagnitude > 1e-6f ? v.normalized : flat, raised.normalized);
            raisedPos = head + raised;
            return true;
        }

        /// <summary>Called from the InitPopup prefix while OurCall is set.</summary>
        internal static void Raise(WorldMessagePopup popup, ref Vector3 position, ref Vector3 forward)
        {
            InitSeen = true;
            if (!RaisedFrom(position, out var raisedPos, out var turn)) return;
            position = raisedPos;
            forward = turn * forward;
            _ours.Add(popup);
            try { var cam = Camera.main; if (cam != null) _dist = Mathf.Clamp(Vector3.Distance(position, cam.transform.position), 0.8f, 3f); } catch { }
            _last = popup;
            _lastPlaced = position;
            _checkAt = Time.unscaledTime + 1f;
        }

        static readonly List<WorldMessagePopup> _ours = new();
        static float _dist = 1.5f;
        static float _yaw;
        static bool _yawSet;
        static readonly Dictionary<IntPtr, bool> _facesAway = new();

        /// <summary>The game's popup re-places itself every frame (0.3.0: it moved back to the usual spot),
        /// and turning it relative to its own rotation every frame made it spin (0.3.1: "freaks out when
        /// moving your head"). So we own its placement completely, after the game's Update: MessageAngle
        /// up, at the distance the game first chose, following head yaw smoothly, facing the head.</summary>
        public static void LateTick()
        {
            if (_ours.Count == 0) { _yawSet = false; return; }
            var cam = Camera.main;
            if (cam == null) return;
            var head = cam.transform;
            float headYaw = head.eulerAngles.y;
            if (!_yawSet) { _yaw = headYaw; _yawSet = true; }
            float diff = Mathf.DeltaAngle(_yaw, headYaw);
            if (Mathf.Abs(diff) > 70f) _yaw = headYaw;                                   // turned far away: snap
            else _yaw = Mathf.LerpAngle(_yaw, headYaw, Mathf.Clamp01(Time.unscaledDeltaTime * 3f)); // drift
            var dir = Quaternion.Euler(-Angle, _yaw, 0f) * Vector3.forward;
            var pos = head.position + dir * _dist;
            var away = Quaternion.LookRotation(pos - head.position, Vector3.up);
            var toward = Quaternion.LookRotation(head.position - pos, Vector3.up);
            for (int i = _ours.Count - 1; i >= 0; i--)
            {
                var p = _ours[i];
                try
                {
                    if (p == null || p.WasCollected || p.gameObject == null) { _ours.RemoveAt(i); continue; }
                    var t = p.transform;
                    // Keep the game's own facing convention, read once from where the game placed it.
                    if (!_facesAway.TryGetValue(p.Pointer, out var facesAway))
                    {
                        facesAway = Vector3.Dot(t.forward, t.position - head.position) >= 0f;
                        _facesAway[p.Pointer] = facesAway;
                        APClientMod.Log.Msg($"[AP] message popup faces {(facesAway ? "away from" : "towards")} the viewer");
                    }
                    t.SetPositionAndRotation(pos, facesAway ? away : toward);
                }
                catch { _ours.RemoveAt(i); }
            }
        }

        /// <summary>Test diagnostic: does the game's popup stay where we put it, or follow the head?</summary>
        static void ReportPlacementOnce(float now)
        {
            if (_reported || _last == null || now < _checkAt) return;
            _reported = true;
            try
            {
                var moved = Vector3.Distance(_last.transform.position, _lastPlaced);
                APClientMod.Log.Msg($"[AP] message popup placed at {_lastPlaced}, 1 s later at {_last.transform.position} (moved {moved:F2} m; placed by the plugin every frame since 0.3.2)");
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(WorldMessagePopup), nameof(WorldMessagePopup.InitPopup))]
    static class InitPopupHook
    {
        static void Prefix(WorldMessagePopup __instance, ref Vector3 position, ref Vector3 forward)
        {
            if (!Messages.OurCall) return;
            try { Messages.Raise(__instance, ref position, ref forward); }
            catch (Exception e) { APClientMod.Log.Warning("[AP] InitPopupHook: " + e.Message); }
        }
    }
}
