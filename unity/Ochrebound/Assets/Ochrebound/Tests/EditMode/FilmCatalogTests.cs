using System.IO;
using System.Linq;
using NUnit.Framework;
using Ochrebound.Core.Cinema;
using UnityEngine;

namespace Ochrebound.Tests
{
    /// <summary>
    /// The opening's films: every file the game plays is in StreamingAssets, every generated master has a place the
    /// player reaches (cinematic/edit/VIDEO_USAGE_MANIFEST.json), and the two mornings follow the choice.
    /// </summary>
    public class FilmCatalogTests
    {
        static string Streaming(string rel) => Path.Combine(Application.dataPath, "StreamingAssets", rel);

        [Test]
        public void EveryFilmTheGamePlaysIsInStreamingAssets()
        {
            foreach (var f in Films.Recollections.Concat(new[] { Films.Opening, Films.Ishia, Films.Kai }))
            {
                var p = Streaming(f.File);
                Assert.IsTrue(File.Exists(p), $"missing {f.File}");
                Assert.Greater(new FileInfo(p).Length, 500_000, $"{f.File} is too small to be a film");
            }
        }

        [Test]
        public void TheChoiceDecidesTheMorning()
        {
            Assert.AreEqual(Films.Ishia.File, Films.BranchFor("ishia").File);
            Assert.AreEqual(Films.Kai.File, Films.BranchFor("kai").File);
        }

        [Test]
        public void RecollectionsHoldTheOpeningBothMorningsAndTheOtherTakes()
        {
            var ids = Films.Recollections.Select(f => f.Id).ToArray();
            CollectionAssert.AreEqual(new[] { "opening", "ishia", "kai", "ishia_other", "kai_other" }, ids);
            Assert.IsTrue(Films.Recollections.All(f => !string.IsNullOrWhiteSpace(f.Title)));
        }

        [Test]
        public void EveryGeneratedMasterHasAPlaceThePlayerReaches()
        {
            var manifest = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../cinematic/edit/VIDEO_USAGE_MANIFEST.json"));
            Assert.IsTrue(File.Exists(manifest), manifest);
            var json = File.ReadAllText(manifest);
            foreach (var master in new[] { "01", "02", "03", "04", "05", "06", "07", "08", "09", "09_newest", "10", "10_newest" })
                StringAssert.Contains($"\"Ochrebound_Cinematic_{master}.mp4\"", json, $"Film {master} is not in the usage manifest");
            StringAssert.Contains("\"Ochrebound_Insert_A.mp4\"", json);
            Assert.IsFalse(json.Contains("\"in_game_use\": \"\""), "a master without a use");
        }
    }
}
