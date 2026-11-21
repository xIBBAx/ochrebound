using System.IO;
using System.Linq;
using NUnit.Framework;
using Ochrebound.Core.Progress;
using Ochrebound.Core.World;

namespace Ochrebound.Tests
{
    /// <summary>The dev-only Stage 0 -> 1 harness: deterministic, idempotent, replayable, invisible to players in M1.</summary>
    public class WorldStageTests
    {
        [Test]
        public void StageOneChangesEveryDistrictForTheDevViewAndNothingForPlayers()
        {
            var c = Catalog.Milestone1(); var p = new Progression(c); var m = StageManifest.Margin();
            var r = WorldStageHarness.Raise(p, m, 1);
            Assert.That(r.Recorded, Is.EqualTo(new[] { "bridge.handrails_braced", "market.lanterns_hung" }), "manifest order, deterministic");
            Assert.That(r.DevChanges.Select(x => x.ToString()), Is.EquivalentTo(new[]
                { "market.lamps: oil_lamps -> lantern_line", "market.board: notice_board -> checked_board", "bridge.rails: rope_rails -> braced_rails", "bridge.lift: none -> rope_lift" }));
            Assert.That(r.PlayerChanges, Is.Empty, "Milestone 1 shows players Stage 0");
            Assert.That(p.State.Inkmarks, Is.EqualTo(0), "the town does not change for Inkmarks, and Inkmarks do not change");
        }

        [Test]
        public void RaisingTwiceChangesNothingTheSecondTime()
        {
            var c = Catalog.Milestone1(); var p = new Progression(c); var m = StageManifest.Margin();
            WorldStageHarness.Raise(p, m, 1);
            var again = WorldStageHarness.Raise(p, m, 1);
            Assert.That(again.Recorded, Is.Empty); Assert.That(again.Refused, Has.Count.EqualTo(2)); Assert.That(again.DevChanges, Is.Empty);
        }

        [Test]
        public void TheStageComesBackFromTheSave()
        {
            var c = Catalog.Milestone1(); var p = new Progression(c); var m = StageManifest.Margin();
            WorldStageHarness.Raise(p, m, 1);
            var path = Path.Combine(Path.GetTempPath(), "ochre_stage_" + System.Guid.NewGuid().ToString("N") + ".ochre");
            try
            {
                var store = new SaveStore(path); store.Write(p.Ledger, c);
                var back = new Progression(c, store.Load(c, out var st, out _));
                Assert.That(st, Is.EqualTo(LoadStatus.Loaded));
                var dev = new WorldEvolutionService(m, cap: 4);
                Assert.That(dev.Resolve(back.State), Is.EqualTo(dev.Resolve(p.State)));
            }
            finally { foreach (var f in Directory.GetFiles(Path.GetDirectoryName(path), Path.GetFileName(path) + "*")) File.Delete(f); }
        }

        [Test]
        public void StageZeroIsTheShippedTown()
        {
            var c = Catalog.Milestone1(); var p = new Progression(c); var m = StageManifest.Margin();
            var r = WorldStageHarness.Raise(p, m, 0);
            Assert.That(r.Recorded, Is.Empty); Assert.That(r.DevChanges, Is.Empty);
        }
    }
}
