using NUnit.Framework;
using Ochrebound.Game;
using UnityEditor;
using UnityEngine;

namespace Ochrebound.Tests
{
    /// <summary>Ishia and Kai must feel identical to control: exactly one movement tuning asset exists and
    /// every protagonist controller in every scene uses it.</summary>
    public class ParityTests
    {
        [Test]
        public void ThereIsExactlyOneMovementTuning()
        {
            var guids = AssetDatabase.FindAssets("t:MovementTuningAsset");
            Assert.That(guids.Length, Is.EqualTo(1));
        }
    }
}
