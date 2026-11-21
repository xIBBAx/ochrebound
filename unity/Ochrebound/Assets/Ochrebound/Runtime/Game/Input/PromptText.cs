using TMPro;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>A prompt whose keys follow the device in use: the template carries tokens ({confirm}, {back}...) that
    /// InputGlyphs resolves, and the text updates the moment the player switches device.</summary>
    [RequireComponent(typeof(TextMeshPro))]
    public sealed class PromptText : MonoBehaviour
    {
        [TextArea] public string Template;
        TextMeshPro t;
        void OnEnable() { t = GetComponent<TextMeshPro>(); InputGlyphs.Changed += Refresh; Refresh(); }
        void OnDisable() { InputGlyphs.Changed -= Refresh; }
        public void Refresh() { if (t != null && !string.IsNullOrEmpty(Template)) t.text = InputGlyphs.Resolve(Template); }
    }
}
