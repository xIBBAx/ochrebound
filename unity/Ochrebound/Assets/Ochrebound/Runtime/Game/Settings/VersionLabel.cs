using TMPro;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>Shows the build (BuildInfo.Label) in a quiet corner of the title screen.</summary>
    [RequireComponent(typeof(TextMeshPro))]
    public sealed class VersionLabel : MonoBehaviour
    {
        void Start() => GetComponent<TextMeshPro>().text = BuildInfo.Label;
    }
}
