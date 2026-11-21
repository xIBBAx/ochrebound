using System.IO;
using System.Linq;
using NUnit.Framework;
using Ochrebound.Core.Progress;

namespace Ochrebound.Tests
{
    public class AtelierTests
    {
        [Test]
        public void FreshSaveWearsTheStartersAndLocksSealItems()
        {
            var c = Catalog.Milestone1();
            var p = new Progression(c);
            var rows = AtelierModel.Rows(c, p.State, "ishia");
            Assert.That(rows.Where(r => r.Status == AtelierStatus.Worn).Select(r => r.Item.Id), Is.EquivalentTo(new[] { "scarf_vermilion", "tunic_teal" }));
            Assert.That(rows.Single(r => r.Item.Id == "tunic_ochre").Status, Is.EqualTo(AtelierStatus.NeedsSeal));
            Assert.That(rows.Single(r => r.Item.Id == "scarf_saffron").Status, Is.EqualTo(AtelierStatus.TooDear), "no Inkmarks yet");
        }

        [Test]
        public void SealItemsStayLockedHoweverManyInkmarks()
        {
            var c = Catalog.Milestone1();
            var p = new Progression(c);
            foreach (var claim in c.InkmarkClaims.Keys) Assert.That(p.TryRecord(new LedgerEvent(EventKind.InkmarkClaimed, claim), out _), Is.True);
            var row = AtelierModel.Rows(c, p.State, "kai").Single(r => r.Item.Id == "coat_oxblood");
            Assert.That(row.Status, Is.EqualTo(AtelierStatus.NeedsSeal));
            Assert.That(AtelierModel.Choose(row, "kai"), Is.Empty, "choosing a locked item records nothing");
        }

        [Test]
        public void BuyingAndWearingSurvivesASaveAndReload()
        {
            var c = Catalog.Milestone1();
            var path = Path.Combine(Path.GetTempPath(), $"ochre_atelier_{System.Guid.NewGuid():N}.ochre");
            try
            {
                var store = new SaveStore(path);
                var p = new Progression(c);
                for (int i = 0; i < 3; i++) p.TryRecord(new LedgerEvent(EventKind.InkmarkClaimed, $"margin_token_{i}"), out _);
                var row = AtelierModel.Rows(c, p.State, "ishia").Single(r => r.Item.Id == "scarf_saffron");
                Assert.That(row.Status, Is.EqualTo(AtelierStatus.Affordable));
                foreach (var e in AtelierModel.Choose(row, "ishia")) Assert.That(p.TryRecord(e, out var why), Is.True, why);
                store.Write(p.Ledger, c);
                var again = new Progression(c, store.Load(c, out var status, out _));
                Assert.That(again.State.Equipped["ishia/scarf"], Is.EqualTo("scarf_saffron"));
                Assert.That(again.State.Inkmarks, Is.EqualTo(0), "15 earned, 15 spent");
            }
            finally { foreach (var f in Directory.GetFiles(Path.GetDirectoryName(path), Path.GetFileName(path) + "*")) File.Delete(f); if (File.Exists(path)) File.Delete(path); }
        }
    }
}
