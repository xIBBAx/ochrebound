using System.Collections.Generic;
using Ochrebound.Game;
using Ochrebound.Game.World;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// Stepping the living painting in the editor, for stills (owner: prove it moves, no preview videos): everything is
    /// put back to rest and then stepped from t = 0 at 30 fps up to the asked time, in the same order play runs it (the
    /// wind clock, the GPU air, every ILiveStep component, the actors, the lights, the particles), so a still at t shows
    /// exactly what play shows t seconds after the scene starts, cloth and pendulums included.
    /// </summary>
    public static class LiveStills
    {
        public const float WindWarm = 12f;     // the wind clock starts 12 s in, as the earlier stills did

        public static void StepWorld(float t)
        {
            var ws = Object.FindFirstObjectByType<WindService>();
            if (ws != null) ws.SendMessage("Awake");
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var sways = Object.FindObjectsByType<WindSway>(FindObjectsSortMode.None);
            foreach (var w in sways) { typeof(WindSway).GetField("angle", bf).SetValue(w, 0f); typeof(WindSway).GetField("vel", bf).SetValue(w, 0f); }
            var gw = Object.FindFirstObjectByType<GlobalWindField>();
            if (gw != null) gw.ResetWakes();
            var lives = new List<ILiveStep>();
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (mb is ILiveStep l && !(mb is GlobalWindField)) { l.LiveReset(); lives.Add(l); }
            var plate = Object.FindObjectsByType<PlateLife>(FindObjectsSortMode.None);
            var birds = Object.FindObjectsByType<BirdFlight>(FindObjectsSortMode.None);
            var flick = Object.FindObjectsByType<LightFlicker>(FindObjectsSortMode.None);
            var motion = Object.FindObjectsByType<CutoutMotion>(FindObjectsSortMode.None);
            foreach (var c in plate) c.SendMessage("Start");
            foreach (var c in birds) c.SendMessage("Start");
            foreach (var c in flick) c.SendMessage("Start");
            foreach (var c in motion) c.SendMessage("OnEnable");
            var ps = Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None);
            foreach (var p in ps) p.Simulate(12f, true, true);

            const float dt = 1f / 30f;
            int n = Mathf.Max(0, Mathf.RoundToInt(t / dt)), fixedDone = 0;
            float fdt = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
            for (int i = 0; i <= n; i++)
            {
                float tt = Mathf.Min(t, i * dt), step = i == 0 ? 0f : dt;
                LiveClock.Override = tt;
                int target = Mathf.RoundToInt((WindWarm + tt) / fdt);
                while (ws != null && fixedDone < target) { ws.SendMessage("FixedUpdate"); foreach (var w in sways) w.SendMessage("FixedUpdate"); fixedDone++; }
                if (gw != null) gw.LiveStep(tt, step);
                foreach (var l in lives) l.LiveStep(tt, step);
                foreach (var c in plate) c.SendMessage("Update");
                foreach (var c in birds) c.SendMessage("Update");
                foreach (var c in flick) c.SendMessage("Update");
                foreach (var c in motion) c.SendMessage("Update");
                if (step > 0f) foreach (var p in ps) p.Simulate(step, true, false);
            }
            foreach (var c in Object.FindObjectsByType<SkinnedCutout>(FindObjectsSortMode.None)) c.Deform();
            foreach (var ss in Object.FindObjectsByType<StrikeSparks>(FindObjectsSortMode.None))
            {   // the last blow before t, replayed: its sparks as they are t - blow seconds later
                var ch = ss.Motion.Channels[ss.Channel]; float per = Mathf.Max(0.1f, ch.Period);
                float blow = (Mathf.Floor(t / per + ch.Phase - CutoutMotion.StrikeAt) + CutoutMotion.StrikeAt - ch.Phase) * per;
                float since = t - blow;
                if (since >= 0f && since < 0.5f) { ss.Sparks.Clear(); ss.Sparks.Emit(ss.Count); ss.Sparks.Simulate(since, true, false); }
            }
            if (gw != null) gw.LiveStep(t, 0f);
        }

        /// <summary>Put the camera at x (the street's fixed height) with every parallax plane where play would put it, render.</summary>
        public static string Shoot(float camX, string file, int w = 1920, int h = 1080)
        {
            var cam = Camera.main;
            var refc = new Vector3(camX, cam.orthographicSize > 0 ? 3.807f : 3.807f, -10f);
            cam.transform.position = refc; cam.orthographicSize = 3.807f;
            foreach (var pl in Object.FindObjectsByType<ParallaxLayer>(FindObjectsSortMode.None))
            { float fy = pl.VerticalFactor < 0 ? pl.Factor : pl.VerticalFactor; pl.transform.position = new Vector3(refc.x * pl.Factor + pl.Offset.x, refc.y * fy + pl.Offset.y, 0); }
            if (Object.FindFirstObjectByType<GlobalWindField>() is GlobalWindField g) g.LiveStep(LiveClock.Override >= 0 ? LiveClock.Override : 0f, 0f);
            DepthSpan.UpdateAll(refc.x);                    // spans that bridge two planes, placed for this camera
            var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            System.IO.File.WriteAllBytes(file, tex.EncodeToPNG());
            cam.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            return file;
        }
    }
}
