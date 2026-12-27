using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game.Rendering
{
    /// <summary>
    /// Keeps a renderer off the screen for as long as anyone holds it (12 Dec 2026).
    /// A renderer has two switches. Its <c>enabled</c> belongs to whatever animates the thing: the night fades the street's
    /// stalls and workers in and out, the grass thins by tier, a chalk-moth shows while it flies. Its
    /// <c>forceRenderingOff</c> belongs to this class alone, and keeps the renderer off whatever <c>enabled</c> says.
    /// The High Parapet used to hide the street by switching <c>enabled</c> off, so each of those owners could switch it back
    /// on under the view. On the live site an hour changed on the parapet brought the street's night stalls over the terrace,
    /// and after the night the day's stall and its bookbinder, cut off at the street's lowered height. A view that holds
    /// cannot be undone by the hour, the night or an Options change, and when it lets go each renderer is drawn exactly as
    /// its own owner left it meanwhile. Several owners may hold one renderer (the parapet's view and a tier that drops a
    /// heavy model): it draws again only when the last one lets go, the way WorldTime treats the clock.
    /// Holding and letting go happen on events (a swap under the fig's leaves, a tier change), never per frame; the lists
    /// are reused, so a hold allocates nothing once the street has been climbed once.
    /// </summary>
    public static class RenderHolds
    {
        static readonly Dictionary<Renderer, List<object>> held = new Dictionary<Renderer, List<object>>(256);
        static readonly Stack<List<object>> spare = new Stack<List<object>>(256);

        /// <summary>Renderers held now (QA).</summary>
        public static int Count => held.Count;

        /// <summary>Is anyone holding this renderer off the screen?</summary>
        public static bool Held(Renderer r) => !ReferenceEquals(r, null) && held.ContainsKey(r);

        /// <summary>Does this owner hold this renderer?</summary>
        public static bool Holds(object owner, Renderer r) => owner != null && !ReferenceEquals(r, null) && held.TryGetValue(r, out var who) && who.Contains(owner);

        /// <summary>Hold (on) or let go (off) of one renderer for <paramref name="owner"/>. A second hold by the same owner is
        /// the same hold. A renderer destroyed meanwhile only loses its entry.</summary>
        public static void Set(object owner, Renderer r, bool on)
        {
            if (owner == null || ReferenceEquals(r, null)) return;
            if (on)
            {
                if (!held.TryGetValue(r, out var who)) { who = spare.Count > 0 ? spare.Pop() : new List<object>(2); held.Add(r, who); }
                if (!who.Contains(owner)) who.Add(owner);
            }
            else if (held.TryGetValue(r, out var who))
            {
                who.Remove(owner);
                if (who.Count == 0) { held.Remove(r); spare.Push(who); }
            }
            if (r == null) return;                                                  // destroyed: nothing left to draw
            bool off = held.ContainsKey(r);
            if (r.forceRenderingOff != off) r.forceRenderingOff = off;
        }

        /// <summary>Draw a held renderer all the same (<paramref name="on"/>), or leave it to its holders again. For a view that
        /// shows it where it really stands while the holder's own view cannot; no hold is changed by it.</summary>
        public static void Lend(Renderer r, bool on)
        {
            if (r == null) return;
            bool off = !on && held.ContainsKey(r); if (r.forceRenderingOff != off) r.forceRenderingOff = off;
        }

        /// <summary>Is this renderer drawn this frame, as far as its switches go (enabled, not held, in an active object)?</summary>
        public static bool Drawn(Renderer r) => r != null && r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy;

        /// <summary>Tests: nobody holds anything, and every renderer still alive is drawn by its own switch again.</summary>
        public static void Clear()
        {
            foreach (var kv in held) { if (kv.Key != null) kv.Key.forceRenderingOff = false; kv.Value.Clear(); spare.Push(kv.Value); }
            held.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Fresh() { held.Clear(); spare.Clear(); }
    }
}
