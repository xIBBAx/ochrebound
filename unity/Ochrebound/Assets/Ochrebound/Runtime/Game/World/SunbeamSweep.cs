using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>A soft sunbeam that drifts across the drafting table and back (the sun through moving cloud and
    /// a swaying shutter). When it reaches Comma she flicks her tail and goes back to sleep.</summary>
    public sealed class SunbeamSweep : MonoBehaviour
    {
        public float MinX, MaxX, Period = 18f;
        public float CatX; public RhythmicProp Tail;
        float lastX; bool wasOn;

        void Update()
        {
            float u = 0.5f - 0.5f * Mathf.Cos(Time.time * Mathf.PI * 2f / Period);
            float x = Mathf.Lerp(MinX, MaxX, u);
            var p = transform.position; transform.position = new Vector3(x, p.y, p.z);
            bool on = Mathf.Abs(x - CatX) < 0.12f;
            if (on && !wasOn && Tail != null) Tail.Trigger();
            wasOn = on; lastX = x;
        }
    }
}
