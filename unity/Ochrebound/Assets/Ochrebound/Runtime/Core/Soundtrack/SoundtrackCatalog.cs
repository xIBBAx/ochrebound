using System;
using System.Collections.Generic;

namespace Ochrebound.Core.Soundtrack
{
    /// <summary>The machine that plays a piece in the Sound Folio: one per piece, never a disc.</summary>
    public enum FolioMechanism { BoundTrain, ProofSealAstrolabe, WaterClock, CurfewEscapement, StoneCompass, InkRoller, ThreadWheel, Metronome }

    /// <summary>How a piece's machine moves: how far its main wheel goes in a bar, how heavy it is, and the paper it stands on.</summary>
    public sealed class SoundtrackMechanismProfile
    {
        public readonly FolioMechanism Kind;
        public readonly string Name;
        /// <summary>Turns of the main wheel in one bar of the music.</summary>
        public readonly float TurnsPerBar;
        /// <summary>Seconds to gather speed when the music starts, and to run down when it stops (time constants).</summary>
        public readonly float SpinUp, CoastDown;
        /// <summary>True when the machine stands on dark vellum (the night's).</summary>
        public readonly bool Dark;

        public SoundtrackMechanismProfile(FolioMechanism kind, string name, float turnsPerBar, float spinUp, float coastDown, bool dark = false)
        { Kind = kind; Name = name; TurnsPerBar = turnsPerBar; SpinUp = spinUp; CoastDown = coastDown; Dark = dark; }
    }

    /// <summary>One piece of music as the Sound Folio lists it. Key, tempo, length and loudness are measurements of the
    /// recording (tools/audio/analyze_music.py, audio/ost/analysis.json).</summary>
    public sealed class SoundtrackTrack
    {
        public string Id, Catalog, Title, Role, Place, Hour, Key, Epigraph, Credit;
        public float Bpm, Length, Lufs;
        public int BeatsPerBar = 4;
        public SoundtrackMechanismProfile Mechanism;

        public bool IsMaster => Catalog == SoundtrackCatalog.MasterId;
        public float BarSeconds => Bpm > 0f ? 60f * BeatsPerBar / Bpm : 2f;
        public string CoverPath => "Soundtrack/Covers/" + Catalog.ToLowerInvariant().Replace('-', '_');
        public string EnvelopePath => "Soundtrack/Envelopes/" + Id;
        /// <summary>The number on its jacket ("03").</summary>
        public string Number => Catalog.Substring(Catalog.Length - 2);
    }

    /// <summary>Every piece of music in Ochrebound, in catalogue order, under the jacket that binds them (OCHRE-00).</summary>
    public static class SoundtrackCatalog
    {
        public const string MasterId = "OCHRE-00";
        /// <summary>The loudness every piece plays back at (the street's own), so nothing jumps between them.</summary>
        public const float PlaybackLufs = -16.5f;

        public static readonly SoundtrackTrack Master = new SoundtrackTrack
        {
            Id = "master", Catalog = MasterId, Title = "Ochrebound", Role = "Original Soundtrack", Place = "The whole quarter", Hour = "Morning to curfew",
            Key = "", Bpm = 72f, Lufs = PlaybackLufs,
            Epigraph = "Seven pressings, in the order they were made. Whatever you hear here, lend.",
            Mechanism = new SoundtrackMechanismProfile(FolioMechanism.BoundTrain, "The Bound Train", 0.125f, 1.6f, 2.4f),
        };

