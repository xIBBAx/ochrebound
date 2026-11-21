using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>Applies the equipped dyes (or a preview) to a character sprite through a property block.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class DyeApplier : MonoBehaviour
    {
        public FrameAnimator Animator;
        public string CharacterOverride;                 // select screen: each candidate is fixed
        public readonly Dictionary<string, string> Preview = new Dictionary<string, string>();   // slot -> item
        SpriteRenderer sr; MaterialPropertyBlock mpb;
        static readonly int ClassId = Shader.PropertyToID("_DyeClass");
        static readonly int[] RatioId = { Shader.PropertyToID("_DyeRatio0"), Shader.PropertyToID("_DyeRatio1"), Shader.PropertyToID("_DyeRatio2") };
        static readonly int InkId = Shader.PropertyToID("_DyeInk"), TexelId = Shader.PropertyToID("_DyeTexel");

        void Awake() { sr = GetComponent<SpriteRenderer>(); mpb = new MaterialPropertyBlock(); }

        /// <summary>Share of the painted hue variation a dyed garment keeps (0 = flat dye colour with painted values).
        /// tools/qa/dye_check.py reads this constant.</summary>
        public const float PaintKeep = 0.35f;

        static Vector3 Lin(Color c) => new Vector3(Mathf.GammaToLinearSpace(c.r), Mathf.GammaToLinearSpace(c.g), Mathf.GammaToLinearSpace(c.b));
        static float Luma(Vector3 c) => 0.2126f * c.x + 0.7152f * c.y + 0.0722f * c.z;

        /// <summary>The shader's per-slot vector W = (dye - PaintKeep * class) / Y(class), linear.</summary>
        public static Vector3 TransferVector(Color dyeSrgb, Color classSrgb)
        {
            var d = Lin(dyeSrgb); var c = Lin(classSrgb);
            return (d - PaintKeep * c) / Mathf.Max(Luma(c), 0.002f);
        }

        void LateUpdate()
        {
            if (Animator == null || Animator.Art == null) return;
            string ch = string.IsNullOrEmpty(CharacterOverride) ? Animator.Art.CharacterId : CharacterOverride;
            var state = ProgressService.Instance.State;
            var ids = Vector4.zero;
            sr.GetPropertyBlock(mpb);
            int k = 0;
            foreach (var slot in Wardrobe.Slots(ch))
            {
                string item = Preview.TryGetValue(slot, out var p) ? p : (state.Equipped.TryGetValue($"{ch}/{slot}", out var e) ? e : null);
                var dye = item != null ? Wardrobe.Find(item) : null;
                var pc = dye != null ? Animator.Art.Classes.Find(c => c.Name == dye.Class) : null;
                Vector4 ratio = Vector4.zero;
                if (dye != null && pc != null && !dye.Original)
                {
                    var w = TransferVector(dye.Srgb, pc.Srgb);
                    ratio = new Vector4(w.x, w.y, w.z, 1);
                    ids[k] = pc.Id;
                }
                mpb.SetVector(RatioId[k], ratio);
                k++;
            }
            mpb.SetVector(ClassId, ids);
            var ink = Animator.Art.Ink.linear;
            mpb.SetVector(InkId, new Vector4(ink.r, ink.g, ink.b, PaintKeep));
            var tex = sr.sprite != null ? sr.sprite.texture : null;      // the class page shares the colour page's layout
            if (tex != null) mpb.SetVector(TexelId, new Vector4(1f / tex.width, 1f / tex.height, 0, 0));
            sr.SetPropertyBlock(mpb);
        }
    }
}
