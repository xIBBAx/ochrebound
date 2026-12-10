using System;

namespace Ochrebound.Core.Soundtrack
{
    /// <summary>
    /// What a piece of music does, moment by moment, baked before it ships (tools/audio/bake_envelopes.py). A browser's audio
    /// graph gives a Unity web build no usable spectrum, so the Sound Folio's machines read this table at the piece's own
    /// playing position instead: the same on every browser, in the editor and on the desktop. Reading allocates nothing.
    /// </summary>
    public sealed class SoundtrackEnvelope
    {
        public const int All = 0, Low = 1, Mid = 2, High = 3, Attack = 4, FirstTine = 5, Tines = 16;
        const int Header = 20;

        readonly byte[] data;
        public int Rate { get; }
        public int Columns { get; }
        public int Rows { get; }
        public float Seconds => Rows / (float)Rate;

        SoundtrackEnvelope(byte[] data, int rate, int columns, int rows) { this.data = data; Rate = rate; Columns = columns; Rows = rows; }

        /// <summary>The table, or null when the bytes are not one (the machines then run on the beat alone).</summary>
        public static SoundtrackEnvelope Parse(byte[] b)
        {
            if (b == null || b.Length < Header || b[0] != 'O' || b[1] != 'C' || b[2] != 'H' || b[3] != 'E') return null;
            int I(int at) => b[at] | b[at + 1] << 8 | b[at + 2] << 16 | b[at + 3] << 24;
            int version = I(4), rate = I(8), columns = I(12), rows = I(16);
            if (version != 1 || rate < 1 || rate > 240 || columns < FirstTine + Tines || columns > 256 || rows < 1 || (long)rows * columns + Header != b.Length) return null;
            return new SoundtrackEnvelope(b, rate, columns, rows);
        }

        /// <summary>A column's level (0..1) at a time, between its two nearest rows; silence outside the piece.</summary>
        public float At(float seconds, int column)
        {
            if (column < 0 || column >= Columns || float.IsNaN(seconds) || seconds < 0f) return 0f;
            float r = seconds * Rate; int i = (int)r;
            if (i >= Rows) return 0f;
            int j = Math.Min(Rows - 1, i + 1); float k = r - i;
            return (data[Header + i * Columns + column] * (1f - k) + data[Header + j * Columns + column] * k) / 255f;
        }

        public float Tine(float seconds, int tine) => At(seconds, FirstTine + Math.Max(0, Math.Min(Tines - 1, tine)));
    }
}
