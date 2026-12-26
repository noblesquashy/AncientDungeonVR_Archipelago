using System;
using System.Collections.Generic;
using System.IO;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace ADVRArchipelago
{
    /// <summary>
    /// AP logo relics (test): the relic's 3D model is hidden and the official 2D Archipelago icon
    /// (Resources/ap_icon.png, embedded; CC BY-NC 4.0, credit in the release readme) floats in its
    /// place, always facing the player. User decision 2026-12-26: use the 2D logo in place of a 3D
    /// one for now, and never generated art. The relic stays grabbable; grabbing it shows its real
    /// name (Checks.RelicPickupHook). Which relics: Ghosts decides per relic id (LogoRelicPercent).
    /// </summary>
    public static class Logos
    {
        const string ChildName = "AP Logo";
        const float SizeMeters = 0.22f;

        static Sprite _sprite;
        static bool _loadFailed;
        static readonly Dictionary<IntPtr, Transform> _logos = new(); // relic -> logo object

        /// <summary>The icon as a sprite, loaded once from the embedded PNG.</summary>
        static Sprite GetSprite()
        {
            if (_sprite != null || _loadFailed) return _sprite;
            try
            {
                using var s = typeof(Logos).Assembly.GetManifestResourceStream("ap_icon.png");
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (!ImageConversion.LoadImage(tex, new Il2CppStructArray<byte>(ms.ToArray()), false))
                    throw new Exception("LoadImage returned false");
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                _sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width / SizeMeters);
                _sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
                APClientMod.Log.Msg($"[AP] logo loaded ({tex.width}x{tex.height})");
            }
            catch (Exception e)
            {
                _loadFailed = true;
                APClientMod.Log.Error("[AP] logo load failed: " + e);
            }
            return _sprite;
        }

        public static bool Has(ItemUpgrade relic) => _logos.ContainsKey(relic.Pointer);

        /// <summary>Hides the relic's model and shows the logo. Cheap when already applied.</summary>
        public static void Apply(ItemUpgrade relic)
        {
            var creator = relic.Creator;
            var model = creator != null ? creator.transform : relic.transform;
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
                if (r.enabled) r.enabled = false;

            if (_logos.TryGetValue(relic.Pointer, out var existing) && existing != null) return;
            var sprite = GetSprite();
            if (sprite == null) return;

            var go = new GameObject(ChildName);
            go.transform.SetParent(model, false);
            var mesh = creator?.Filter?.sharedMesh;
            go.transform.localPosition = mesh != null ? mesh.bounds.center : Vector3.zero;
            var s = model.lossyScale.x;
            go.transform.localScale = Vector3.one * (Mathf.Abs(s) > 1e-4f ? 1f / s : 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (sr.sharedMaterial == null || !sr.sharedMaterial.shader.isSupported)
            {
                var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
                if (shader != null) sr.sharedMaterial = new Material(shader);
            }
            _logos[relic.Pointer] = go.transform;
            APClientMod.Log.Msg($"[AP] logo on {Ghosts.Describe(relic)} (shader {sr.sharedMaterial?.shader?.name ?? "none"})");
        }

        /// <summary>Back to the relic's own model (the relic re-rolled into a non-logo relic).</summary>
        public static void Remove(ItemUpgrade relic)
        {
            if (_logos.TryGetValue(relic.Pointer, out var logo) && logo != null) UnityEngine.Object.Destroy(logo.gameObject);
            _logos.Remove(relic.Pointer);
            var model = relic.Creator != null ? relic.Creator.transform : relic.transform;
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>()) r.enabled = true;
            APClientMod.Log.Msg($"[AP] logo removed from {Ghosts.Describe(relic)}");
        }

        /// <summary>Forgets relics that no longer exist.</summary>
        public static void Forget(HashSet<IntPtr> alive)
        {
            var gone = new List<IntPtr>();
            foreach (var k in _logos.Keys) if (!alive.Contains(k)) gone.Add(k);
            foreach (var k in gone) _logos.Remove(k);
        }

        /// <summary>Every frame, after the game moved things: turn each logo to face the player.</summary>
        public static void LateTick()
        {
            if (_logos.Count == 0) return;
            var cam = Camera.main;
            if (cam == null) return;
            var eye = cam.transform.position;
            foreach (var logo in _logos.Values)
            {
                try
                {
                    if (logo == null) continue;
                    var away = logo.position - eye;
                    if (away.sqrMagnitude > 1e-6f) logo.rotation = Quaternion.LookRotation(away, Vector3.up);
                }
                catch { }
            }
        }
    }
}
