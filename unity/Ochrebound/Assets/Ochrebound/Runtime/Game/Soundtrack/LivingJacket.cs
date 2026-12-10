using Ochrebound.Core.Soundtrack;
using Ochrebound.Game.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace Ochrebound.Game.Soundtrack
{
    /// <summary>
    /// A soundtrack jacket on show, alive (Resources/Shaders/OchreLivingJacket): the printed jacket at once, then, as its
    /// layers land, the picture with depth in it, sparks and smoke between its planes and its lights breathing with the
    /// music, the lettering floating in front. Two sheets, so one jacket turns into the next. Reduced Motion, and the Eco
    /// tier, keep the printed jacket still.
    /// </summary>
    public sealed class LivingJacket
    {
        sealed class Sheet { public RectTransform Rt; public RawImage Img; public Material Mat; public SoundtrackTrack Track; public bool Pic, Depth, Type; public float Live; }

        /// <summary>The air of each jacket: its sparks' colour and amount, its smoke's, and which way they drift.</summary>
        static (Color spark, Color smoke, Vector2 rise) Air(string id) => id switch
        {
            "menu" => (new Color(1f, 0.84f, 0.54f, 0.50f), new Color(0.92f, 0.82f, 0.66f, 0.62f), new Vector2(0.030f, 0.030f)),
            "street" => (new Color(1f, 0.78f, 0.42f, 0.62f), new Color(0.82f, 0.58f, 0.32f, 0.42f), new Vector2(0.085f, 0.050f)),
            "night" => (new Color(1f, 0.64f, 0.24f, 0.55f), new Color(0.30f, 0.42f, 0.78f, 0.60f), new Vector2(0.012f, 0.060f)),
            "citadel" => (new Color(1f, 0.86f, 0.70f, 0.42f), new Color(0.95f, 0.84f, 0.80f, 0.60f), new Vector2(-0.070f, 0.018f)),
            "arch" => (new Color(1f, 0.60f, 0.18f, 1.00f), new Color(0.62f, 0.26f, 0.10f, 0.46f), new Vector2(0.004f, 0.140f)),
            "guide" => (new Color(1f, 0.86f, 0.60f, 0.40f), new Color(0.82f, 0.70f, 0.52f, 0.26f), new Vector2(0.014f, 0.022f)),
            "lofi" => (new Color(1f, 0.74f, 0.42f, 0.34f), new Color(0.52f, 0.50f, 0.62f, 0.34f), new Vector2(0.006f, 0.045f)),
            _ => (new Color(1f, 0.56f, 0.18f, 0.90f), new Color(0.84f, 0.58f, 0.32f, 0.50f), new Vector2(0.030f, 0.100f)),
        };

        static readonly int LookId = Shader.PropertyToID("_Look"), LiveId = Shader.PropertyToID("_Live"), BeatId = Shader.PropertyToID("_Beat"), ClockId = Shader.PropertyToID("_Clock"),
            SparkId = Shader.PropertyToID("_Spark"), SmokeId = Shader.PropertyToID("_Smoke"), RiseId = Shader.PropertyToID("_Rise"), DepthId = Shader.PropertyToID("_Depth"), TypeId = Shader.PropertyToID("_Type"), FoilId = Shader.PropertyToID("_Foil");

        public readonly RectTransform Rt;
        readonly SoundFolioArt art;
        readonly Sheet a, b;
        Sheet front, back;
        float turn = 1f;
        Vector2 look; Vector4 beat;
        static Texture2D flat, clear;

        /// <summary>QA: how alive the front sheet is (0 the printed jacket .. 1), and whose it is.</summary>
        public float Live => front.Live;
        public SoundtrackTrack Showing => front.Track;

        public LivingJacket(RectTransform rt, SoundFolioArt art)
        {
            Rt = rt; this.art = art;
            a = Make("Jacket A"); b = Make("Jacket B"); front = a; back = b;
        }

        Sheet Make(string name)
        {
            var img = MenuUi.Raw(Rt, name, null, new Color(1f, 1f, 1f, 0f)); MenuUi.Stretch((RectTransform)img.transform);
            return new Sheet { Rt = (RectTransform)img.transform, Img = img };
        }

        static Texture2D One(Color c) { var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave }; t.SetPixel(0, 0, c); t.Apply(false, true); return t; }

        public void Show(SoundtrackTrack t, Texture printed)
        {
            if (front.Track == t) return;
            (front, back) = (back, front);
            var s = front; s.Track = t; s.Pic = s.Depth = s.Type = false; s.Live = 0f; turn = back.Track == null ? 1f : 0f;
            s.Img.transform.SetAsLastSibling();
            s.Img.texture = printed; s.Img.material = null; s.Img.color = new Color(1f, 1f, 1f, 0f);
            if (s.Mat == null)
            {
                var sh = Shader.Find("Ochrebound/UI/LivingJacket");
                if (sh == null || !sh.isSupported) { Debug.LogWarning("[Ochrebound] sound folio: the living jacket shader is not here; the jackets stay still"); return; }
                s.Mat = new Material(sh) { name = "Living jacket (" + s.Img.name + ")", hideFlags = HideFlags.HideAndDontSave };
            }
            if (flat == null) { flat = One(new Color(0.5f, 0f, 0f, 1f)); clear = One(Color.clear); }
            var (spark, smoke, rise) = Air(t.Id);
            s.Mat.SetColor(SparkId, spark); s.Mat.SetColor(SmokeId, smoke); s.Mat.SetVector(RiseId, rise); s.Mat.SetTexture(DepthId, flat); s.Mat.SetTexture(TypeId, clear); s.Mat.SetFloat(LiveId, 0f);
            string stem = "jackets/" + t.Catalog.ToLowerInvariant().Replace('-', '_'); Texture2D pic = null;
            void Whole()
            {   // the three layers together are the printed jacket exactly: the change-over cannot be seen
                if (s.Track != t || !s.Pic || !s.Depth || !s.Type || s.Img == null) return;
                s.Img.texture = pic; s.Img.material = s.Mat;
            }
            art.Ask(stem + "_art.jpg", x => { if (s.Track != t) return; pic = x; s.Pic = true; Whole(); });
            art.Ask(stem + "_depth.png", x => { if (s.Track != t) return; s.Mat.SetTexture(DepthId, x); s.Depth = true; Whole(); });
            art.Ask(stem + "_type.png", x => { if (s.Track != t) return; s.Mat.SetTexture(TypeId, x); s.Type = true; Whole(); });
        }

        /// <param name="lean">where the visitor is looking, -1..1 each way</param>
        public void Tick(float dt, float clock, Vector2 lean, float low, float mid, float high, float all, bool still, float reach)
        {
            turn = Mathf.MoveTowards(turn, 1f, dt / 0.5f);
            float e = MenuUi.Ease(turn); Alpha(front, e); Alpha(back, front.Track != null && turn < 1f ? 1f : 0f);
            if (turn >= 1f && back.Track != null) { back.Track = null; back.Img.texture = null; back.Img.material = null; }
            var sway = new Vector2(Mathf.Sin(clock * 0.31f), Mathf.Sin(clock * 0.23f + 1.1f) * 0.7f) * 0.45f;
            look = Vector2.Lerp(look, (lean + sway) * 0.026f * reach, 1f - Mathf.Exp(-dt * 3.2f));
            beat = Vector4.Lerp(beat, new Vector4(low, mid, high, all), 1f - Mathf.Exp(-dt * 12f));
            Drive(front, dt, clock, still); if (back.Track != null) Drive(back, dt, clock, still);
        }

        void Drive(Sheet s, float dt, float clock, bool still)
        {
            if (s.Mat == null || s.Img.material != s.Mat) return;
            s.Live = Mathf.MoveTowards(s.Live, still ? 0f : 1f, dt / 1.2f);
            s.Mat.SetFloat(LiveId, MenuUi.Ease(s.Live)); s.Mat.SetVector(LookId, look); s.Mat.SetVector(BeatId, beat); s.Mat.SetFloat(ClockId, Mathf.Repeat(clock, 3600f)); s.Mat.SetFloat(FoilId, 0.6f);
        }

        static void Alpha(Sheet s, float v) { var c = s.Img.color; float want = s.Img.texture != null ? v : 0f; if (c.a != want) { c.a = want; s.Img.color = c; } }

        public void LetGo()
        {
            foreach (var s in new[] { a, b }) { s.Track = null; s.Img.texture = null; s.Img.material = null; s.Img.color = new Color(1f, 1f, 1f, 0f); s.Live = 0f; }
            turn = 1f;
        }

        public void Dispose() { LetGo(); foreach (var s in new[] { a, b }) if (s.Mat != null) Object.Destroy(s.Mat); }
    }
}
