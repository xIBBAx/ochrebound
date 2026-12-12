using System;
using System.Collections.Generic;

namespace Ochrebound.Core.Ui
{
    /// <summary>
    /// The pointer's say over the focus (11 Dec 2026): after a key or the pad has moved the focus, a pointer that has not
    /// moved must not take it back just because a page was rebuilt or slid under it (the Options' RIGHT on PERFORMANCE fault,
    /// and the same "ghost hover" on every list). The pointer counts again the moment it really moves.
    /// </summary>
    public sealed class HoverGate
    {
        float x, y; bool known, keyed;
        /// <summary>A pointer's arrival on something may take the focus.</summary>
        public bool Accepts => !keyed;
        /// <summary>Where the pointer is now (called every frame); a move of more than half a pixel hands it the focus back.</summary>
        public void Pointer(float px, float py)
        {
            if (known && (Math.Abs(px - x) > 0.5f || Math.Abs(py - y) > 0.5f)) keyed = false;
            x = px; y = py; known = true;
        }
        /// <summary>A key or the pad moved the focus: the pointer waits until it moves.</summary>
        public void Keyed() => keyed = true;
        public void Reset() { keyed = false; known = false; }
    }

    /// <summary>
    /// Light dismissal of a page by its backdrop (11 Dec 2026): it closes only when the press began on the backdrop AND was
    /// let go on the backdrop. A drag that starts on the card (a slider, the volume line, a scroll) and ends outside it never
    /// closes anything, and a press that starts outside and ends on the card neither.
    /// </summary>
    public sealed class OutsideDismiss
    {
        bool downOutside;
        public void Down(bool onBackdrop) => downOutside = onBackdrop;
        /// <summary>The release: true when this press should close the page.</summary>
        public bool Up(bool onBackdrop) { bool close = downOutside && onBackdrop; downOutside = false; return close; }
        public void Cancel() => downOutside = false;
    }

    /// <summary>
    /// One Back per press (11 Dec 2026): Esc, Backspace or the pad's East closes the topmost page only. Every page that acts
    /// on Back takes the frame's press first; whoever comes later in the same frame finds it taken, so closing the Viewfinder,
    /// a folio or the Options can never also open the pause page (or close the page under it) on the same key-down.
    /// </summary>
    public sealed class BackLatch
    {
        int taken = int.MinValue;
        public bool TryTake(int frame) { if (frame == taken) return false; taken = frame; return true; }
        public bool TakenOn(int frame) => frame == taken;
        public void Reset() => taken = int.MinValue;
    }

    /// <summary>
    /// Who holds the world's clock still (11 Dec 2026). The pause page, the Viewfinder's Freeze and the older pause each wrote
    /// the time scale themselves, so one could start the world again under another (the Viewfinder closed by a page kept it
    /// at 0, and the menu, which had not frozen it, never let it go). Now each holds and lets go of its own hold, and the
    /// world runs only when nobody holds it.
    /// </summary>
    public sealed class TimeHolds
    {
        readonly List<object> holders = new List<object>(4);
        public bool Frozen => holders.Count > 0;
        public int Count => holders.Count;
        public bool Holds(object owner) => owner != null && holders.Contains(owner);

        /// <summary>Hold (on) or let go (off). True when the world's state (frozen or running) changed.</summary>
        public bool Set(object owner, bool on)
        {
            if (owner == null) return false;
            bool was = Frozen;
            if (on) { if (!holders.Contains(owner)) holders.Add(owner); }
            else holders.Remove(owner);
            return was != Frozen;
        }

        /// <summary>Holders that no longer exist (a destroyed page) let go. True when the world's state changed.</summary>
        public bool Prune(Func<object, bool> gone)
        {
            bool was = Frozen;
            for (int i = holders.Count - 1; i >= 0; i--) if (gone(holders[i])) holders.RemoveAt(i);
            return was != Frozen;
        }

        public void Clear() => holders.Clear();
    }

    /// <summary>
    /// A held direction in a menu (11 Dec 2026): one step on the press, then after a pause one step every few hundredths of a
    /// second, the way a keyboard repeats. Both directions at once cancel. The pad's stick and D-pad and the keys share it.
    /// </summary>
    public sealed class NavRepeat
    {
        public float Delay = 0.42f, Rate = 0.11f;
        int dir; float held;

        /// <summary>The step to take this frame for the direction now held (-1, 0, +1).</summary>
        public int Tick(int heldDir, float dt)
        {
            heldDir = heldDir < 0 ? -1 : heldDir > 0 ? 1 : 0;
            if (heldDir != dir) { dir = heldDir; held = 0f; return heldDir; }
            if (dir == 0) return 0;
            float before = held; held += dt;
            if (held < Delay) return 0;
            if (before < Delay) return dir;
            return Math.Floor((held - Delay) / Rate) > Math.Floor((before - Delay) / Rate) ? dir : 0;
        }

        public void Reset() { dir = 0; held = 0f; }
    }

    /// <summary>
    /// Every press of a menu direction steps once, even when several arrive inside one frame (13 Dec 2026). The Input System
    /// keeps one "pressed this frame" per key, so two taps inside one slow frame (Painterly High on an integrated card draws
    /// about four frames a second) stepped the menu once and the second was lost. The extra presses wait here and step one a
    /// frame; the hold's own first step (NavRepeat) is one of them and is never taken twice.
    /// </summary>
    public sealed class TapQueue
    {
        public const int Most = 4;                       // a burst never runs on for more than four steps
        int pending;

        public int Pending => pending;

        /// <summary>This frame's step (-1, 0, +1). <paramref name="presses"/>: the signed count of new presses (+1 down or right,
        /// -1 up or left); <paramref name="held"/>: the hold's step this frame (NavRepeat.Tick); <paramref name="began"/>: the
        /// hold began this frame, so its step is one of the presses.</summary>
        public int Step(int presses, int held, bool began)
        {
            pending = Math.Max(-Most, Math.Min(Most, pending + presses));
            if (began && held != 0 && Math.Sign(pending) == held) pending -= held;
            if (held != 0) return held;
            if (pending == 0) return 0;
            int s = Math.Sign(pending); pending -= s; return s;
        }

        public void Clear() => pending = 0;
    }
}
