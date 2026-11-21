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

        public bool Record(LedgerEvent e, out string why)
        {
            if (!Progression.TryRecord(e, out why)) return false;
            try { store.Write(Progression.Ledger, Catalog); }
            catch (IOException ex) { Debug.LogError("Ochrebound save failed: " + ex.Message); }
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
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k != null && (k.eKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame)) return true;
            var g = UnityEngine.InputSystem.Gamepad.current;
            return g != null && (g.buttonWest.wasPressedThisFrame || g.buttonNorth.wasPressedThisFrame);
        }
    }
}
