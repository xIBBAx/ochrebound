using NUnit.Framework;
using Ochrebound.Core.Ui;

namespace Ochrebound.Tests
{
    /// <summary>
    /// The pages' input rules, engine-free (11 Dec 2026): the Options' focus by zone (the leaf names never give their focus
    /// to a line on Left / Right), the pointer that must move before it takes the focus, light dismissal by a backdrop only
    /// for a press begun and ended on it, one Back per key-down, the world's clock held by owners, and held-key repeat.
    /// </summary>
    public class UiRulesTests
    {
        // a leaf as the Options build it: lines that can be stepped, a fixed one, an action-only one
        static OptionsNav Leaf(params (bool focus, bool adjust)[] rows)
        {
            var n = new OptionsNav(3);
            n.Open(0, true);
            Lines(n, rows);
            return n;
        }

        static void Lines(OptionsNav n, params (bool focus, bool adjust)[] rows)
        {
            n.BeginRows();
            foreach (var r in rows) n.AddRow(r.focus, r.adjust);
            n.EndRows();
        }

        static readonly (bool, bool)[] Performance = { (true, true), (true, true), (true, true), (true, true), (true, true), (true, true) };
        static readonly (bool, bool)[] Display = { (true, true), (true, true), (true, true), (false, false), (true, true) };   // a fixed line inside
        static readonly (bool, bool)[] Controls = { (true, false), (true, false), (true, false) };                            // keys to rebind: actions

        [Test]
        public void RightAndLeftOnTheLeafNamesTurnTheLeafAndKeepTheFocusThere()
        {
            var n = Leaf(Performance);
            int[] want = { 1, 2, 0, 1 };
            foreach (int w in want)
            {
                var r = n.Horizontal(1);
                Assert.That(r.Kind, Is.EqualTo(NavKind.TabSwitched), "RIGHT on the names turns the leaf");
                Assert.That(r.Value, Is.EqualTo(w));
                Lines(n, w == 0 ? Performance : w == 1 ? Display : Controls);          // the new leaf is built under the focus
                Assert.That(n.Zone, Is.EqualTo(FocusZone.Tabs), "the focus never drops into the new leaf's lines");
                Assert.That(n.Tab, Is.EqualTo(w));
                Assert.That(n.Row, Is.EqualTo(-1));
            }
            foreach (int w in new[] { 0, 2, 1, 0 })
            {
                var r = n.Horizontal(-1);
                Assert.That(r.Kind, Is.EqualTo(NavKind.TabSwitched)); Assert.That(r.Value, Is.EqualTo(w));
                Lines(n, w == 0 ? Performance : w == 1 ? Display : Controls);
                Assert.That(n.Zone, Is.EqualTo(FocusZone.Tabs), "LEFT wraps round the three leaves on the names");
            }
        }

        [Test]
        public void UpOnTheNamesDoesNothingAndDownOrConfirmEnterTheFirstLine()
        {
            var n = Leaf(Performance);
            Assert.That(n.Vertical(-1).Kind, Is.EqualTo(NavKind.None));
            Assert.That(n.Zone, Is.EqualTo(FocusZone.Tabs), "UP from the names goes nowhere hidden");
            n.Vertical(1);
            Assert.That(n.Zone, Is.EqualTo(FocusZone.Rows)); Assert.That(n.Row, Is.EqualTo(0));
            n.Vertical(-1);
            Assert.That(n.Zone, Is.EqualTo(FocusZone.Tabs), "UP from the first line returns to the active leaf's name");
            Assert.That(n.Tab, Is.EqualTo(0));
            Assert.That(n.Confirm().Kind, Is.EqualTo(NavKind.None));
            Assert.That(n.Zone, Is.EqualTo(FocusZone.Rows), "Confirm on the name enters the leaf");
            Assert.That(n.Row, Is.EqualTo(0));
        }

        [Test]
        public void FirstLineIsTheFirstThatCanBeChanged()
        {
            var n = Leaf((false, false), (true, true));
            n.Vertical(1);
            Assert.That(n.Row, Is.EqualTo(1), "a fixed first line is passed over");
        }

