using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Ochrebound.Core.Soundtrack;
using Ochrebound.Game.Soundtrack;
using UnityEditor;
using UnityEngine;

namespace Ochrebound.Tests
{
    /// <summary>
    /// The soundtrack's files (10 Dec 2026): every piece the catalogue lists has its recording, its jacket, its envelope, its
    /// pictures and its web copy; what the catalogue says about a recording is what was measured; and the import settings
    /// are the written ones. The catalogue's own logic is in SoundtrackTests (engine-free).
    /// </summary>
    public class SoundtrackAssetTests
    {
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
        static string Streamed => Path.Combine(Application.streamingAssetsPath, "soundtrack");
        static string Stem(SoundtrackTrack t) => t.Catalog.ToLowerInvariant().Replace('-', '_');
        static IEnumerable<SoundtrackTrack> Shelf => SoundtrackCatalog.Shelf;
        static IEnumerable<SoundtrackTrack> Pieces => SoundtrackCatalog.Tracks;

        [Test]
        public void TheRosterFileAndTheCatalogueAreOneList()
        {
            string json = File.ReadAllText(Path.Combine(Root, "tools/audio/soundtrack.json"));
            var rows = Regex.Matches(json, "\"catalog\": \"(?<c>[^\"]+)\", \"id\": \"(?<i>[^\"]+)\", \"title\": \"(?<t>[^\"]+)\", \"file\": \"(?<f>[^\"]+)\"").Cast<Match>().ToList();
            CollectionAssert.AreEqual(Pieces.Select(t => t.Catalog), rows.Select(m => m.Groups["c"].Value));
            CollectionAssert.AreEqual(Pieces.Select(t => t.Id), rows.Select(m => m.Groups["i"].Value));
            CollectionAssert.AreEqual(Pieces.Select(t => t.Title), rows.Select(m => m.Groups["t"].Value));
            foreach (var m in rows) Assert.IsTrue(File.Exists(Path.Combine(Root, m.Groups["f"].Value)), m.Groups["f"].Value);
        }

        [Test]
        public void EveryMusicRecordingInTheGameIsInTheCatalogue()
        {
            // the one long recording in that folder which is not music
            var beds = new[] { "night_bed" };
            var listed = Pieces.Select(t => Path.GetFileName(ScoreRecordings.ResourcePath(t.Id))).ToList();
            var there = Directory.GetFiles(Path.Combine(Application.dataPath, "Ochrebound/Resources/Audio"), "*.ogg").Select(Path.GetFileNameWithoutExtension).Except(beds).ToList();
            CollectionAssert.AreEquivalent(listed, there);
        }

        [Test]
        public void EveryPieceHasItsRecordingAtTheLengthTheCatalogueSays()
        {
            foreach (var t in Pieces)
            {
                var clip = Resources.Load<AudioClip>(ScoreRecordings.ResourcePath(t.Id));
                Assert.IsNotNull(clip, t.Catalog);
                Assert.AreEqual(t.Length, clip.length, 0.05f, t.Catalog + " length");
                Assert.AreEqual(t.Id == "lofi" ? 1 : 2, clip.channels, t.Catalog + " channels (the lo-fi track was recorded in mono)");
            }
        }

        [Test]
        public void WhatTheCatalogueSaysIsWhatWasMeasured()
        {
            string json = File.ReadAllText(Path.Combine(Root, "audio/ost/analysis.json"));
            foreach (var t in Pieces)
            {
                var block = Regex.Match(json, "\\n  \"" + t.Id + "\": \\{(?<b>.*?)\\n  \\}", RegexOptions.Singleline);
                Assert.IsTrue(block.Success, t.Id + " is measured");
                string b = block.Groups["b"].Value;
                float N(string key) => float.Parse(Regex.Match(b, "\\n   \"" + key + "\": (?<v>-?[0-9.]+)").Groups["v"].Value, CultureInfo.InvariantCulture);
                Assert.AreEqual(N("lufs"), t.Lufs, 0.11f, t.Id + " loudness");
                Assert.AreEqual(N("bpm"), t.Bpm, 0.11f, t.Id + " tempo");
                Assert.AreEqual(N("duration_s"), t.Length, 0.05f, t.Id + " length");
                Assert.LessOrEqual(N("true_peak"), 0f, t.Id + " never clips");
                string key = Regex.Match(b, "\\n   \"key\": \"(?<v>[^\"]+)\"").Groups["v"].Value.Replace("♭", " flat").Replace("♯", " sharp");
                Assert.AreEqual(key, t.Key, t.Id + " key");
            }
        }

