#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Linq;
using Ochrebound.Core.Progress;
using Ochrebound.Core.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// DEV ONLY (compiled into the editor and development builds, absent from release builds: tools/qa/release_check.py
    /// proves it on the built assemblies). With -ochre-dev-stage N on the command line, or Ochrebound > Dev > World Stage
    /// in the editor, each loaded scene is shown at Stage N: the stage's world events are recorded on a COPY of the
    /// player's ledger (the real save is never touched), WorldStageHarness reports which slots change, and every
    /// WorldSlot swaps to its variant in place. Variants with no art in Milestone 1 are reported, never faked.
    /// </summary>
    public static class DevWorldStage
    {
        public const string Arg = "-ochre-dev-stage";
        public static WorldStageHarness.Report LastReport { get; private set; }
        public static string LastLog { get; private set; }

        public static int Requested()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, Arg);
            int stage = i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int n) ? n : 0;
#if UNITY_EDITOR
            stage = Math.Max(stage, UnityEditor.SessionState.GetInt("ochre.dev_stage", 0));
#endif
            return Math.Max(0, Math.Min(4, stage));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded += (s, m) => Apply(Requested());
            Apply(Requested());
        }

        /// <summary>Show the loaded scene at a stage (0 = as shipped). Returns the log line.</summary>
        public static string Apply(int stage)
        {
            if (stage <= 0) return null;
            var slots = UnityEngine.Object.FindObjectsByType<WorldSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (slots.Length == 0) return null;
            var svc = ProgressService.Instance;
            var dev = new Progression(svc.Catalog, svc.Progression.Ledger);     // a copy: nothing is saved
            var manifest = StageManifest.Margin();
            LastReport = WorldStageHarness.Raise(dev, manifest, stage);
            var view = new WorldEvolutionService(manifest, cap: 4);
            var shown = slots.OrderBy(s => s.Id, StringComparer.Ordinal).Select(s =>
            {
                string v = view.VariantOf(s.Id, dev.State);
                return s.Show(v) ? $"{s.Id}={v}" : $"{s.Id}={v} (no art in M1)";
            });
            LastLog = $"Ochrebound dev stage {stage}: recorded [{string.Join(", ", LastReport.Recorded)}]; " +
                      $"slots [{string.Join(", ", shown)}]; player view unchanged: {LastReport.PlayerChanges.Count == 0}";
            Debug.Log(LastLog);
            return LastLog;
        }
    }
}
#endif
