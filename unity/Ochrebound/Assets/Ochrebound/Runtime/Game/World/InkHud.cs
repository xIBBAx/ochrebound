using TMPro;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>Inkmarks held, set in the corner like a page number. Updates only when the count changes.</summary>
    public sealed class InkHud : MonoBehaviour
    {
        public TextMeshPro Text;
        int last = -1;
        void LateUpdate()
        {
            int n = ProgressService.Instance.State.Inkmarks;
            if (n == last || Text == null) return;
            last = n;
            Text.text = $"Inkmarks  {n}";
        }
    }
}
