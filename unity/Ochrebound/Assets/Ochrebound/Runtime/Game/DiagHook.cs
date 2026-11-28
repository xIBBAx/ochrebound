using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>Sends Core's fallback reports (Ochrebound.Core.Diag) to Unity's console as warnings.</summary>
    static class DiagHook
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Install() { Ochrebound.Core.Diag.Warn = Debug.LogWarning; }
    }
}