        public static readonly IReadOnlyList<SoundtrackTrack> Tracks = new[]
        {
            new SoundtrackTrack
            {
                Id = "menu", Catalog = "OCHRE-01", Title = "The Colossus Rests", Role = "The title page", Place = "The Old Quarter, from above", Hour = "First light",
                Key = "E major", Bpm = 72f, Length = 157.8f, Lufs = -16.5f,
                Epigraph = "Orom-Bael has slept on that ridge so long that the town reads the weather off his shoulder.",
                Mechanism = new SoundtrackMechanismProfile(FolioMechanism.ProofSealAstrolabe, "The Proof-Seal Astrolabe", 0.0625f, 1.4f, 2.6f),
            },
            new SoundtrackTrack
            {
                Id = "street", Catalog = "OCHRE-02", Title = "The Old Quarter", Role = "The street by day", Place = "Under the aqueduct", Hour = "Golden Afternoon",
                Key = "E flat minor", Bpm = 88f, Length = 155.85f, Lufs = -16.5f,
                Epigraph = "Every turn of the wheel is a bucket the giants have taken. Kai keeps count. He has not told Ishia the total.",
                Mechanism = new SoundtrackMechanismProfile(FolioMechanism.WaterClock, "The Aqueduct Water-Clock", 0.125f, 1.0f, 2.2f),
            },
            new SoundtrackTrack
            {
                Id = "night", Catalog = "OCHRE-03", Title = "Night of the Basin", Role = "The street by night", Place = "The street, after curfew", Hour = "Night",
                Key = "E flat minor", Bpm = 90f, Length = 149.3333f, Lufs = -18f,
                Epigraph = "The listening-bell goes by at nine. Keep the lamp low, and write small.",
                Mechanism = new SoundtrackMechanismProfile(FolioMechanism.CurfewEscapement, "The Curfew Escapement", 0.125f, 1.2f, 2.8f, dark: true),
            },
            new SoundtrackTrack
            {
                Id = "citadel", Catalog = "OCHRE-04", Title = "Beyond the Cloud Citadel", Role = "The opening film", Place = "The far ridge", Hour = "Before dawn",
                Key = "D minor", Bpm = 124f, Length = 62.563f, Lufs = -16.5f,
                Epigraph = "Past the last ridge their father drew nothing on the map, and wrote in the space: go and look.",
                Mechanism = new SoundtrackMechanismProfile(FolioMechanism.StoneCompass, "The Stone Compass", 0.0625f, 1.8f, 3.2f),
            },
            new SoundtrackTrack
            {
                Id = "arch", Catalog = "OCHRE-05", Title = "Beneath the Ochre Arch", Role = "The first opening score", Place = "The Presshouse", Hour = "Early Morning",
                Key = "D Dorian", Bpm = 74f, Length = 147.15f, Lufs = -16.5f,
                Epigraph = "Written for the way in, and set aside for another. Orrin pulled one proof and kept the type standing.",
                Mechanism = new SoundtrackMechanismProfile(FolioMechanism.InkRoller, "The Ink Roller", 0.25f, 0.9f, 1.8f),
            },
            new SoundtrackTrack
            {
                Id = "guide", Catalog = "OCHRE-06", Title = "Ochre and Stone", Role = "The Field Guide", Place = "The binder's bench", Hour = "Silver Overcast",
                Key = "F major", Bpm = 60f, Length = 176f, Lufs = -16f,
                Epigraph = "Music for reading by. Noor sewed the Atlas to a tune this slow, one stitch to the bar.",
                Mechanism = new SoundtrackMechanismProfile(FolioMechanism.ThreadWheel, "The Thread-Wheel", 0.125f, 1.3f, 2.6f),
            },
            new SoundtrackTrack
            {
                Id = "lofi", Catalog = "OCHRE-07", Title = "Lofi Again", Role = "The Lo-Fi Ambient choice", Place = "The Presshouse counter", Hour = "Any hour",
                Key = "F Lydian", Bpm = 60f, Length = 87.809f, Lufs = -19.5f, Credit = "By omfgdude, public domain",
                Epigraph = "Comma keeps the time. Nobody asked her to.",
                Mechanism = new SoundtrackMechanismProfile(FolioMechanism.Metronome, "Comma's Metronome", 0.5f, 0.7f, 1.6f),
            },
        };

        static SoundtrackTrack[] shelf;
        /// <summary>The shelf: the bound folio first, then every piece.</summary>
        public static IReadOnlyList<SoundtrackTrack> Shelf
        {
            get
            {
                if (shelf != null) return shelf;
                shelf = new SoundtrackTrack[Tracks.Count + 1]; shelf[0] = Master;
                for (int i = 0; i < Tracks.Count; i++) shelf[i + 1] = Tracks[i];
                return shelf;
            }
        }

        public static SoundtrackTrack ById(string id)
        {
            foreach (var t in Shelf) if (string.Equals(t.Id, id, StringComparison.Ordinal)) return t;
            return null;
        }

        /// <summary>The gain that brings a piece to <see cref="PlaybackLufs"/> (1 = as it was mastered).</summary>
        public static float PlayGain(SoundtrackTrack t) => (float)Math.Pow(10.0, (PlaybackLufs - t.Lufs) / 20.0);
    }
}
