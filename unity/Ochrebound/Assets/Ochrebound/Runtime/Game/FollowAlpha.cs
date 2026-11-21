using TMPro;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>A paper slip that shows exactly as much as the text printed on it.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class FollowAlpha : MonoBehaviour
    {
        public TextMeshPro Source;
        SpriteRenderer sr;
        void Awake() { sr = GetComponent<SpriteRenderer>(); }
        void LateUpdate() { if (Source != null) { var c = sr.color; c.a = Source.alpha; sr.color = c; } }
    }
}
