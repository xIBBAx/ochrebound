using System;
using System.IO;
using System.Linq;
using System.Text;
using Ochrebound.Core.Soundtrack;
using Ochrebound.Game.Soundtrack;
using UnityEditor;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// How the soundtrack comes into the project (docs/AUDIO.md), written down once so a reimport cannot drift:
    ///   * the recordings (Resources/Audio) stream from disk on the desktop as Vorbis at 0.6, and on the web are AAC at 0.6,
    ///     held compressed; nowhere are they loaded before they are wanted;
    ///   * the jackets (Resources/Soundtrack/Covers) are whole on the desktop; the web takes them at 256, the most the shelf
    ///     ever shows, because the jacket in hand is fetched apart (StreamingAssets/soundtrack).
    /// The lo-fi track keeps the settings it has always had: it loops under the street without a seam.
    ///     Ochrebound.EditorTools.SoundtrackImport.Ensure()
    /// </summary>
    public static class SoundtrackImport
    {
        public const string Audio = "Assets/Ochrebound/Resources/Audio", Covers = "Assets/Ochrebound/Resources/Soundtrack/Covers", Held = "Assets/Ochrebound/Audio/Held";
        public const float Quality = 0.6f;

        public static string RecordingPath(string id) => "Assets/Ochrebound/Resources/" + ScoreRecordings.ResourcePath(id) + ".ogg";

        [MenuItem("Ochrebound/Soundtrack/Ensure Import Settings")]
        public static string Ensure()
        {
            WebHold.GiveBack();
            var log = new StringBuilder(); int changed = 0;
            foreach (var t in SoundtrackCatalog.Tracks.Where(t => t.Id != "lofi"))
            {
                string path = RecordingPath(t.Id);
                if (!(AssetImporter.GetAtPath(path) is AudioImporter ai)) { log.Append("missing ").Append(path).Append('\n'); continue; }
                if (Recording(ai)) { ai.SaveAndReimport(); changed++; }
                log.Append($"{t.Catalog} {path}: desktop streaming Vorbis {Quality}, web AAC {Quality}, compressed in memory\n");
            }
            foreach (var f in Directory.GetFiles(Covers, "*.png"))
            {
                var path = f.Replace('\\', '/');
                if (AssetImporter.GetAtPath(path) is TextureImporter ti && Jacket(ti)) { ti.SaveAndReimport(); changed++; }
            }
            log.Append($"{changed} reimported\n");
            Debug.Log("[Ochrebound] soundtrack import\n" + log);
            return log.ToString();
        }

        static bool Recording(AudioImporter ai)
        {
            var d = ai.defaultSampleSettings; var w = ai.GetOverrideSampleSettings("WebGL");
            bool same = ai.loadInBackground && !ai.forceToMono && d.loadType == AudioClipLoadType.Streaming && d.compressionFormat == AudioCompressionFormat.Vorbis && Mathf.Approximately(d.quality, Quality) && !d.preloadAudioData
                        && ai.ContainsSampleSettingsOverride("WebGL") && w.loadType == AudioClipLoadType.CompressedInMemory && w.compressionFormat == AudioCompressionFormat.AAC && Mathf.Approximately(w.quality, Quality) && !w.preloadAudioData;
            if (same) return false;
            ai.loadInBackground = true; ai.forceToMono = false;
            d.loadType = AudioClipLoadType.Streaming; d.compressionFormat = AudioCompressionFormat.Vorbis; d.quality = Quality; d.preloadAudioData = false; ai.defaultSampleSettings = d;
            w.loadType = AudioClipLoadType.CompressedInMemory; w.compressionFormat = AudioCompressionFormat.AAC; w.quality = Quality; w.preloadAudioData = false; w.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate; w.sampleRateOverride = 44100;
            ai.SetOverrideSampleSettings("WebGL", w);
            return true;
        }

        static bool Jacket(TextureImporter ti)
        {
            var s = ti.GetPlatformTextureSettings("Standalone"); var w = ti.GetPlatformTextureSettings("WebGL");
            bool same = ti.mipmapEnabled && ti.wrapMode == TextureWrapMode.Clamp && ti.sRGBTexture && s.overridden && s.format == TextureImporterFormat.BC7 && s.maxTextureSize == 1024 && w.overridden && w.format == TextureImporterFormat.BC7 && w.maxTextureSize == 256;
            if (same) return false;
            ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.sRGBTexture = true; ti.filterMode = FilterMode.Trilinear;
            s.overridden = true; s.format = TextureImporterFormat.BC7; s.maxTextureSize = 1024; s.compressionQuality = 100; ti.SetPlatformTextureSettings(s);
            w.overridden = true; w.format = TextureImporterFormat.BC7; w.maxTextureSize = 256; w.compressionQuality = 100; ti.SetPlatformTextureSettings(w);
            return true;
        }

        /// <summary>
        /// A web build without the recordings that are fetched on demand: for as long as it is held they stand outside
        /// Resources, so the build cannot see them. Giving back is safe to do twice, and Ensure does it first, so a build
        /// that was killed half-way costs nothing.
        /// </summary>
        public sealed class WebHold : IDisposable
        {
            public WebHold()
            {
                GiveBack();
                var missing = ScoreRecordings.OnDemand.Where(id => !File.Exists($"Assets/StreamingAssets/soundtrack/music/{id}.m4a")).ToArray();
                if (missing.Length > 0)
                {   // never ship a web build that can play a piece from nowhere
                    Debug.LogWarning("[Ochrebound] the web copies of " + string.Join(", ", missing) + " are missing (tools/audio/web_recordings.py): every recording goes into the build");
                    return;
                }
                if (!AssetDatabase.IsValidFolder(Held)) AssetDatabase.CreateFolder(Path.GetDirectoryName(Held).Replace('\\', '/'), Path.GetFileName(Held));
                foreach (var id in ScoreRecordings.OnDemand) Move(RecordingPath(id), Held + "/" + Path.GetFileName(RecordingPath(id)));
                Debug.Log("[Ochrebound] web build: " + string.Join(", ", ScoreRecordings.OnDemand) + " are left out, and fetched when they are wanted");
            }

            public void Dispose() => GiveBack();

            public static void GiveBack()
            {
                if (!AssetDatabase.IsValidFolder(Held)) return;
                foreach (var id in ScoreRecordings.OnDemand)
                {
                    string home = RecordingPath(id), held = Held + "/" + Path.GetFileName(home);
                    if (File.Exists(held)) Move(held, home);
                }
                if (Directory.GetFiles(Held).Length == 0) AssetDatabase.DeleteAsset(Held);
            }

            static void Move(string from, string to)
            {
                string problem = AssetDatabase.MoveAsset(from, to);
                if (!string.IsNullOrEmpty(problem)) Debug.LogError($"[Ochrebound] soundtrack: {from} could not be moved to {to}: {problem}");
            }
        }
    }
}
