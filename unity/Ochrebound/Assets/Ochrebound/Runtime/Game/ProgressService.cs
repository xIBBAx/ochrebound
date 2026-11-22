using System;
using System.Collections.Generic;
using System.IO;
using Ochrebound.Core.Progress;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>The game's one door to progress: a ledger, its rules, and the atomic save under
    /// persistentDataPath. Every change goes through Record(), which checks the rules and saves.</summary>
    public sealed class ProgressService
    {
        static ProgressService instance;
        public static ProgressService Instance => instance ??= new ProgressService();

        public readonly Catalog Catalog = Catalog.Milestone1();
        public Progression Progression { get; private set; }
        public LoadStatus LastLoad { get; private set; }
        readonly SaveStore store;

        ProgressService()
        {
            string dir = Application.persistentDataPath;
            foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "-ochre-fresh-save") dir = Path.Combine(Application.temporaryCachePath, "capture_save");
            Directory.CreateDirectory(dir);
            store = new SaveStore(Path.Combine(dir, "progress.ochre"));
            var ledger = store.Load(Catalog, out var st, out string why);
            LastLoad = st;
            if (st == LoadStatus.CorruptStartedFresh || st == LoadStatus.RecoveredFromBackup || st == LoadStatus.RecoveredInterruptedSave)
                Debug.LogWarning($"Ochrebound save: {st} ({why})");
            Progression = new Progression(Catalog, ledger);
        }

        public State State => Progression.State;

        /// <summary>Why the last save did not reach lasting storage (the disk, or the browser's IndexedDB), or null. The
        /// previous good save is untouched whenever this is set (SaveStore never removes the only good copy).</summary>
        public string SaveProblem
        {
            get
            {
                if (writeProblem != null) return writeProblem;
                return WebSync.State == WebSync.Persist.Failed ? "this browser did not keep the save" : null;
            }
        }
        /// <summary>True once the newest change is in lasting storage (always at once on the desktop: SaveStore fsyncs).</summary>
        public bool Kept => writeProblem == null && WebSync.State == WebSync.Persist.Kept;
        /// <summary>Counts changes recorded since the game started (the HUD confirms each once it is kept).</summary>
        public int Changes { get; private set; }
        string writeProblem;

        public bool Record(LedgerEvent e, out string why)
        {
            if (!Progression.TryRecord(e, out why)) return false;
            Changes++;
            try { store.Write(Progression.Ledger, Catalog); writeProblem = null; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                writeProblem = "the save could not be written";
                Debug.LogError("Ochrebound save failed: " + ex.Message);
            }
            WebSync.Sync();
            return true;
        }

        public bool Record(LedgerEvent e) => Record(e, out _);
    }

    /// <summary>Contextual interact: E or Up on keyboard, West or North on a pad, or a scripted pulse (captures).</summary>
    public static class InteractInput
    {
        public static int ScriptedPulseFrame = -1;
        public static bool Pressed()
        {
            if (Time.frameCount == ScriptedPulseFrame) return true;
            if (PlayerInput2D.Blocked) return false;          // nothing is interacted with while the controls are taken
            return GameControls.Interact.WasPressedThisFrame() || TouchInput.InteractPressed;
        }
    }
}
