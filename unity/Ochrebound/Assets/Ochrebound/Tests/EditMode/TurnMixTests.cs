using System;
using NUnit.Framework;
using Ochrebound.Core.Camera;

namespace Ochrebound.Tests
{
    public sealed class TurnMixTests
    {
        [Test] public void HomeIsSilent()
        {
            var m = TurnMix.At(0f, 0f, 0f, 0f, 0f, 3f);
            Assert.Zero(m.Water); Assert.Zero(m.Fire); Assert.Zero(m.Breeze);
        }

        [Test] public void EveryViewHasItsOwnAir()
        {
            var story = TurnMix.At(1f, 0f, 0f, 0f, 68f, 2f); var options = TurnMix.At(0f, 1f, 0f, 0f, -6f, 2f);
            var sound = TurnMix.At(0f, 0f, 1f, 0f, -52f, 2f); var films = TurnMix.At(0f, 0f, 0f, 1f, -112f, 2f);
            Assert.Greater(story.Fire, story.Water); Assert.Greater(options.Water, options.Fire + options.Breeze);
            Assert.Greater(sound.Breeze, 0.25f); Assert.Less(films.Water + films.Fire + films.Breeze, 0.1f);
        }

        [Test] public void ASoundStaysWhereItIsAsTheHeadTurns()
        {
            Assert.Less(TurnMix.At(1f, 0f, 0f, 0f, 68f, 0f).FirePan, -0.5f);          // a fire dead ahead goes to the left ear on a right turn
            Assert.Greater(TurnMix.At(1f, 0f, 0f, 0f, -52f, 0f).FirePan, 0.4f);
            Assert.AreEqual(0f, TurnMix.At(1f, 0f, 0f, 0f, 45f, 9f).FirePan, 1e-4f);  // and is centred when it is looked at
        }

        [Test] public void NoFireCarriesPastItsReachAndNothingIsLoud()
        {
            Assert.Zero(TurnMix.At(1f, 0f, 0f, 0f, 68f, 14f).Fire);
            for (int a = 0; a <= 10; a++) for (float yaw = -112f; yaw <= 68f; yaw += 4f)
            {
                float s = a / 10f; var m = TurnMix.At(s, 1f - s, 0f, 0f, yaw, 1f);
                Assert.LessOrEqual(m.Water + m.Fire + m.Breeze, 0.4f); Assert.LessOrEqual(Math.Abs(m.FirePan), 0.6001f);
            }
        }
    }
}