        [Test]
        public void EveryJacketIsAWholePictureWithItsLayers()
        {
            foreach (var t in Shelf)
            {
                string cover = Path.Combine(Application.dataPath, "Ochrebound/Resources", t.CoverPath + ".png");
                Assert.IsTrue(File.Exists(cover), cover); Assert.IsTrue(File.Exists(cover + ".meta"), cover + ".meta");
                var head = new byte[24]; using (var f = File.OpenRead(cover)) Assert.AreEqual(24, f.Read(head, 0, 24));
                int Be(int at) => head[at] << 24 | head[at + 1] << 16 | head[at + 2] << 8 | head[at + 3];
                Assert.AreEqual(1024, Be(16), t.Catalog + " width"); Assert.AreEqual(1024, Be(20), t.Catalog + " height");
                foreach (var layer in new[] { "art.jpg", "type.png", "depth.png", "wall.jpg" })
                    Assert.IsTrue(File.Exists(Path.Combine(Streamed, "jackets", Stem(t) + "_" + layer)), t.Catalog + " " + layer);
                Assert.IsTrue(File.Exists(Path.Combine(Root, "art/soundtrack/key/key_" + t.Number + ".png")), t.Catalog + " key art");
            }
        }

        [Test]
        public void EveryPieceHasAnEnvelopeAsLongAsItself()
        {
            foreach (var t in Pieces)
            {
                var ta = Resources.Load<TextAsset>(t.EnvelopePath); Assert.IsNotNull(ta, t.EnvelopePath);
                var e = SoundtrackEnvelope.Parse(ta.bytes); Assert.IsNotNull(e, t.Id + " envelope");
                Assert.AreEqual(t.Length, e.Seconds, 0.2f, t.Id + " envelope length");
                float peak = 0f; for (int i = 0; i < e.Rows; i++) peak = Mathf.Max(peak, e.At(i / (float)e.Rate, SoundtrackEnvelope.All));
                Assert.Greater(peak, 0.8f, t.Id + " moves");
            }
        }

        [Test]
        public void EveryPartAMachineAsksForIsThere()
        {
            string code = File.ReadAllText(Path.Combine(Application.dataPath, "Ochrebound/Runtime/Game/Soundtrack/SoundFolioStage.cs"));
            var asked = Regex.Matches(code, "(?:Part\\(|[(, ]\\()\"(?<f>[a-z]+)\", -?[0-9]|Part\\(\"(?<f>[a-z]+)\"").Cast<Match>().Select(m => m.Groups["f"].Value).Distinct().ToList();
            var parts = Directory.GetFiles(Path.Combine(Streamed, "parts"), "*.png").Select(Path.GetFileNameWithoutExtension).ToList();
            Assert.GreaterOrEqual(asked.Count, 12, "the machines' parts are read from the code");
            CollectionAssert.IsSubsetOf(asked, parts);
        }

        [Test]
        public void TheWebsOwnCopiesAreThereAndUnderTheHostsLimit()
        {
            foreach (var id in ScoreRecordings.OnDemand)
            {
                string f = Path.Combine(Streamed, "music", id + ".m4a");
                Assert.IsTrue(File.Exists(f), f);
                Assert.IsNotNull(SoundtrackCatalog.ById(id), id + " is a piece");
            }
            CollectionAssert.DoesNotContain(ScoreRecordings.OnDemand, "street", "the play starts with it");
            CollectionAssert.DoesNotContain(ScoreRecordings.OnDemand, "lofi", "the play starts with it");
            foreach (var f in Directory.GetFiles(Streamed, "*", SearchOption.AllDirectories)) Assert.Less(new FileInfo(f).Length, 24 * 1024 * 1024, f);
            Assert.IsFalse(Directory.Exists(Path.Combine(Application.dataPath, "Ochrebound/Audio/Held")), "no recording was left outside Resources by a web build");
        }

