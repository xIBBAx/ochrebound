using Ochrebound.Core.Text;
using TMPro;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>Arabic or Persian text written while the game runs: shaped and put in right-to-left order
    /// (Core.Text.ArabicShaper), drawn with the Amiri atlas. Fixed names use the HarfBuzz plates instead.</summary>
    [RequireComponent(typeof(TextMeshPro))]
    public sealed class ArabicText : MonoBehaviour
    {
        [TextArea] public string Logical;
        string shown;
        void OnEnable() => Set(Logical);
        public void Set(string logical)
        {
            Logical = logical;
            if (shown == logical) return;
            shown = logical;
            var t = GetComponent<TextMeshPro>();
            t.isRightToLeftText = false;                    // already in display order
            t.text = ArabicShaper.Visual(logical ?? "");
        }
    }
}
