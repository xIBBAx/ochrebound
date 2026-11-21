using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// The compact wardrobe: dyes for the garments each character actually wears. A dye re-colours one paint
    /// class of every drawing at runtime (Ochrebound/Sprite-Lit-Dye), so every item animates exactly like the
    /// original in every state (idle, run, skid, jump, wind) by construction: no extra frames, nothing to clip.
    /// </summary>
    public static class Wardrobe
    {
        public sealed class Dye { public string Item, Character, Slot, Class; public Color Srgb; public bool Original; }

        static Dye D(string item, string ch, string slot, string cls, string hex)
        {
            ColorUtility.TryParseHtmlString(hex ?? "#ffffff", out var c);
            return new Dye { Item = item, Character = ch, Slot = slot, Class = cls, Srgb = c, Original = hex == null };
        }

        public static readonly List<Dye> Dyes = new List<Dye>
        {
            D("scarf_vermilion", "ishia", "scarf", "scarf", null),
            D("scarf_saffron",   "ishia", "scarf", "scarf", "#d29a35"),
            D("scarf_indigo",    "ishia", "scarf", "scarf", "#3e548f"),
            D("tunic_teal",      "ishia", "tunic", "tunic", null),
            D("tunic_madder",    "ishia", "tunic", "tunic", "#8c3b2f"),
            D("tunic_ochre",     "ishia", "tunic", "tunic", "#b7812f"),
            D("coat_indigo",     "kai",   "coat",  "coat",  null),
            D("coat_forest",     "kai",   "coat",  "coat",  "#3d5a3e"),
            D("coat_oxblood",    "kai",   "coat",  "coat",  "#5b2727"),
            D("scarf_rust",      "kai",   "scarf", "scarf", null),
            D("scarf_ash",       "kai",   "scarf", "scarf", "#8d8985"),
        };

        public static IEnumerable<Dye> For(string character, string slot)
        {
            foreach (var d in Dyes) if (d.Character == character && d.Slot == slot) yield return d;
        }

        public static string[] Slots(string character) => character == "kai" ? new[] { "coat", "scarf" } : new[] { "scarf", "tunic" };

        public static Dye Find(string item) => Dyes.Find(d => d.Item == item);
    }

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

        void Awake() { sr = GetComponent<SpriteRenderer>(); mpb = new MaterialPropertyBlock(); }

        static Vector3 Lin(Color c) => new Vector3(Mathf.GammaToLinearSpace(c.r), Mathf.GammaToLinearSpace(c.g), Mathf.GammaToLinearSpace(c.b));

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
                Vector4 ratio = Vector4.one;
                if (dye != null && pc != null && !dye.Original)
                {
                    var a = Lin(dye.Srgb); var b = Lin(pc.Srgb);
                    ratio = new Vector4(Mathf.Clamp(a.x / Mathf.Max(b.x, 0.01f), 0.05f, 4f), Mathf.Clamp(a.y / Mathf.Max(b.y, 0.01f), 0.05f, 4f),
                                        Mathf.Clamp(a.z / Mathf.Max(b.z, 0.01f), 0.05f, 4f), 1);
                    ids[k] = pc.Id;
                }
                mpb.SetVector(RatioId[k], ratio);
                k++;
            }
            mpb.SetVector(ClassId, ids);
            sr.SetPropertyBlock(mpb);
        }
    }
}
