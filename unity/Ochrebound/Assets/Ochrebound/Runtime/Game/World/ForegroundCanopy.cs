using System.Collections.Generic;
using Ochrebound.Core.Performance;
using Ochrebound.Game.Performance;
using Ochrebound.Game.Menu;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The near canopy (9 Dec 2026): sunlit vines and branches hanging into the top of the street frame on the foreground
    /// plane (Plane L5, 1.22x the street's speed), so the street reads as a stage seen past something close to the eye.
    ///
    /// What the owner already turned down shapes it (2 Dec 2026, HeroFrameBuilder.RetiredFramingLeaf): near-black,
    /// lens-blurred cut-outs carried across the bridge arcade at the bottom of the frame read as smudges. So these hang only
    /// from the top edge, never lower than a quarter of the frame (the walking lane, the doors, the stalls and every
    /// interactable stay clear), they are painted in the street's own sunlit values, they are opaque paint (never a
    /// see-through veil), and never more than one is in view.
    ///
    /// They are lit sprites on the plates' own material, so the hours, the dusk and the night light them like the vines
    /// painted on the walls behind. Depth of field is a defocus by mip level (the plates' existing mip-bias path, so it is
    /// the same on WebGL as in the editor): sharp on Eco and Laptop Cool, soft on Balanced, softer on Painterly High. The
    /// High Parapet hides them with the rest of the street planes (VistaOverlookZone collects L5's renderers on Start; these
    /// are made before that). Nothing is allocated per frame; there is no Update.
    /// </summary>
    public sealed class ForegroundCanopy : MonoBehaviour
    {
        public static ForegroundCanopy Instance { get; private set; }
        /// <summary>QA: how many canopy pieces hang on the foreground plane, and the defocus (mip levels) they are drawn at.</summary>
        public static int Pieces => Instance != null ? Instance.pieces.Count : 0;
        public static float Defocus => Instance != null ? Instance.defocus : 0f;

        /// <summary>One piece: its texture (Resources/Foreground), where its top-left sits on the plane (x in metres along the
        /// street, its top on the frame's top edge plus Lift), its width in metres, and a mirror for variety.</summary>
        struct Piece { public string Tex; public float X, Width, Lift; public bool Flip; }

        // the street frame's top edge in the foreground plane's own space (camera y 3.807, ortho 3.807, plane offset y 0.8375 at
        // factor -0.22: the plane sits at y 0 when the camera is on the street)
        const float FrameTop = 7.614f;
        // a piece's painted part may reach this far down the frame and no further (the doors' lintels sit lower)
        public const float MaxDrop = 0.26f;
        /// <summary>The street frame's height in metres (orthographic size 3.806867, both halves).</summary>
        public const float FrameHeight = 2f * 3.806867f;
        /// <summary>QA: the widest piece (metres); a piece's height is its texture's aspect times this.</summary>
        public static float WidestPiece { get { float w = 0f; foreach (var p in Layout) w = Mathf.Max(w, p.Width); return w; } }
        /// <summary>QA: every texture the layout hangs (Resources/Foreground names).</summary>
        public static string[] Textures { get { var t = new string[Layout.Length]; for (int i = 0; i < t.Length; i++) t[i] = Layout[i].Tex; return t; } }

        // The King, the Queen and both Titans line the whole top of the street, and a near piece moves about 1 m across them
        // per metre walked, so any piece crosses some giant's head somewhere. Placed (9 Dec 2026, measured head boxes against
        // camera x 0..60 in 0.25 m steps) so the crossings fall only on walking stretches: none at the children's start,
        // none at the arrival at the Door (camera 11..16.5), none at the well square (30.5..35.5). Two sprigs, not more
        static readonly Piece[] Layout =
        {
            new Piece { Tex = "fg_vine_a", X = 27.0f, Width = 4.4f, Lift = 0.05f, Flip = false },
            new Piece { Tex = "fg_vine_a", X = 69.0f, Width = 4.4f, Lift = 0.07f, Flip = true },
        };

        static readonly int MipBiasGLId = Shader.PropertyToID("_MipBiasGL");
        readonly List<SpriteRenderer> pieces = new List<SpriteRenderer>(4);
        readonly List<Object> owned = new List<Object>(4);
        MaterialPropertyBlock block;
        float defocus;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null || LaunchArgs.Automated) return;
            var go = new GameObject("Foreground canopy");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<ForegroundCanopy>();
        }

        void Awake()
        {
            Instance = this;
            var plane = GameObject.Find("Plane L5");
            if (plane == null) { Debug.LogWarning("[Ochrebound] foreground canopy: no Plane L5, skipped"); return; }
            // the plates' own lit material (any WorldLit sprite already on the near plane or the street)
            Material mat = null;
            foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                if (sr.sharedMaterial != null && sr.sharedMaterial.shader != null && sr.sharedMaterial.shader.name == "Ochrebound/WorldLit")
                { mat = sr.sharedMaterial; break; }
            if (mat == null) { Debug.LogWarning("[Ochrebound] foreground canopy: no WorldLit material in the scene, skipped"); return; }

            var cache = new Dictionary<string, Sprite>();
            for (int i = 0; i < Layout.Length; i++)
            {
                var p = Layout[i];
                if (!cache.TryGetValue(p.Tex, out var sprite))
                {
                    var tex = Resources.Load<Texture2D>("Foreground/" + p.Tex);
                    if (tex == null) { Debug.LogWarning($"[Ochrebound] foreground canopy: Resources/Foreground/{p.Tex} missing"); continue; }
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.filterMode = FilterMode.Trilinear;
                    // pivot at the top-left: the piece hangs from the frame's top edge
                    sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0f, 1f), tex.width / p.Width);
                    sprite.name = p.Tex + " (canopy)";
                    owned.Add(sprite);
                    cache[p.Tex] = sprite;
                }
                var go = new GameObject("Canopy " + i + " (" + p.Tex + ")");
                go.transform.SetParent(plane.transform, false);
                float scale = p.Width / (sprite.texture.width / sprite.pixelsPerUnit);
                go.transform.localScale = new Vector3(p.Flip ? -scale : scale, scale, 1f);
                go.transform.localPosition = new Vector3(p.Flip ? p.X + p.Width : p.X, FrameTop + p.Lift, 0f);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = sprite;
                r.sharedMaterial = mat;
                r.sortingOrder = 41;                         // over the street (L4 -30) and the lens pollen (L5 40)
                pieces.Add(r);
            }
            PerformanceGovernor.Changed += ApplyTier;
            ApplyTier();
            Debug.Log($"[Ochrebound] foreground canopy: {pieces.Count} pieces on the near plane, defocus {defocus:0.0} mip");
        }

        void OnDestroy()
        {
            PerformanceGovernor.Changed -= ApplyTier;
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Destroy(owned[i]);
            owned.Clear();
            if (Instance == this) Instance = null;
        }

        /// <summary>The defocus for a tier, in mip levels: none where the GPU is spared, a soft lens on the fuller tiers.</summary>
        public static float DefocusFor(QualityTier t) => t switch
        {
            // measured on editor stills (9 Dec 2026): 1.6 mips read as the lens-blurred cut-out the owner turned down;
            // under one mip is a soft near-focus that keeps the brushwork legible
            QualityTier.PainterlyHigh => 0.9f,
            QualityTier.Balanced => 0.6f,
            _ => 0f,
        };

        void ApplyTier()
        {
            var tier = PerformanceGovernor.StoodDown ? QualityTier.PainterlyHigh : PerformanceGovernor.ActiveTier;
            defocus = DefocusFor(tier);
            block ??= new MaterialPropertyBlock();
            for (int i = 0; i < pieces.Count; i++)
            {
                var r = pieces[i];
                if (r == null) continue;
                // D3D, Vulkan and Metal take the bias in the sampler; WebGL and GLES have none, WorldLit applies it by gradient
                if (r.sprite != null) r.sprite.texture.mipMapBias = defocus;
                r.GetPropertyBlock(block);
                block.SetFloat(MipBiasGLId, defocus);
                r.SetPropertyBlock(block);
            }
        }
    }
}
