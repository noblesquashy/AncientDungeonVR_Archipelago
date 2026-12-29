using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>
    /// AP messages, drawn with the game's own message popup (GameHandler.ShowMessageInWorld, the
    /// WorldMessagePopup prefab), so font, colours and background stay the game's. User feedback
    /// 2026-12-25: keep the game's look, no other fonts; sit MessageAngle (20; 25 until 2026-12-27) degrees
    /// above the horizontal instead of at the game's usual spot; one message at a time. Traps stay up twice as
    /// long (user, 2026-12-27).
    ///
    /// How: Tick shows queued messages one by one. The InitPopup prefix marks the popups we opened.
    /// The game re-places its popup every frame (0.3.0: it slid back to the usual spot), and turning
    /// it relative to its own rotation each frame made it spin (0.3.1). So LateTick, after the game's
    /// Update, sets our popups' position and rotation outright: MessageAngle up, at the distance the
    /// game first chose, following head yaw smoothly, facing the head.
    /// The angle lives in UserData\MelonPreferences.cfg [ADVRArchipelago].
    ///
    /// Notices (user, 2026-12-28: blocked, refused, connection, DeathLink messages "appear directly in front
    /// of the user like messages appear normal in the game", so they don't get ignored as another check): the
    /// game's own popup left where the game puts it, straight ahead, shown at once beside the raised AP
    /// messages (each call opens its own popup), one notice at a time, 1.5 times as long; the same notice
    /// again within 5 s (a locked relic grabbed three times) shows once. Notices go first (user, 2026-12-28:
    /// system messages, errors, DeathLink and locked items "should take priority"): while one is waiting or on
    /// screen, the next AP message waits.
    /// </summary>
    public static class Messages
    {
        const float ShowSeconds = 4f;
        const float ShortSeconds = 2.5f;   // when a backlog builds up
        const float GapSeconds = 0.4f;
        const float YawFollowPerSecond = 3f;
        const float YawSnapDegrees = 70f;  // head turned further than this: jump instead of drifting

        static MelonPreferences_Entry<float> _angle;
        static readonly Queue<(string text, float factor)> _pending = new();
        static float _nextShow;

        internal static bool OurCall;      // true while we are inside ShowMessageInWorld
        static bool _initSeen;

        static readonly List<WorldMessagePopup> _ours = new();
        static float _dist = 1.5f;
        static float _yaw;
        static bool _yawSet;
        static bool? _facesAway;           // the prefab's facing convention, read from the first popup

        /// <summary>Creates the MessageAngle setting.</summary>
        public static void Init(MelonPreferences_Category cat)
        {
            _angle = cat.CreateEntry("MessageAngle", 20f, description: "Degrees above horizontal for AP messages (the game's own popup, raised).");
        }

        static float Angle => _angle?.Value ?? 20f;

        /// <summary>Queues a message (and logs it); shown one at a time, for factor times the usual time.</summary>
        public static void Show(string text, float factor = 1f)
        {
            APClientMod.Log.Msg("[AP] MSG " + text);
            if (_pending.Count < 50) _pending.Enqueue((text, factor));
        }

        /// <summary>A trap's message: a notice (ahead of any queued AP messages; user, 2026-12-28: traps go first
        /// like the other important things), twice the usual time on screen. Two traps in a row both show.</summary>
        public static void ShowTrap(string text) => Notice(text, 2f, dedupe: false);

        static readonly Queue<(string text, float factor)> _notices = new();
        static float _nextNotice;
        static string _lastNotice;
        static float _lastNoticeAt = -100f;

        /// <summary>Something the player must not miss: straight ahead at the game's own spot, ahead of the queued
        /// AP messages. Main thread.</summary>
        public static void Notice(string text, float factor = 1.5f, bool dedupe = true)
        {
            float now = Time.unscaledTime;
            if (dedupe && text == _lastNotice && now - _lastNoticeAt < 5f) return;
            _lastNotice = text;
            _lastNoticeAt = now;
            APClientMod.Log.Msg("[AP] MSG (notice) " + text);
            if (_notices.Count < 20) _notices.Enqueue((text, factor));
        }

        /// <summary>Every frame: opens the next queued message once the previous one is done.</summary>
        public static void Tick()
        {
            float now = Time.unscaledTime;
            if (_notices.Count == 0 && _pending.Count == 0) return;
            var game = GameHandler.INSTANCE;
            if (game == null || Camera.main == null) return;
            if (_notices.Count > 0 && now >= _nextNotice)
            {
                var (note, f) = _notices.Dequeue();
                float noteSecs = ShowSeconds * f;
                try { game.ShowMessageInWorld(note, noteSecs); } // not OurCall: the game places it
                catch (Exception e) { APClientMod.Log.Warning("[AP] ShowMessageInWorld failed: " + e.Message); }
                _nextNotice = now + noteSecs + GapSeconds;
            }
            if (_pending.Count == 0 || now < _nextShow || _notices.Count > 0 || now < _nextNotice) return;

            var (text, factor) = _pending.Dequeue();
            float secs = (_pending.Count >= 2 ? ShortSeconds : ShowSeconds) * factor;
            OurCall = true;
            _initSeen = false;
            try { game.ShowMessageInWorld(text, secs); }
            catch (Exception e) { APClientMod.Log.Warning("[AP] ShowMessageInWorld failed: " + e.Message); }
            finally { OurCall = false; }
            if (!_initSeen) APClientMod.Log.Warning("[AP] message popup not taken over (InitPopup not called during ShowMessageInWorld)");
            _nextShow = now + secs + GapSeconds;
        }

        /// <summary>Called from the InitPopup prefix while OurCall is set. Raises the first frame's
        /// placement too, so the popup doesn't flash at the usual spot before LateTick runs.</summary>
        internal static void TakeOver(WorldMessagePopup popup, ref Vector3 position, ref Vector3 forward)
        {
            _initSeen = true;
            var cam = Camera.main;
            if (cam == null) return;
            var head = cam.transform.position;
            var v = position - head;
            float dist = v.magnitude;
            var flat = new Vector3(v.x, 0f, v.z);
            if (dist < 0.05f || flat.sqrMagnitude < 1e-4f) flat = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            flat.Normalize();
            if (dist < 0.05f) dist = 1.5f;

            // Same distance and compass direction from the head, MessageAngle degrees up.
            float a = Angle * Mathf.Deg2Rad;
            var raised = (flat * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * dist;
            forward = Quaternion.FromToRotation(v.sqrMagnitude > 1e-6f ? v.normalized : flat, raised.normalized) * forward;
            position = head + raised;

            _ours.Add(popup);
            _dist = Mathf.Clamp(dist, 0.8f, 3f);
        }

        /// <summary>Every frame, after the game: places our popups MessageAngle up, facing the head.</summary>
        public static void LateTick()
        {
            if (_ours.Count == 0) { _yawSet = false; return; }
            var cam = Camera.main;
            if (cam == null) return;
            var head = cam.transform;
            float headYaw = head.eulerAngles.y;
            if (!_yawSet) { _yaw = headYaw; _yawSet = true; }
            if (Mathf.Abs(Mathf.DeltaAngle(_yaw, headYaw)) > YawSnapDegrees) _yaw = headYaw;
            else _yaw = Mathf.LerpAngle(_yaw, headYaw, Mathf.Clamp01(Time.unscaledDeltaTime * YawFollowPerSecond));

            var pos = head.position + Quaternion.Euler(-Angle, _yaw, 0f) * Vector3.forward * _dist;
            var away = Quaternion.LookRotation(pos - head.position, Vector3.up);
            var toward = Quaternion.LookRotation(head.position - pos, Vector3.up);
            for (int i = _ours.Count - 1; i >= 0; i--)
            {
                var p = _ours[i];
                try
                {
                    if (p == null || p.WasCollected || p.gameObject == null) { _ours.RemoveAt(i); continue; }
                    var t = p.transform;
                    if (_facesAway == null)
                    {
                        _facesAway = Vector3.Dot(t.forward, t.position - head.position) >= 0f;
                        APClientMod.Log.Msg($"[AP] message popup faces {(_facesAway.Value ? "away from" : "towards")} the viewer");
                    }
                    t.SetPositionAndRotation(pos, _facesAway.Value ? away : toward);
                }
                catch { _ours.RemoveAt(i); }
            }
        }
    }

    /// <summary>Takes over the popups we open (the game opens its own too).</summary>
    [HarmonyPatch(typeof(WorldMessagePopup), nameof(WorldMessagePopup.InitPopup))]
    static class InitPopupHook
    {
        static void Prefix(WorldMessagePopup __instance, ref Vector3 position, ref Vector3 forward)
        {
            if (!Messages.OurCall) return;
            try { Messages.TakeOver(__instance, ref position, ref forward); }
            catch (Exception e) { APClientMod.Log.Warning("[AP] InitPopupHook: " + e.Message); }
        }
    }
}
