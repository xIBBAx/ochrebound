using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game
{
    /// <summary>
    /// The picture is composed for 16:9 to 21:9 (25 Nov 2026, the live audit D-14: at 4:3 the frame sliced the printer
    /// and the King at the opening and lost the Queen at the bakery). On a narrower or wider screen the main camera draws
    /// the nearest composed shape, centred, and the rest is the page's own dark bars (#120c09), as the web page does with
    /// its canvas. Installed by itself in every scene; a no-op when the screen is already in range (the web page sizes
    /// its canvas to the same range, so there it never acts).
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class AspectClamp : MonoBehaviour
    {
        public const float MinAspect = 16f / 9f, MaxAspect = 21f / 9f;
        static readonly Color Bars = new Color(0x12 / 255f, 0x0c / 255f, 0x09 / 255f, 1f);
        Camera bars; int lastW, lastH; Camera lastMain;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindFirstObjectByType<AspectClamp>() != null) return;
            var go = new GameObject("Aspect clamp (16:9 to 21:9)");
            DontDestroyOnLoad(go);
            go.AddComponent<AspectClamp>();
        }

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            Apply(true);
        }

        void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
        void OnSceneLoaded(Scene s, LoadSceneMode m) => Apply(true);
        void Update() => Apply(false);
        void LateUpdate() => Apply(false);

        void Apply(bool force)
        {
            var main = Camera.main;
            if (main == null)
            {
                if (bars != null) bars.enabled = false;
                lastMain = null;
                return;
            }
            if (!force && Screen.width == lastW && Screen.height == lastH && main == lastMain) return;
            lastW = Screen.width; lastH = Screen.height; lastMain = main;
            float a = Screen.width / (float)Mathf.Max(1, Screen.height);
            Rect r = new Rect(0f, 0f, 1f, 1f);
            if (a < MinAspect - 1e-3f) { float h = a / MinAspect; r = new Rect(0f, (1f - h) * 0.5f, 1f, h); }
            else if (a > MaxAspect + 1e-3f) { float w = MaxAspect / a; r = new Rect((1f - w) * 0.5f, 0f, w, 1f); }
            main.rect = r;
            bool clamp = r.width < 1f || r.height < 1f;
            if (clamp && bars == null)
            {   // the bars: a camera that draws nothing and clears the whole screen, under the main one
                var go = new GameObject("Aspect bars"); go.transform.SetParent(transform, false);
                bars = go.AddComponent<Camera>();
                bars.cullingMask = 0; bars.clearFlags = CameraClearFlags.SolidColor; bars.backgroundColor = Bars;
                bars.orthographic = true; bars.depth = main.depth - 10f; bars.useOcclusionCulling = false;
                var data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = false; data.renderShadows = false; data.antialiasing = AntialiasingMode.None;
            }
            if (bars != null)
            {
                bars.depth = main.depth - 10f;
                bars.enabled = clamp;
            }
        }
    }
}
