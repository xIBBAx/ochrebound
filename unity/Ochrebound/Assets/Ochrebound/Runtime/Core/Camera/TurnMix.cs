using System;

namespace Ochrebound.Core.Camera
{
    /// <summary>
    /// What the turning camera hears: the street's own beds (the channel in the lane, the fires, the high breeze), each by how
    /// much of the picture its view has and by which side of the head it is on. Nothing here is a new sound, and with the
    /// camera home every level is nought. Quiet on purpose: the title's theme is the music, this is the air round it.
    /// </summary>
    public struct TurnMix
    {
        public float Water, Fire, Breeze, WaterPan, FirePan;
        const float Width = 0.6f, Reach = 14f, Eye = 9f;     // the widest a sound sits; how far a fire carries; the street's distance (m)

        /// <param name="story">..films: the share of the picture each view has, 0..1</param>
        /// <param name="yaw">degrees, 0 along the level street view, right positive</param>
        /// <param name="fire">metres along the street to the nearest fire, right positive</param>
        public static TurnMix At(float story, float options, float sound, float films, float yaw, float fire)
        {
            float near = Math.Max(0f, 1f - Math.Abs(fire) / Reach);
            var m = new TurnMix
            {
                Water = 0.10f * story + 0.26f * options + 0.05f * films,
                Fire = (0.22f * story + 0.05f * options) * near * near,
                Breeze = 0.05f * story + 0.30f * sound + 0.03f * films,
            };
            double turn = yaw * Math.PI / 180.0;
            m.WaterPan = Width * (float)Math.Sin(-turn);                              // the channel lies straight ahead of the street view
            m.FirePan = Width * (float)Math.Sin(Math.Atan2(fire, Eye) - turn);
            return m;
        }
    }
}
