using System.IO;
using System.Linq;
using Ochrebound.Game.Audio;
using UnityEditor;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    /// <summary>Builds Assets/Ochrebound/Audio/SoundBank.asset from the trimmed recordings in
    /// Assets/Ochrebound/Audio/&lt;category&gt;/ (tools/audio/trim_sounds.py writes them; provenance in
    /// audio/MANIFEST.json and docs/ASSET_LICENSES.md). Beds and loops stream on the desktop and stay compressed in memory in the browser; one-shots decompress on load.</summary>
    public static class AudioBankBuilder
    {
        public const string Root = ProjectSetup.Root + "/Audio";
        public const string BankPath = Root + "/SoundBank.asset";
        static readonly (string cat, float vol, float pitch, bool loop)[] Table =
        {
            ("stone_step", 0.55f, 0.05f, false), ("wood_step", 0.62f, 0.05f, false), ("land", 0.7f, 0.04f, false),
            ("wind", 0.55f, 0f, true), ("town", 0.32f, 0f, true), ("water", 0.5f, 0f, true),
            ("press", 0.45f, 0.03f, false), ("plank_tap", 0.42f, 0.05f, false), ("lantern", 0.32f, 0.06f, false),
            ("bridge", 0.38f, 0.05f, false), ("paper", 0.34f, 0.06f, false),
            // repair pass (22 Nov): the work of the town, the air's paper, the Pillars' materials
            ("dye_dip", 0.42f, 0.05f, false), ("dye_wring", 0.38f, 0.05f, false), ("cloth_hang", 0.3f, 0.06f, false),
            ("paper_lay", 0.3f, 0.06f, false), ("mallet", 0.5f, 0.04f, false), ("plane", 0.34f, 0.05f, false),
            ("paper_air", 0.3f, 0.06f, false), ("lamp_hiss", 0.4f, 0f, true), ("shutter_iron", 0.42f, 0.05f, false),
            ("lattice_wind", 0.4f, 0f, true),
            ("meadow", 0.5f, 0f, true),
            ("giant_step", 0.35f, 0.04f, false),   // Painterly revamp: the colossus's distant footfall, a sub thud felt more than heard    // Meadow Light: larks and breeze over long grass, the calm second bed
        };

        public static SoundBank Build()
        {
            if (!AssetDatabase.IsValidFolder(Root)) return null;
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            if (bank == null) { bank = ScriptableObject.CreateInstance<SoundBank>(); AssetDatabase.CreateAsset(bank, BankPath); }
            bank.Categories.Clear();
            foreach (var (cat, vol, pitch, loop) in Table)
            {
                string dir = $"{Root}/{cat}";
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                var c = new SoundBank.Category { Name = cat, Volume = vol, PitchJitter = pitch, VolumeJitter = loop ? 0f : 0.12f };
                foreach (var path in Directory.GetFiles(dir).Where(p => p.EndsWith(".ogg") || p.EndsWith(".wav")).OrderBy(p => p))
                {
                    string ap = path.Replace('\\', '/');
                    var imp = (AudioImporter)AssetImporter.GetAtPath(ap);
                    if (imp != null)
                    {
                        var s = imp.defaultSampleSettings;
                        s.loadType = loop ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                        s.compressionFormat = AudioCompressionFormat.Vorbis;
                        s.quality = loop ? 0.85f : 0.95f;
                        s.preloadAudioData = true;
                        imp.defaultSampleSettings = s;
                        // the browser decodes every clip itself and has no streaming path worth the name: beds stay
                        // compressed in memory and are decoded once, one-shots are decoded up front (OB-06)
                        var w = s;
                        w.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                        w.compressionFormat = AudioCompressionFormat.AAC;
                        imp.SetOverrideSampleSettings("WebGL", w);
                        imp.loadInBackground = false;
                        imp.forceToMono = !loop;
                        imp.SaveAndReimport();
                    }
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ap);
                    if (clip != null) c.Clips.Add(clip);
                }
                if (c.Clips.Count > 0) bank.Categories.Add(c);
            }
            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();
            Debug.Log($"Ochrebound: sound bank {bank.Categories.Count} categories, {bank.Categories.Sum(x => x.Clips.Count)} clips");
            return bank;
        }
    }
}
