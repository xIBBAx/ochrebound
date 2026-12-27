using NUnit.Framework;
using Ochrebound.Game.Audio;
using UnityEngine;

namespace Ochrebound.Tests
{
    public sealed class SoundDistanceTests
    {
        [Test]
        public void RoyalsLoseDirectSoundAndTrebleWithDepthAndGainBasinReflections()
        {
            var near = SoundDistance.At(new Vector3(3f, 2f, 0f), 94f);
            var royal = SoundDistance.At(new Vector3(8f, 5f, 38f), 94f);
            var far = SoundDistance.At(new Vector3(30f, 5f, 38f), 94f);
            Assert.That(royal.Gain, Is.LessThan(near.Gain));
            Assert.That(far.Gain, Is.LessThan(royal.Gain));
            Assert.That(far.Cutoff, Is.InRange(1800f, 3200f));
            Assert.That(royal.Wet, Is.GreaterThan(.45f));
            Assert.That(far.Wet, Is.GreaterThan(royal.Wet));
            Assert.That(far.Pan, Is.EqualTo(-SoundDistance.At(new Vector3(-30f, 5f, 38f), 94f).Pan).Within(.001f));
        }

        [Test]
        public void ProximityReachEndsAtZeroAndAnEnclosureSoftensTheDirectSound()
        {
            var close = SoundDistance.At(new Vector3(2f, 1f, 0f), 9f);
            var edge = SoundDistance.At(new Vector3(8.95f, 0f, 0f), 9f);
            var outside = SoundDistance.At(new Vector3(9.1f, 0f, 0f), 9f);
            var alley = SoundDistance.At(new Vector3(2f, 1f, 0f), 9f, 1f);
            Assert.That(close.Gain, Is.GreaterThan(.8f));
            Assert.That(edge.Gain, Is.LessThan(.002f));
            Assert.That(outside.Gain, Is.Zero);
            Assert.That(alley.Cutoff, Is.LessThan(close.Cutoff));
            Assert.That(alley.Wet, Is.GreaterThan(close.Wet));
        }
    }
}
