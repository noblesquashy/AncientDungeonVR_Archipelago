using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>
    /// AP message feed: our own world-space text, separate from the game's popups.
    /// - Sits HudAngle degrees above the horizontal, in the direction the player faces
    ///   (follows head yaw lazily, ignores head pitch, so looking up at it doesn't push it away).
    /// - Queued: at most MaxLines visible, each for LineSeconds; extra messages wait their turn,
    ///   and a "+N more" line shows the backlog.
    /// Falls back to GameHandler.ShowMessageInWorld if the text object can't be built.
    /// Position/size are tweakable in UserData\MelonPreferences.cfg [ADVRArchipelago].
    /// </summary>
    public static class Messages
    {
        const int MaxLines = 4;
        const float LineSeconds = 6f;
        const float StaggerSeconds = 0.75f;

        static MelonPreferences_Entry<float> _angle, _distance, _fontSize;

        static readonly Queue<string> _pending = new();
        static readonly List<(string text, float until)> _visible = new();
        static float _nextAdmit;

        static GameObject _go;
        static TextMeshPro _tmp;
        static float _yaw;
        static bool _buildFailed;
        static float _nextBuildTry;
        static string _shownText;

        public static void Init(MelonPreferences_Category cat)
        {
            _angle = cat.CreateEntry("HudAngle", 45f, description: "Degrees above horizontal for the AP message feed.");
            _distance = cat.CreateEntry("HudDistance", 1.3f, description: "Metres from the head to the AP message feed.");
            _fontSize = cat.CreateEntry("HudFontSize", 0.45f, description: "Font size of the AP message feed.");
        }

        public static void Show(string text)
        {
            APClientMod.Log.Msg("[AP] MSG " + text);
            if (_pending.Count < 50) _pending.Enqueue(text);
        }

        public static void Tick()
        {
            float now = Time.unscaledTime;

            _visible.RemoveAll(v => v.until <= now);
            if (_pending.Count > 0 && _visible.Count < MaxLines && now >= _nextAdmit)
            {
                _visible.Add((_pending.Dequeue(), now + LineSeconds));
                _nextAdmit = now + StaggerSeconds;
            }

            var cam = Camera.main;
            if (cam == null) return;
            if (!EnsureBuilt())
            {
                FallbackTick();
                return;
            }

            var lines = _visible.Select(v => v.text).ToList();
            if (_pending.Count > 0) lines.Add($"<size=70%>(+{_pending.Count} more)</size>");
            var text = string.Join("\n", lines);
            if (text != _shownText)
            {
                _shownText = text;
                _tmp.text = text;
            }
            _go.SetActive(lines.Count > 0);
            if (lines.Count > 0) Place(cam.transform);
        }

        static void Place(Transform head)
        {
            float headYaw = head.eulerAngles.y;
            float diff = Mathf.DeltaAngle(_yaw, headYaw);
            // Lazy follow: snap when far off, drift when close.
            if (Mathf.Abs(diff) > 60f) _yaw = headYaw;
            else _yaw = Mathf.LerpAngle(_yaw, headYaw, Time.unscaledDeltaTime * 2f);

            var dir = Quaternion.Euler(-_angle.Value, _yaw, 0f) * Vector3.forward;
            var pos = head.position + dir * _distance.Value;
            _go.transform.position = pos;
            _go.transform.rotation = Quaternion.LookRotation(pos - head.position, Vector3.up);
        }

        static bool EnsureBuilt()
        {
            if (_tmp != null && _go != null) return true;
            if (_buildFailed || Time.unscaledTime < _nextBuildTry) return false;
            _nextBuildTry = Time.unscaledTime + 2f;
            try
            {
                TMP_FontAsset font = null;
                try { font = TMP_Settings.defaultFontAsset; } catch { }
                if (font == null)
                {
                    foreach (var t in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
                        if (t.font != null) { font = t.font; break; }
                }
                if (font == null) return false; // no TMP text in the scene yet, retry later

                _go = new GameObject("ADVRArchipelago_MessageFeed");
                UnityEngine.Object.DontDestroyOnLoad(_go);
                _tmp = _go.AddComponent<TextMeshPro>();
                _tmp.font = font;
                _tmp.fontSize = _fontSize.Value;
                _tmp.alignment = TextAlignmentOptions.Center;
                _tmp.richText = true;
                _tmp.color = new Color(1f, 0.85f, 0.4f, 1f);
                _tmp.rectTransform.sizeDelta = new Vector2(1.6f, 0.8f);
                try { _tmp.outlineWidth = 0.2f; _tmp.outlineColor = new Color32(0, 0, 0, 255); } catch { }
                var overlay = Shader.Find("TextMeshPro/Distance Field Overlay");
                if (overlay != null)
                {
                    _tmp.fontMaterial.shader = overlay; // draw on top of walls/ceilings
                    APClientMod.Log.Msg("[AP] message feed using overlay shader");
                }
                else APClientMod.Log.Msg("[AP] message feed: overlay shader not found, text can hide behind geometry");
                APClientMod.Log.Msg($"[AP] message feed built (font {font.name})");
                return true;
            }
            catch (Exception e)
            {
                _buildFailed = true;
                APClientMod.Log.Error("[AP] message feed build failed, using game popups instead: " + e);
                return false;
            }
        }

        static float _nextFallback;
        static void FallbackTick()
        {
            if (!_buildFailed || _visible.Count == 0 || Time.unscaledTime < _nextFallback) return;
            var game = GameHandler.INSTANCE;
            if (game == null) return;
            try { game.ShowMessageInWorld("AP: " + _visible[0].text, 4f); } catch { }
            _visible.RemoveAt(0);
            _nextFallback = Time.unscaledTime + 4.5f;
        }
    }
}