        [Test]
        public void LeftAndRightOnALineOnlyStepItsValue()
        {
            var n = Leaf(Performance);
            n.Vertical(1); n.Vertical(1);
            Assert.That(n.Row, Is.EqualTo(1));
            var r = n.Horizontal(1);
            Assert.That(r.Kind, Is.EqualTo(NavKind.AdjustRow)); Assert.That(r.Value, Is.EqualTo(1));
            r = n.Horizontal(-1);
            Assert.That(r.Kind, Is.EqualTo(NavKind.AdjustRow)); Assert.That(r.Value, Is.EqualTo(-1));
            Assert.That(n.Zone, Is.EqualTo(FocusZone.Rows)); Assert.That(n.Row, Is.EqualTo(1)); Assert.That(n.Tab, Is.EqualTo(0));
        }

        [Test]
        public void AnActionLineTakesNoStepAndKeepsTheFocus()
        {
            var n = Leaf(Controls);
            n.Vertical(1);
            Assert.That(n.Horizontal(1).Kind, Is.EqualTo(NavKind.None), "a key to rebind has no value to step");
            Assert.That(n.Zone, Is.EqualTo(FocusZone.Rows)); Assert.That(n.Row, Is.EqualTo(0));
            var c = n.Confirm();
            Assert.That(c.Kind, Is.EqualTo(NavKind.ActivateRow)); Assert.That(c.Value, Is.EqualTo(0));
        }

        [Test]
        public void UpAndDownPassOverFixedLinesAndReachTheFooter()
        {
            var n = Leaf(Display);
            n.Vertical(1); n.Vertical(1); n.Vertical(1);
            Assert.That(n.Row, Is.EqualTo(2));
            n.Vertical(1);
            Assert.That(n.Row, Is.EqualTo(4), "the fixed line (3) is never focused");
            n.Vertical(1);
            Assert.That(n.Zone, Is.EqualTo(FocusZone.Footer)); Assert.That(n.FooterIndex, Is.EqualTo(0));
            n.Horizontal(1);
            Assert.That(n.FooterIndex, Is.EqualTo(1), "Left / Right go between SAVE and DISCARD");
            n.Horizontal(1);
            Assert.That(n.FooterIndex, Is.EqualTo(1), "and stop at the last word (KEEP EDITING is not there)");
            var act = n.Confirm();
            Assert.That(act.Kind, Is.EqualTo(NavKind.FooterAct)); Assert.That(act.Value, Is.EqualTo(1));
            n.Vertical(-1);
            Assert.That(n.Zone, Is.EqualTo(FocusZone.Rows)); Assert.That(n.Row, Is.EqualTo(4), "UP from the footer is the last line");
        }

        [Test]
        public void TurningTheLeafFromALineFocusesTheNames()
        {
            var n = Leaf(Performance);
            n.Vertical(1); n.Vertical(1);
            var r = n.TurnLeaf(1);
            Assert.That(r.Kind, Is.EqualTo(NavKind.TabSwitched)); Assert.That(n.Tab, Is.EqualTo(1));
            Lines(n, Display);
            Assert.That(n.Zone, Is.EqualTo(FocusZone.Tabs), "the line the focus was on is gone");
        }

        [Test]
        public void HiddenLeafLinesAreUnreachable()
        {
            var n = Leaf(Performance);
            n.Horizontal(1); Lines(n, Controls);                    // three lines now
            Assert.That(n.PointRow(5), Is.False, "a line of the leaf that is no longer shown takes no focus");
            n.Vertical(1); n.Vertical(1); n.Vertical(1); n.Vertical(1);
            Assert.That(n.Zone, Is.EqualTo(FocusZone.Footer), "Down past the last of the three goes to the footer, never to a hidden line");
        }

