using Ochrebound.Core.Movement;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>The shared movement numbers as an asset. There is exactly one in the project and both
    /// protagonists use it (EditMode test: ParityTests).</summary>
    [CreateAssetMenu(menuName = "Ochrebound/Movement Tuning")]
    public sealed class MovementTuningAsset : ScriptableObject
    {
        public MovementTuning Values = new MovementTuning();
    }
}
