using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>Watches which device was used last (InputGlyphs); lives for the whole session.</summary>
    public sealed class InputGlyphTracker : MonoBehaviour
    {
        void Update() => InputGlyphs.Poll();
    }
}