        [Test]
        public void TheRecordingsImportTheWayTheBookSays()
        {
            foreach (var t in Pieces.Where(t => t.Id != "lofi"))
            {
                var ai = AssetImporter.GetAtPath("Assets/Ochrebound/Resources/" + ScoreRecordings.ResourcePath(t.Id) + ".ogg") as AudioImporter;
                Assert.IsNotNull(ai, t.Id); var d = ai.defaultSampleSettings; var w = ai.GetOverrideSampleSettings("WebGL");
                Assert.IsTrue(ai.loadInBackground, t.Id + " loads in the background"); Assert.IsFalse(ai.forceToMono, t.Id + " is stereo");
                Assert.AreEqual(AudioClipLoadType.Streaming, d.loadType, t.Id); Assert.AreEqual(AudioCompressionFormat.Vorbis, d.compressionFormat, t.Id); Assert.AreEqual(0.6f, d.quality, 0.01f, t.Id); Assert.IsFalse(d.preloadAudioData, t.Id);
                Assert.IsTrue(ai.ContainsSampleSettingsOverride("WebGL"), t.Id + " has web settings");
                Assert.AreEqual(AudioClipLoadType.CompressedInMemory, w.loadType, t.Id); Assert.AreEqual(AudioCompressionFormat.AAC, w.compressionFormat, t.Id); Assert.AreEqual(0.6f, w.quality, 0.01f, t.Id);
            }
            foreach (var t in Shelf)
            {
                var ti = AssetImporter.GetAtPath("Assets/Ochrebound/Resources/" + t.CoverPath + ".png") as TextureImporter; Assert.IsNotNull(ti, t.Catalog);
                var w = ti.GetPlatformTextureSettings("WebGL");
                Assert.IsTrue(w.overridden, t.Catalog); Assert.AreEqual(256, w.maxTextureSize, t.Catalog + " on the web"); Assert.AreEqual(1024, ti.GetPlatformTextureSettings("Standalone").maxTextureSize, t.Catalog);
            }
        }

        [Test]
        public void TheNightThemesMasterMeetsItsNumbers()
        {
            string r = File.ReadAllText(Path.Combine(Root, "audio/ost/night_theme_report.json")); r = r.Substring(r.IndexOf("\"after\"", StringComparison.Ordinal));
            float N(string key) => float.Parse(Regex.Match(r, "\"" + key + "\": (?<v>-?[0-9.]+)").Groups["v"].Value, CultureInfo.InvariantCulture);
            Assert.AreEqual(-18f, N("lufs"), 0.2f); Assert.LessOrEqual(N("true_peak"), -1.5f);
            Assert.IsTrue(File.Exists(Path.Combine(Root, "audio/ost/masters/ochrebound_night_theme.flac")), "the lossless master");
            var night = SoundtrackCatalog.ById("night"); float bars = night.Length / night.BarSeconds;
            Assert.AreEqual(Mathf.Round(bars), bars, 0.01f, "the loop is a whole number of bars");
        }

        [Test]
        public void TheWordsCarryNoDashAndTheWebPageHasTheDoor()
        {
            foreach (var t in Shelf) foreach (var s in new[] { t.Title, t.Role, t.Place, t.Hour, t.Key, t.Epigraph, t.Credit ?? "", t.Mechanism.Name }) { StringAssert.DoesNotContain("—", s, t.Catalog); StringAssert.DoesNotContain("–", s, t.Catalog); }
            string page = File.ReadAllText(Path.Combine(Root, "tools/web/webgl_living.html"));
            StringAssert.Contains("id=\"sound\"", page); StringAssert.Contains("straightIn(\"soundtrack\")", page);
        }
    }
}