        [Test]
        public void TheAskOnlyAnswersInTheFooter()
        {
            var n = Leaf(Performance);
            n.Vertical(1);
            n.Ask();
            Assert.That(n.Zone, Is.EqualTo(FocusZone.Footer)); Assert.That(n.FooterCount, Is.EqualTo(3));
            Assert.That(n.TurnLeaf(1).Kind, Is.EqualTo(NavKind.None), "no leaf turns while asked");
            Assert.That(n.PointRow(2), Is.False, "the pointer cannot leave the ask");
            Assert.That(n.ClickTab(2).Kind, Is.EqualTo(NavKind.None));
            n.Horizontal(1); n.Vertical(1);
            Assert.That(n.FooterIndex, Is.EqualTo(2));
            var r = n.Confirm();
            Assert.That(r.Kind, Is.EqualTo(NavKind.FooterAct)); Assert.That(r.Value, Is.EqualTo(2));
            n.EndAsk();
            Assert.That(n.Asking, Is.False); Assert.That(n.Zone, Is.EqualTo(FocusZone.Rows)); Assert.That(n.Row, Is.EqualTo(0));
        }

        [Test]
        public void AClickOnTheShownLeafNameKeepsItAndFocusesTheNames()
        {
            var n = Leaf(Performance);
            n.Vertical(1);
            Assert.That(n.ClickTab(0).Kind, Is.EqualTo(NavKind.None));
            Assert.That(n.Zone, Is.EqualTo(FocusZone.Tabs));
            var r = n.ClickTab(2);
            Assert.That(r.Kind, Is.EqualTo(NavKind.TabSwitched)); Assert.That(r.Value, Is.EqualTo(2));
        }

        [Test]
        public void AResetFocusOnALineThatIsGoneMovesToTheNearest()
        {
            var n = new OptionsNav(3);
            n.Open(0, false);
            Lines(n, Performance);
            for (int i = 0; i < 6; i++) n.Vertical(1);                                        // row 5
            Assert.That(n.Row, Is.EqualTo(5));
            Lines(n, Controls);                                                               // Discard rebuilt a shorter leaf
            Assert.That(n.Row, Is.EqualTo(2), "the focus lands on the nearest line that exists (the last of three)");
        }

        // ---------------------------------------------------------------- the pointer, the backdrop, Back, the clock

        [Test]
        public void ARestingPointerNeverTakesTheFocusFromTheKeys()
        {
            var h = new HoverGate();
            h.Pointer(400, 300);
            Assert.That(h.Accepts, Is.True, "the pointer leads until a key is pressed");
            h.Keyed();
            for (int i = 0; i < 10; i++) { h.Pointer(400, 300); Assert.That(h.Accepts, Is.False, "a page rebuilt under it is not a move"); }
            h.Pointer(400.3f, 300.2f);
            Assert.That(h.Accepts, Is.False, "sub-pixel jitter is not a move");
            h.Pointer(406, 300);
            Assert.That(h.Accepts, Is.True, "a real move hands the focus back");
        }

        [Test]
        public void TheBackdropClosesOnlyForAPressBegunAndEndedOnIt()
        {
            var d = new OutsideDismiss();
            d.Down(true); Assert.That(d.Up(true), Is.True, "outside, then outside: close");
            d.Down(false); Assert.That(d.Up(true), Is.False, "a drag from the card (a slider) released outside: stays");
            d.Down(true); Assert.That(d.Up(false), Is.False, "pressed outside, released on the card: stays");
            d.Down(false); Assert.That(d.Up(false), Is.False);
            d.Down(true); d.Cancel(); Assert.That(d.Up(true), Is.False, "a cancelled press (the page went) closes nothing");
            Assert.That(d.Up(true), Is.False, "a release with no press closes nothing");
        }

        [Test]
        public void OneBackPerKeyDown()
        {
            var b = new BackLatch();
            Assert.That(b.TryTake(10), Is.True, "the topmost page takes it");
            Assert.That(b.TryTake(10), Is.False, "the page under it, the same frame, does not");
            Assert.That(b.TakenOn(10), Is.True);
            Assert.That(b.TryTake(11), Is.True, "the next press is a new Back");
            for (int f = 12; f < 112; f++) { Assert.That(b.TryTake(f), Is.True); Assert.That(b.TryTake(f), Is.False); }
        }

