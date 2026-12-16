using System;
using System.IO;
using NUnit.Framework;
using Ochrebound.Core.Performance;
using Ochrebound.Core.Settings;
using Ochrebound.Core.Ui;
using Ochrebound.Game.Performance;
using UnityEngine;

namespace Ochrebound.Tests
{
    public sealed class TitleRouteTests
    {
        [Serializable] sealed class Cases
        {
            public Route[] routes = Array.Empty<Route>();
            public Step[] quality = Array.Empty<Step>();
        }

        [Serializable] sealed class Route
        {
            public string button = "", intent = "", state = "";
        }

        [Serializable] sealed class Step
        {
            public string @event = "";
            public int preview = -1, saved = -1, limit = -1;
            public bool upload = false;
        }

        static Cases Load()
        {
            var path = Path.Combine(Application.dataPath, "Ochrebound/Tests/EditMode/TitleRoutes.json");
            return JsonUtility.FromJson<Cases>(File.ReadAllText(path));
        }

        // The browser replays the keys and checks the focus owner on each side.
        // Here the same request must leave exactly one camera in the named state.
        [TestCase("opts")]
        [TestCase("sound")]
        [TestCase("wander")]
        public void CameraFollowsTheSelectedRoute(string button)
        {
            var route = Array.Find(Load().routes, item => item.button == button);
            Assert.NotNull(route);
            var lens = new TitleExposure();
            void Frame(TitleIntent action, float time = 0f) =>
                lens.Sample(action, 1f / 60f, 0f, time, 0.5f, 0.5f, 2, false);
            Assert.AreEqual(TitleState.Boot, lens.State);
            Frame(TitleIntent.Rest);
            Assert.AreEqual(TitleState.Idle, lens.State);
            Frame(TitleIntent.Hover);
            Assert.AreEqual(TitleState.Hover, lens.State);
            var intent = (TitleIntent)Enum.Parse(typeof(TitleIntent), route.intent);
            Frame(intent);
            if (intent == TitleIntent.Wander)
            {
                Assert.AreEqual(TitleState.TransitionOut, lens.State);
                Frame(TitleIntent.Folio, 0.4f);
                Assert.AreEqual(TitleState.TransitionOut, lens.State);
                Frame(intent, TitleExposure.EntryTime);
            }
            Assert.AreEqual(route.state, lens.State.ToString());
            if (intent == TitleIntent.Wander) lens = default;
            Frame(TitleIntent.Rest);
            Assert.AreEqual(TitleState.Idle, lens.State);
        }

        // No SettingsService.Save here. EditMode should never write the player's
        // preferences. The browser test observes actual WebGL uploads and storage.
        [Test]
        public void OnlyAnEffectiveChangeToTheSavedLimitNeedsUploads()
        {
            var steps = Load().quality;
            Assert.GreaterOrEqual(steps.Length, 8);
            var current = new GameSettings { Quality = steps[0].preview };
            var saved = current.Clamped();
            int previous = -1, uploads = 0;
            for (int i = 0; i < steps.Length; ++i)
            {
                var step = steps[i];
                string at = $"Step {i} {step.@event}";
                switch (step.@event)
                {
                    case "Open": Assert.Zero(i); break;
                    case "Next": current.Quality++; current = current.Clamped(); break;
                    case "Discard": current = saved.Clamped(); break;
                    case "Save": saved = GameSettings.Parse(current.Serialize()); break;
                    default: Assert.Fail(at); break;
                }
                Assert.AreEqual(step.preview, current.Quality, at);
                Assert.AreEqual(step.saved, saved.Quality, at);
                var tier = TierResolver.ActiveTier((QualityPreset)saved.Quality, QualityTier.Eco, 2);
                int limit = TextureBudget.LimitFor(tier);
                Assert.AreEqual(step.limit, limit, at);
                Assert.AreEqual(1, TextureBudget.LimitFor(tier, noBptc: true), at);
                Assert.AreEqual(1, TextureBudget.LimitFor(tier, smallMaxTex: true), at);
                bool changed = previous >= 0 && previous != limit;
                Assert.AreEqual(step.upload, changed, at);
                if (changed) uploads++;
                previous = limit;
            }
            Assert.AreEqual(1, uploads);
        }
    }
}
