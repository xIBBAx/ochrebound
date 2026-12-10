using System;

namespace Ochrebound.Core.Soundtrack
{
    /// <summary>
    /// The Sound Folio's transport, engine-free: which jacket is chosen, which piece is sounding, where it is and what comes
    /// after it. The bound folio (shelf 0) plays every piece in order without leaving its own jacket. The room ticks it with
    /// the real playing position; nothing here knows about audio.
    /// </summary>
    public sealed class FolioTransport
    {
        public enum State { Stopped, Playing, Paused }
        public enum Mode { LoopTrack, LoopArchive, PlayOnce }

        /// <summary>The last moment a scrub may land on, short of the end (so a drag to the edge does not end the piece).</summary>
        public const float EndGuard = 0.25f;

        readonly int count;                              // shelf size, the bound folio included
        readonly Func<int, float> lengthOf;              // seconds of a shelf entry's piece

        public FolioTransport(int shelfCount, Func<int, float> lengthOf)
        {
            if (shelfCount < 2) throw new ArgumentOutOfRangeException(nameof(shelfCount), "the shelf needs the bound folio and at least one piece");
            count = shelfCount; this.lengthOf = lengthOf ?? throw new ArgumentNullException(nameof(lengthOf));
            Chosen = 1; Sounding = 1; Repeat = Mode.LoopArchive;
        }

        /// <summary>The jacket in hand (0 the bound folio).</summary>
        public int Chosen { get; private set; }
        /// <summary>The piece sounding, or cued (1 and up).</summary>
        public int Sounding { get; private set; }
        public State Now { get; private set; }
        public Mode Repeat { get; set; }
        public float Position { get; private set; }
        public float Length => Math.Max(0.01f, lengthOf(Sounding));
        public float Fraction => Math.Max(0f, Math.Min(1f, Position / Length));
        /// <summary>Goes up whenever the piece (or its start) changes: the room cues the recording again.</summary>
        public int Cue { get; private set; }
        /// <summary>How many times the piece has come round since it was cued.</summary>
        public int Rounds { get; private set; }
        public bool Playing => Now == State.Playing;

        int Wrap(int i) => ((i % count) + count) % count;

        /// <summary>Take a jacket from the shelf. A playing folio plays on with it; choosing the one in hand changes nothing.</summary>
        public void Choose(int i)
        {
            i = Wrap(i);
            if (i == Chosen) return;
            bool intoFolio = i == 0;
            Chosen = i;
            if (intoFolio) return;                       // the bound folio keeps whatever is sounding and goes on from there
            if (Sounding != i) CueUp(i);
        }

        /// <summary>The next piece (or the one before). In the bound folio the jacket stays and the piece changes.</summary>
        public void Step(int d)
        {
            if (Chosen == 0) { CueUp(NextPiece(Sounding, d)); return; }
            int i = Wrap(Chosen + d);
            if (i == 0) i = Wrap(i + d);                 // stepping through the pieces passes over the bound folio
            Choose(i);
        }

        int NextPiece(int from, int d) => ((from - 1 + d) % (count - 1) + (count - 1)) % (count - 1) + 1;

        void CueUp(int piece) { Sounding = piece; Position = 0f; Rounds = 0; Cue++; }

        public void Play() { if (Now == State.Stopped) Position = Math.Min(Position, Math.Max(0f, Length - EndGuard)); Now = State.Playing; }
        public void Pause() { if (Now == State.Playing) Now = State.Paused; }
        public void Toggle() { if (Playing) Pause(); else Play(); }
        public void Stop() { Now = State.Stopped; Position = 0f; Rounds = 0; Cue++; }

        /// <summary>Scrub to a time, held inside the piece. Returns how far it moved (the machine feels it).</summary>
        public float Seek(float seconds)
        {
            if (float.IsNaN(seconds)) return 0f;
            float to = Math.Max(0f, Math.Min(Math.Max(0f, Length - EndGuard), seconds)), moved = to - Position;
            Position = to;
            return moved;
        }

        /// <summary>The room's clock: where the recording really is.</summary>
        public void Follow(float seconds) { if (Playing && !float.IsNaN(seconds)) Position = Math.Max(0f, Math.Min(Length, seconds)); }

        /// <summary>The recording reached its end: what happens is the mode's business.</summary>
        public void ReachEnd()
        {
            if (Now != State.Playing) return;
            if (Repeat == Mode.LoopTrack) { Position = 0f; Rounds++; Cue++; return; }
            if (Repeat == Mode.LoopArchive || (Chosen == 0 && Sounding < count - 1))
            {
                int next = NextPiece(Sounding, 1);
                if (Chosen != 0) Chosen = next;
                CueUp(next);
                return;
            }
            Stop();
        }

        public void CycleMode() => Repeat = (Mode)(((int)Repeat + 1) % 3);

        /// <summary>Minutes and seconds, as a label ("2:05").</summary>
        public static string Clock(float seconds)
        {
            int s = Math.Max(0, (int)Math.Floor(seconds + 1e-3f));
            return (s / 60).ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