        [Test]
        public void TheWorldRunsOnlyWhenNobodyHoldsItsClock()
        {
            var t = new TimeHolds(); object pause = new object(), viewfinder = new object();
            Assert.That(t.Set(viewfinder, true), Is.True); Assert.That(t.Frozen, Is.True);
            Assert.That(t.Set(pause, true), Is.False, "already frozen");
            Assert.That(t.Set(viewfinder, false), Is.False, "the Viewfinder letting go does not start the world under the pause");
            Assert.That(t.Frozen, Is.True);
            Assert.That(t.Set(pause, false), Is.True); Assert.That(t.Frozen, Is.False);
            t.Set(pause, true); t.Set(pause, true);
            Assert.That(t.Count, Is.EqualTo(1), "a hold twice is one hold");
            t.Set(pause, false);
            Assert.That(t.Frozen, Is.False, "and one let-go frees it");
            t.Set(viewfinder, true);
            Assert.That(t.Prune(o => o == viewfinder), Is.True, "a destroyed holder lets go by itself");
            Assert.That(t.Frozen, Is.False);
            Assert.That(t.Set(null, true), Is.False);
        }

        [Test]
        public void RapidOpenAndCloseLeavesNoHold()
        {
            var t = new TimeHolds(); object[] owners = { new object(), new object(), new object() };
            var rng = new System.Random(7);
            var held = new bool[3];
            for (int i = 0; i < 2000; i++) { int k = rng.Next(3); held[k] = rng.Next(2) == 0; t.Set(owners[k], held[k]); Assert.That(t.Frozen, Is.EqualTo(held[0] || held[1] || held[2])); }
            for (int k = 0; k < 3; k++) t.Set(owners[k], false);
            Assert.That(t.Frozen, Is.False); Assert.That(t.Count, Is.EqualTo(0));
        }

        [Test]
        public void AHeldDirectionStepsThenRepeats()
        {
            var r = new NavRepeat { Delay = 0.4f, Rate = 0.1f };
            Assert.That(r.Tick(1, 0.016f), Is.EqualTo(1), "one step on the press");
            int steps = 0;
            for (int i = 0; i < 24; i++) steps += r.Tick(1, 0.0166f);         // 0.4 s held
            Assert.That(steps, Is.EqualTo(0), "nothing until the delay");
            for (int i = 0; i < 60; i++) steps += r.Tick(1, 0.0166f);         // 1 s more
            Assert.That(steps, Is.InRange(9, 11), "then about ten a second");
            Assert.That(r.Tick(0, 0.016f), Is.EqualTo(0));
            Assert.That(r.Tick(-1, 0.016f), Is.EqualTo(-1), "the other way is a new press");
            r.Reset();
            Assert.That(r.Tick(-1, 0.016f), Is.EqualTo(-1), "after a reset (focus lost) a held key starts over");
        }

        [Test]
        public void EveryPressStepsOnceEvenInsideOneSlowFrame()
        {
            var q = new TapQueue();
            Assert.That(q.Step(1, 0, false), Is.EqualTo(1), "a quick tap (down and up in one frame): one step");
            Assert.That(q.Step(0, 0, false), Is.EqualTo(0), "and nothing after it");
            Assert.That(q.Step(2, 0, false), Is.EqualTo(1), "two taps in one slow frame: one step now");
            Assert.That(q.Step(0, 0, false), Is.EqualTo(1), "and the second the next frame");
            Assert.That(q.Step(0, 0, false), Is.EqualTo(0), "then nothing");
            Assert.That(q.Step(1, 1, true), Is.EqualTo(1), "a press still held: the hold's own step is that press");
            Assert.That(q.Step(0, 0, false), Is.EqualTo(0), "never stepped twice");
            Assert.That(q.Step(2, 1, true), Is.EqualTo(1), "a tap then a press held, in one frame: one step now");
            Assert.That(q.Step(0, 0, false), Is.EqualTo(1), "the other the next frame");
            Assert.That(q.Step(0, 1, false), Is.EqualTo(1), "the hold's repeats go on as before");
            Assert.That(q.Step(-1, 0, false), Is.EqualTo(-1), "the other way");
            Assert.That(q.Step(9, 0, false), Is.EqualTo(1), "a burst");
            int more = 0; for (int i = 0; i < 10; i++) more += q.Step(0, 0, false);
            Assert.That(more, Is.EqualTo(TapQueue.Most - 1), "never runs on past its limit");
            q.Step(3, 0, false); q.Clear();
            Assert.That(q.Step(0, 0, false), Is.EqualTo(0), "cleared when the menu closes");
        }
    }
}
