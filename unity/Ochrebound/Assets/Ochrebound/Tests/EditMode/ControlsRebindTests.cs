using NUnit.Framework;
using Ochrebound.Core.Settings;
using Ochrebound.Game;

namespace Ochrebound.Tests.EditMode
{
    public sealed class ControlsRebindTests
    {
        [SetUp]
        public void SetUp()
        {
            GameControls.ResetDefaults();
        }

        [TearDown]
        public void TearDown()
        {
            GameControls.ResetDefaults();
        }

        [Test]
        public void DefaultStateSerializesEmptyAndMatchesAuthoredKeys()
        {
            Assert.That(GameControls.AllDefault(), Is.True);
            Assert.That(GameControls.SaveOverrides(), Is.EqualTo(""));
            Assert.That(GameControls.KeyShort("left"), Is.EqualTo("A"));
            Assert.That(GameControls.KeyShort("right"), Is.EqualTo("D"));
            Assert.That(GameControls.KeyShort("jump"), Is.EqualTo("Space"));
            Assert.That(GameControls.KeyShort("climb"), Is.EqualTo("W"));
            Assert.That(GameControls.KeyShort("descend"), Is.EqualTo("S"));
            Assert.That(GameControls.KeyShort("interact"), Is.EqualTo("E"));
            Assert.That(GameControls.KeyShort("stitch"), Is.EqualTo("Q"));
            Assert.That(GameControls.KeyShort("rest"), Is.EqualTo("R"));
            Assert.That(GameControls.KeyShort("beckon"), Is.EqualTo("C"));
            Assert.That(GameControls.KeyShort("hour"), Is.EqualTo("H"));
            Assert.That(GameControls.KeyShort("viewfinder"), Is.EqualTo("V"));
            Assert.That(GameControls.KeyShort("ledger"), Is.EqualTo("L"));
            Assert.That(GameControls.KeyShort("postcard"), Is.EqualTo("P"));
        }

        [Test]
        public void RebindPersistsDeterministicallyAcrossFreshMapRebuild()
        {
            var stitch = GameControls.FindRow("stitch");
            var jump = GameControls.FindRow("jump");
            Assert.That(GameControls.TryBind(stitch, "<Keyboard>/f", out string sw1, out string err1), Is.True);
            Assert.That(sw1, Is.Null); Assert.That(err1, Is.Null);
            Assert.That(GameControls.TryBind(jump, "<Keyboard>/k", out string sw2, out string err2), Is.True);
            Assert.That(sw2, Is.Null); Assert.That(err2, Is.Null);

            string json = GameControls.SaveOverrides();
            Assert.That(json, Is.EqualTo("{\"jump\":\"<Keyboard>/k\",\"stitch\":\"<Keyboard>/f\"}"),
                "canonical sorted slot-map JSON, independent of ephemeral InputAction binding GUIDs");

            // Fresh rebuild (simulates app restart or device change)
            GameControls.Fresh();
            Assert.That(GameControls.KeyShort("stitch"), Is.EqualTo("F"));
            Assert.That(GameControls.KeyShort("jump"), Is.EqualTo("K"));

            // Reset then reload from JSON
            GameControls.ResetDefaults();
            Assert.That(GameControls.KeyShort("stitch"), Is.EqualTo("Q"));
            GameControls.LoadOverrides(json);
            Assert.That(GameControls.KeyShort("stitch"), Is.EqualTo("F"));
            Assert.That(GameControls.KeyShort("jump"), Is.EqualTo("K"));
        }

        [Test]
        public void ConflictAtomicallySwapsKeysWithoutLeavingAnyActionUnbound()
        {
            var stitch = GameControls.FindRow("stitch");
            var left = GameControls.FindRow("left");

            Assert.That(GameControls.TryBind(stitch, "<Keyboard>/a", out string swapped, out string reject), Is.True);
            Assert.That(reject, Is.Null);
            Assert.That(swapped, Is.EqualTo("Walk left"));
            Assert.That(GameControls.KeyShort("stitch"), Is.EqualTo("A"));
            Assert.That(GameControls.KeyShort("left"), Is.EqualTo("Q"));

            // Round-trip swap JSON cleanly
            string json = GameControls.SaveOverrides();
            GameControls.ResetDefaults();
            GameControls.LoadOverrides(json);
            Assert.That(GameControls.KeyShort("stitch"), Is.EqualTo("A"));
            Assert.That(GameControls.KeyShort("left"), Is.EqualTo("Q"));
        }

