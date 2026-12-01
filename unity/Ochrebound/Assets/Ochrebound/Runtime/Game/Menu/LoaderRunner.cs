using Ochrebound.Core.Performance;
using Ochrebound.Game.Performance;
using UnityEngine;
using UnityEngine.UI;

namespace Ochrebound.Game.Menu
{
    /// <summary>
    /// The loading runner on the desktop (owner, 29 Nov 2026: identical to the web page's .run): the ink silhouette's sprint
    /// strip (Resources/Menu/runner.png, 12 drawings, tools/art/shadow_spinner.py) shown one drawing at a time through
    /// RawImage.uvRect on unscaled time, at half the strip's pixel size (retina-sharp at 1080p); under Reduced Motion or the
    /// Eco tier her low ready crouch (runner_ready.png), still. Its numbers come from Resources/Menu/runner.json, the same
    /// file the page is checked against. No allocation per frame (uvRect and texture only change when they differ).
    /// </summary>
    public sealed class LoaderRunner
    {
        [System.Serializable] sealed class Info { public int frame_w = 124, frame_h = 112, frames = 12; public float cycle_s = 0.62f; }

        public RectTransform Rt { get; private set; }
        RawImage img; Texture2D strip, ready; int frames; float cycle, t;
        float lastAlpha = -1f; bool lastStill; int lastFrame = -1; Vector2 lastPos = new Vector2(float.NaN, float.NaN);

        public static bool Still => SettingsService.Current.ReducedMotion || PerformanceGovernor.ActiveTier == QualityTier.Eco;

        /// <summary>A runner under <paramref name="parent"/>, or null (with a warning) if its art is not in the build.</summary>
        public static LoaderRunner Create(Transform parent, string name)
        {
            var strip = Resources.Load<Texture2D>("Menu/runner");
            var ready = Resources.Load<Texture2D>("Menu/runner_ready");
            var json = Resources.Load<TextAsset>("Menu/runner");
            if (strip == null || ready == null || json == null)
            {
                Debug.LogWarning("[Ochrebound] Resources/Menu/runner (png, json) or runner_ready is missing: the loading line runs without its runner");
                return null;
            }
            var info = JsonUtility.FromJson<Info>(json.text);
            if (info.frames < 1 || info.cycle_s <= 0f) { Debug.LogWarning("[Ochrebound] Resources/Menu/runner.json is unreadable: no runner"); return null; }
            var r = new LoaderRunner { strip = strip, ready = ready, frames = info.frames, cycle = info.cycle_s };
            r.img = MenuUi.Raw(parent, name, strip, new Color(1f, 1f, 1f, 0f));
            r.img.uvRect = new Rect(0f, 0f, 1f / info.frames, 1f);
            r.Rt = (RectTransform)r.img.transform;
            r.Rt.sizeDelta = new Vector2(info.frame_w * 0.5f, info.frame_h * 0.5f);
            return r;
        }

        /// <summary>Advance on unscaled time; <paramref name="alpha"/> 0..1; <paramref name="pos"/> its anchored position.</summary>
        public void Tick(float dt, float alpha, Vector2 pos)
        {
            if (Mathf.Abs(alpha - lastAlpha) > 1e-4f) { lastAlpha = alpha; img.color = new Color(1f, 1f, 1f, alpha); }
            if (alpha <= 0f) return;
            if ((pos - lastPos).sqrMagnitude > 1e-4f || float.IsNaN(lastPos.x)) { lastPos = pos; Rt.anchoredPosition = pos; }
            bool still = Still;
            if (still)
            {
                if (!lastStill || lastFrame != -2) { lastStill = true; lastFrame = -2; img.texture = ready; img.uvRect = new Rect(0f, 0f, 1f, 1f); }
                return;
            }
            t = (t + dt) % cycle;
            int f = Mathf.Min(frames - 1, (int)(t / cycle * frames));
            if (lastStill || f != lastFrame)
            {
                lastStill = false; lastFrame = f;
                img.texture = strip;
                img.uvRect = new Rect((float)f / frames, 0f, 1f / frames, 1f);
            }
        }
    }
}
