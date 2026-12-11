namespace Ochrebound.Core.Ui
{
    /// <summary>Where the keyboard's (or the pad's) focus is in the Options: the row of leaf names, the leaf's own lines, or
    /// the footer's words (SAVE, DISCARD, and KEEP EDITING while the footer asks).</summary>
    public enum FocusZone { Tabs, Rows, Footer }

    /// <summary>What the caller must do after a key: nothing, show another leaf, step a line's value, act on a line, or act
    /// on a footer word.</summary>
    public enum NavKind { None, TabSwitched, AdjustRow, ActivateRow, FooterAct }

    public readonly struct NavResult
    {
        public readonly NavKind Kind;
        /// <summary>TabSwitched: the new leaf. AdjustRow: the step (-1 or +1). ActivateRow: the line. FooterAct: the word.</summary>
        public readonly int Value;
        public NavResult(NavKind kind, int value) { Kind = kind; Value = value; }
        public static readonly NavResult None = new NavResult(NavKind.None, 0);
    }

    /// <summary>
    /// The Options' focus, one model for keys, pad and pointer (11 Dec 2026). The fault it replaces: RIGHT on PERFORMANCE
    /// turned the leaf, the new leaf's lines were built under a pointer that had not moved, and the pointer's arrival on a
    /// line took the focus down into the list, so the next RIGHT changed a value instead of turning the leaf. Here every
    /// input names a zone and only acts inside it:
    ///   Tabs: Left / Right turn the leaf (wrapping) and the focus stays on the leaf names; Down or Confirm go to the leaf's
    ///         first line that can be changed; Up does nothing.
    ///   Rows: Up / Down go between the lines that can be changed (a fixed line is passed over); Up from the first goes back
    ///         to the leaf names; Down from the last goes to the footer. Left / Right only step the line's own value (a line
    ///         that is only an action, a key to rebind, takes no step); they never move the focus.
    ///   Footer: Left / Right go between its words; Up goes back to the last line; Confirm acts.
    ///   Asking (leaving with unsaved changes): only the footer answers, its three words in a row.
    /// Engine-free and allocation-free after construction; the tests drive it directly.
    /// </summary>
    public sealed class OptionsNav
    {
        public const int MaxRows = 64;
        readonly bool[] interactive = new bool[MaxRows], adjustable = new bool[MaxRows];

        public int TabCount { get; }
        public int Tab { get; private set; }
        public FocusZone Zone { get; private set; } = FocusZone.Tabs;
        /// <summary>The focused line (Rows), else -1.</summary>
        public int Row { get; private set; } = -1;
        public int FooterIndex { get; private set; }
        public int RowCount { get; private set; }
        public bool Asking { get; private set; }
        public int FooterCount => Asking ? 3 : 2;

        public OptionsNav(int tabs) { TabCount = tabs < 1 ? 1 : tabs; }

        /// <summary>The shown leaf's lines are about to be listed (AddRow for each, in order).</summary>
        public void BeginRows() { RowCount = 0; }

        /// <summary>One line of the shown leaf: can the focus land on it, and does Left / Right step its value.</summary>
        public void AddRow(bool canFocus, bool canAdjust)
        {
            if (RowCount >= MaxRows) return;
            interactive[RowCount] = canFocus; adjustable[RowCount] = canFocus && canAdjust;
            RowCount++;
        }

        /// <summary>The lines are listed: a focus left on a line that is gone (or fixed) moves to the nearest one.</summary>
        public void EndRows()
        {
            if (Zone != FocusZone.Rows) return;
            if (Row >= 0 && Row < RowCount && interactive[Row]) return;
            int r = NextRow(Row < 0 ? -1 : Row - 1, 1);
            if (r < 0) r = NextRow(RowCount, -1);
            if (r < 0) { Zone = FocusZone.Tabs; Row = -1; } else Row = r;
        }

        public bool IsInteractive(int i) => i >= 0 && i < RowCount && interactive[i];
        public bool IsAdjustable(int i) => i >= 0 && i < RowCount && adjustable[i];

        /// <summary>The Options open (or a test starts): this leaf, the focus on its first line (or on the leaf names when it
        /// has none), nothing asked.</summary>
        public void Open(int tab, bool focusTabs)
        {
            Tab = Wrap(tab); Asking = false; FooterIndex = 0;
            if (focusTabs) { Zone = FocusZone.Tabs; Row = -1; return; }
            Zone = FocusZone.Rows; Row = -1; EndRows();
        }

        public NavResult Vertical(int d)
        {
            if (d == 0) return NavResult.None;
            d = d < 0 ? -1 : 1;
            if (Asking) { FooterIndex = Clamp(FooterIndex + d, 0, FooterCount - 1); return NavResult.None; }
            switch (Zone)
            {
                case FocusZone.Tabs:
                    if (d > 0) EnterBody();
                    return NavResult.None;
                case FocusZone.Rows:
                    {
                        int r = NextRow(Row, d);
                        if (r >= 0) Row = r;
                        else if (d < 0) { Zone = FocusZone.Tabs; Row = -1; }
                        else { Zone = FocusZone.Footer; FooterIndex = 0; Row = -1; }
                        return NavResult.None;
                    }
                default:
                    if (d < 0)
                    {
                        int r = LastRow();
                        if (r >= 0) { Zone = FocusZone.Rows; Row = r; } else { Zone = FocusZone.Tabs; Row = -1; }
                    }
                    return NavResult.None;
            }
        }

        public NavResult Horizontal(int d)
        {
            if (d == 0) return NavResult.None;
            d = d < 0 ? -1 : 1;
            if (Asking || Zone == FocusZone.Footer) { FooterIndex = Clamp(FooterIndex + d, 0, FooterCount - 1); return NavResult.None; }
            if (Zone == FocusZone.Tabs) { Tab = Wrap(Tab + d); return new NavResult(NavKind.TabSwitched, Tab); }
            return IsAdjustable(Row) ? new NavResult(NavKind.AdjustRow, d) : NavResult.None;
        }

        public NavResult Confirm()
        {
            if (Asking || Zone == FocusZone.Footer) return new NavResult(NavKind.FooterAct, FooterIndex);
            if (Zone == FocusZone.Tabs) { EnterBody(); return NavResult.None; }
            return IsInteractive(Row) ? new NavResult(NavKind.ActivateRow, Row) : NavResult.None;
        }

        /// <summary>Tab, Q / E or the shoulder buttons: the leaf turns from wherever the focus was, and the focus goes to the
        /// leaf names (the lines it was on are gone). Not while the footer asks.</summary>
        public NavResult TurnLeaf(int d)
        {
            if (d == 0 || Asking) return NavResult.None;
            Tab = Wrap(Tab + (d < 0 ? -1 : 1)); Zone = FocusZone.Tabs; Row = -1;
            return new NavResult(NavKind.TabSwitched, Tab);
        }

        /// <summary>The pointer on a line (only a pointer that really moved: HoverGate). Fixed lines take no focus.</summary>
        public bool PointRow(int i)
        {
            if (Asking || !IsInteractive(i)) return false;
            Zone = FocusZone.Rows; Row = i; return true;
        }

        /// <summary>A click on a leaf name: that leaf, the focus on the names.</summary>
        public NavResult ClickTab(int t)
        {
            if (Asking) return NavResult.None;
            Zone = FocusZone.Tabs; Row = -1;
            int w = Wrap(t);
            if (w == Tab) return NavResult.None;
            Tab = w; return new NavResult(NavKind.TabSwitched, Tab);
        }

        public bool PointFooter(int k)
        {
            if (k < 0 || k >= FooterCount) return false;
            Zone = FocusZone.Footer; FooterIndex = k; Row = -1; return true;
        }

        /// <summary>Leaving with unsaved changes: the footer asks, SAVE chosen.</summary>
        public void Ask() { Asking = true; Zone = FocusZone.Footer; FooterIndex = 0; Row = -1; }

        /// <summary>KEEP EDITING (or the ask answered): the focus goes back to the leaf's first line.</summary>
        public void EndAsk() { Asking = false; Zone = FocusZone.Rows; Row = -1; EndRows(); }

        void EnterBody()
        {
            int r = NextRow(-1, 1);
            if (r >= 0) { Zone = FocusZone.Rows; Row = r; }
            else { Zone = FocusZone.Footer; FooterIndex = 0; Row = -1; }
        }

        int NextRow(int from, int d)
        {
            for (int i = from + d; i >= 0 && i < RowCount; i += d) if (interactive[i]) return i;
            return -1;
        }

        int LastRow() => NextRow(RowCount, -1);
        int Wrap(int t) => ((t % TabCount) + TabCount) % TabCount;
        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