        [Test]
        public void BindingOntoSecondaryArrowOrTabSuppressesSecondaryUntilFreed()
        {
            var jump = GameControls.FindRow("jump");
            var climb = GameControls.FindRow("climb");
            Assert.That(GameControls.SecondaryActive("climb"), Is.True);

            // Claim Up Arrow for Jump -> Climb's secondary Up Arrow must yield so Up Arrow never double-triggers
            Assert.That(GameControls.TryBind(jump, "<Keyboard>/upArrow", out _, out _), Is.True);
            Assert.That(GameControls.KeyShort("jump"), Is.EqualTo("\u2191"));
            Assert.That(GameControls.SecondaryActive("climb"), Is.False, "Climb secondary Up Arrow suppressed while Jump claims it");
            Assert.That(GameControls.RowValueDisplay(climb), Does.Not.Contain("\u2191"));

            // Free Up Arrow -> Climb secondary automatically restored
            Assert.That(GameControls.TryBind(jump, "<Keyboard>/space", out _, out _), Is.True);
            Assert.That(GameControls.SecondaryActive("climb"), Is.True);
            Assert.That(GameControls.RowValueDisplay(climb), Does.Contain("\u2191"));
        }

        [TestCase("<Keyboard>/escape")]
        [TestCase("<Keyboard>/leftShift")]
        [TestCase("<Keyboard>/rightShift")]
        [TestCase("<Keyboard>/shift")]
        [TestCase("<Keyboard>/numLock")]
        [TestCase("<Keyboard>/capsLock")]
        [TestCase("<Keyboard>/scrollLock")]
        [TestCase("<Keyboard>/leftMeta")]
        [TestCase("<Keyboard>/rightMeta")]
        [TestCase("<Keyboard>/f1")]
        [TestCase("<Keyboard>/f5")]
        [TestCase("<Keyboard>/f11")]
        [TestCase("<Keyboard>/f12")]
        [TestCase("<Mouse>/leftButton")]
        [TestCase("")]
        public void ReservedAndNonKeyboardPathsAreRejectedWithClearReason(string badPath)
        {
            var stitch = GameControls.FindRow("stitch");
            Assert.That(GameControls.TryBind(stitch, badPath, out _, out string reason), Is.False, $"must reject {badPath}");
            Assert.That(reason, Is.Not.Null.And.Not.Empty);
            Assert.That(GameControls.KeyShort("stitch"), Is.EqualTo("Q"), "previous binding kept intact on rejection");
        }

        [Test]
        public void CorruptAndLegacyJsonNeverThrowAndScrubReservedKeys()
        {
            Assert.DoesNotThrow(() => GameControls.LoadOverrides("{not valid json"));
            Assert.That(GameControls.AllDefault(), Is.True);

            // Hand-edited JSON attempting to bind Shift or F5 is scrubbed cleanly
            GameControls.LoadOverrides("{\"stitch\":\"<Keyboard>/leftShift\",\"jump\":\"<Keyboard>/f5\",\"rest\":\"<Keyboard>/t\"}");
            Assert.That(GameControls.KeyShort("stitch"), Is.EqualTo("Q"));
            Assert.That(GameControls.KeyShort("jump"), Is.EqualTo("Space"));
            Assert.That(GameControls.KeyShort("rest"), Is.EqualTo("T"));

            // Legacy empty Unity override JSON doesn't throw
            Assert.DoesNotThrow(() => GameControls.LoadOverrides("{\"bindings\":[]}"));
            Assert.That(GameControls.AllDefault(), Is.True);
        }

        [Test]
        public void ControlsChangeTouchesOnlyControlsDomain()
        {
            var baseSet = new GameSettings();
            var nextSet = baseSet.Clamped();
            nextSet.Bindings = "{\"stitch\":\"<Keyboard>/f\"}";
            var diff = nextSet.DiffFrom(baseSet);
            Assert.That(diff, Is.EqualTo(SettingsDomain.Controls), "mutating Bindings must only dirty SettingsDomain.Controls");
        }
    }
}
