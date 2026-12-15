using System.Globalization;
using System.IO;
using System.Text;
using Ochrebound.Core.Movement;
using Ochrebound.Core.Performance;
using Ochrebound.Game.Menu;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.Performance
{
    /// <summary>
    /// QA probe (owner's robustness steer, 28 Nov 2026: "0 B/frame steady-state GC"): what the live street allocates on the
    /// managed heap each frame, in the real game as a player runs it. Launch flags (desktop command line / web address):
    ///   -ochre-gc FILE           record (FILE: a CSV on desktop; on the web any value, the summary goes to the console)
    ///   -ochre-gc-seconds S      how long to record once the street is live (default 60, after a 5 s warm-up)
    ///   -ochre-gc-menu handoff   Development: record from the first Wander frame through release of PageHold.
    ///   -ochre-gc-walk           drive Ishia: walk right 6 s, stand 2 s, left 6 s, stand 2 s, a jump every 9 s
    ///   -ochre-gc-timing         also read the engine's frame timings each frame (an observer of its own: off by default)
    ///   -ochre-gc-profile        Development players: the Profiler's own record of the window, with the call stack of every
    ///                            managed allocation, saved and offered as a download (ochre_gc.raw; open it in the editor's
    ///                            Profiler), so each allocation of the web player is laid at its script and line (13 Dec 2026)
    ///   -ochre-gc-off A,B        QA bisect (13 Dec 2026): when recording starts, every Behaviour whose type is named A or B is
    ///                            switched off ("Game" = every behaviour of the game's own code but the player's body and this
    ///                            probe), so the heap's growth can be laid at one system's door
    /// It is NOT an automation route: the menu, the film and the performance governor run as they do for a player (the
    /// tier is the one saved in Options), so each tier can be measured. Recording waits until the street is live (menu and
    /// film gone, time running). Everything per frame goes into preallocated arrays (the probe allocates nothing while it
    /// records); the CSV and the one-line summary ("OCHRE_GC {...}" in the log) are built at the end, then the desktop
    /// player quits.
    /// Counters: Unity's "GC Allocated In Frame" / "GC Allocation In Frame Count" exist ONLY in Development players (Unity's
    /// counters reference marks both unavailable in release players): in a release player the per-frame GC figures are
    /// reported as null with "gc_valid":false, never as 0. Also recorded, release-safe: "Draw Calls Count", "SetPass Calls
    /// Count", "Batches Count" per frame, and the soak's heap ("GC Used Memory", "GC Reserved Memory", "System Used
    /// Memory") at the start and end of the window plus the number of garbage collections inside it, and each frame's real
    /// cost from the engine's frame timings (main thread without the wait for present, render thread, GPU: the same measure
    /// as the governor's watchdog), so a vsync-paced frame rate cannot hide what the frame costs.
    /// </summary>
    public sealed class GcProbe : MonoBehaviour, PlayerInput2D.IScript
    {
        string titlePhase;
        string file, off, profileFile; float seconds = 60f; bool walk, readTimings, profile;
        ProfilerRecorder bytesRec, countRec, drawRec, passRec, batchRec, gcUsedRec, gcResRec, sysRec;
        float[] dt; long[] bytes; int[] allocs, draws, passes, batches; long[] gcUsed; int n, cap;
        long gcUsed0, gcRes0, sys0; int collections0;
        float[] cpuMs, gpuMs, workMs;
        readonly FrameTiming[] timing = new FrameTiming[1];
        float liveFor, recorded; bool recording, done;
        PlayerInput2D driven;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!LaunchArgs.Has("ochre-gc")) return;
            var go = new GameObject("Ochrebound GC probe");
            DontDestroyOnLoad(go);
            go.AddComponent<GcProbe>();
        }

        void Awake()
        {
            file = LaunchArgs.Value("ochre-gc");
            titlePhase = LaunchArgs.Value("ochre-gc-menu");
            if (float.TryParse(LaunchArgs.Value("ochre-gc-seconds") ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out var s) && s > 1f) seconds = s;
            walk = LaunchArgs.Has("ochre-gc-walk");
            readTimings = LaunchArgs.Has("ochre-gc-timing");
            off = LaunchArgs.Value("ochre-gc-off");
            profile = LaunchArgs.Has("ochre-gc-profile") && Debug.isDebugBuild;
            cap = Mathf.CeilToInt(seconds * 300f) + 16;             // up to 300 fps
            dt = new float[cap]; bytes = new long[cap]; allocs = new int[cap];
            draws = new int[cap]; passes = new int[cap]; batches = new int[cap]; gcUsed = new long[cap];
            cpuMs = new float[cap]; gpuMs = new float[cap]; workMs = new float[cap];
            bytesRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            countRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocation In Frame Count");
            drawRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            passRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            batchRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            gcUsedRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
            gcResRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Reserved Memory");
            sysRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            Debug.Log($"[Ochrebound] GC probe armed: {seconds:0} s once the street is live (GC counters valid: {bytesRec.Valid}/{countRec.Valid}; " +
                $"render {drawRec.Valid}/{passRec.Valid}/{batchRec.Valid}; heap {gcUsedRec.Valid}/{gcResRec.Valid}/{sysRec.Valid}; development player {Debug.isDebugBuild}), walk {walk}");
        }

        void OnDestroy()
        {
            bytesRec.Dispose(); countRec.Dispose(); drawRec.Dispose(); passRec.Dispose(); batchRec.Dispose();
            gcUsedRec.Dispose(); gcResRec.Dispose(); sysRec.Dispose();
        }

        static long Value(ProfilerRecorder r) => r.Valid ? r.LastValue : -1;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void OchreDownloadFile(string path, string name);
#endif
        // -ochre-gc-profile: the Profiler writes its binary log (file.raw) for the window, allocation call stacks on
        void ProfileOn()
        {
            profileFile = Path.Combine(Application.temporaryCachePath, "ochre_gc");
            UnityEngine.Profiling.Profiler.logFile = profileFile;
            UnityEngine.Profiling.Profiler.enableBinaryLog = true;
            UnityEngine.Profiling.Profiler.enableAllocationCallstacks = true;
            UnityEngine.Profiling.Profiler.enabled = true;
            Debug.Log($"[Ochrebound] GC probe: the Profiler records to {profileFile}.raw");
        }

        void ProfileOff()
        {
            UnityEngine.Profiling.Profiler.enabled = false;
            UnityEngine.Profiling.Profiler.enableBinaryLog = false;
            UnityEngine.Profiling.Profiler.logFile = "";
            string raw = profileFile + ".raw";
            Debug.Log($"[Ochrebound] GC probe: profile written, {(File.Exists(raw) ? new FileInfo(raw).Length : -1)} bytes at {raw}");
#if UNITY_WEBGL && !UNITY_EDITOR
            try { OchreDownloadFile(raw, "ochre_gc.raw"); } catch (System.Exception e) { Ochrebound.Core.Diag.Fallback("GC probe profile download", e); }
#endif
        }

        // QA bisect (-ochre-gc-off): off before the window opens (this allocates once, outside it)
        void SwitchOff(string list)
        {
            var names = new System.Collections.Generic.HashSet<string>(list.Split(','), System.StringComparer.Ordinal);
            bool game = names.Contains("Game");
            int n = 0;
            foreach (var b in FindObjectsByType<Behaviour>(FindObjectsInactive.Exclude))
            {
                if (b == null || b == this || !b.enabled) continue;
                var t = b.GetType();
                bool ours = t.Namespace != null && t.Namespace.StartsWith("Ochrebound.Game", System.StringComparison.Ordinal)
                    && !(b is PlatformerController) && !(b is PlayerInput2D);
                if (names.Contains(t.Name) || (game && ours)) { b.enabled = false; n++; }
            }
            if (names.Contains("AudioListener")) AudioListener.pause = true;
            Debug.Log($"[Ochrebound] GC probe: switched off {n} behaviours ({list})");
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        // ProfilerRecorder.LastValue describes the preceding frame. Arm in LateUpdate of the
        // first input frame and collect on the next tick, including that first frame's work.
        bool Handoff => titlePhase == "handoff";

        void ReportHandoff()
        {
            var report = new StringBuilder("OCHRE_FLIGHT [");
            for (int i = 0; i < n; ++i)
            {
                if (i != 0) report.Append(',');
                report.Append('[').Append(Mathf.RoundToInt(dt[i] * 1000000f)).Append(',')
                    .Append(bytes[i]).Append(',').Append(allocs[i]).Append(',').Append(draws[i]).Append(']');
            }
            Debug.Log(report.Append(']').ToString());
        }
#else
        bool Handoff => false;
#endif

        bool StreetLive()
        {
            // Boot holds the street behind paper. Start the normal five-second warmup
            // seven seconds into the visible menu. A six-second sample ends before Attract.
            if (titlePhase == "idle") return TitleWindow.State == Core.Ui.TitleState.Idle && TitleWindow.IdleSeconds >= 7f;
            if (titlePhase == "attract") return TitleWindow.State == Core.Ui.TitleState.Attract;
            return SceneManager.GetActiveScene().name == MenuRoot.StreetScene && !MenuRoot.Blocking && Time.timeScale > 0f;
        }

        /// <summary>The walk (PlayerInput2D.IScript): right 6 s, still 2 s, left 6 s, still 2 s; a jump every 9 s.</summary>
        public MoveInput Sample(int s)
        {
            float t = s * Time.fixedDeltaTime;
            float c = t % 16f;
            float x = c < 6f ? 1f : c < 8f ? 0f : c < 14f ? -1f : 0f;
            bool jump = t % 9f < Time.fixedDeltaTime * 1.5f && t > 1f;
            return new MoveInput { X = x, JumpPressed = jump, JumpHeld = t % 9f < 0.35f && t > 1f };
        }

        void LateUpdate()
        {
            if (done) return;
            if (!recording)
            {
                if (Handoff)
                {
                    if (!TitleWindow.Active) return;
                    // The optional binary capture needs the input frame too. Its instrumentation
                    // is separate from the allocation acceptance run (counters only).
                    if (profile && profileFile == null) ProfileOn();
                    if (!TitleWindow.Entering) return;
                }
                else liveFor = StreetLive() ? liveFor + Time.unscaledDeltaTime : 0f;
                if (walk && liveFor > 0f && driven == null)
                {
                    foreach (var pc in FindObjectsByType<PlatformerController>())
                        if (pc.GetComponent<Companion>() == null && pc.Input != null) { driven = pc.Input; driven.Script = this; }
                }
                if (Handoff || liveFor >= 5f)
                {
                    if (!string.IsNullOrEmpty(off)) SwitchOff(off);
                    if (profile && profileFile == null) ProfileOn();
                    recording = true; n = 0; recorded = 0f;
                    gcUsed0 = Value(gcUsedRec); gcRes0 = Value(gcResRec); sys0 = Value(sysRec); collections0 = System.GC.CollectionCount(0);
                    // The profiler counts allocations from its own log messages in the following frame.
                    if (string.IsNullOrEmpty(titlePhase))
                        Debug.Log($"[Ochrebound] GC probe recording on {HardwareClassifier.Label(PerformanceGovernor.ActiveTier)}");
                }
                return;
            }
            if (!Handoff && !string.IsNullOrEmpty(titlePhase) && !StreetLive())
            {
                Debug.LogError("[Ochrebound] The menu left the requested state during the allocation sample.");
                done = true;
                return;
            }
            if (n < cap)
            {
                dt[n] = Time.unscaledDeltaTime;
                bytes[n] = bytesRec.Valid ? bytesRec.LastValue : -1;
                allocs[n] = countRec.Valid ? (int)countRec.LastValue : -1;
                draws[n] = (int)Value(drawRec); passes[n] = (int)Value(passRec); batches[n] = (int)Value(batchRec);
                gcUsed[n] = Value(gcUsedRec);
                cpuMs[n] = gpuMs[n] = workMs[n] = -1f;
                if (readTimings && FrameTimingManager.IsFeatureEnabled())
                {
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, timing) >= 1)
                    {
                        var f = timing[0];
                        double main = f.cpuMainThreadFrameTime - f.cpuMainThreadPresentWaitTime;
                        cpuMs[n] = (float)main; gpuMs[n] = (float)f.gpuFrameTime;
                        workMs[n] = (float)System.Math.Max(main, System.Math.Max(f.cpuRenderThreadFrameTime, f.gpuFrameTime));
                    }
                }
                n++;
            }
            recorded += Time.unscaledDeltaTime;
            if (recorded >= seconds || n >= cap) Finish();
        }

        void Finish()
        {
            done = true;
            if (profile) ProfileOff();
            if (driven != null && ReferenceEquals(driven.Script, this)) driven.Script = null;
            var ci = CultureInfo.InvariantCulture;
            long sum = 0, max = 0; int withGc = 0, allocSum = 0;
            var sorted = new float[n]; System.Array.Copy(dt, sorted, n); System.Array.Sort(sorted);
            for (int i = 0; i < n; i++) { if (bytes[i] > 0) { withGc++; sum += bytes[i]; } if (bytes[i] > max) max = bytes[i]; if (allocs[i] > 0) allocSum += allocs[i]; }
            float P(float q) => n == 0 ? 0f : sorted[Mathf.Clamp((int)(q * (n - 1)), 0, n - 1)] * 1000f;
            float mean = 0f; for (int i = 0; i < n; i++) mean += dt[i]; mean = n > 0 ? mean * 1000f / n : 0f;
            // the per-frame GC counters only exist in Development players: without them there is NO GC figure (null), never a 0
            bool gcValid = bytesRec.Valid && countRec.Valid;
            if (!gcValid) Debug.LogWarning("[Ochrebound] GC probe: \"GC Allocated In Frame\" is not available in this player (release build); per-frame GC is reported as null - measure it with a Development player");
            string G(string v) => gcValid ? v : "null";
            string Q(int[] a, float q)                                       // a percentile of a per-frame count, null if never read
            {
                if (n == 0 || a[0] < 0) return "null";
                var s = new int[n]; System.Array.Copy(a, s, n); System.Array.Sort(s);
                return s[Mathf.Clamp((int)(q * (n - 1)), 0, n - 1)].ToString(ci);
            }
            string L(long v) => v < 0 ? "null" : v.ToString(ci);
            string W(float[] a, float q)                                     // a percentile of a per-frame cost (ms), null if never read
            {
                int m = 0; for (int i = 0; i < n; i++) if (a[i] > 0f) m++;
                if (m == 0) return "null";
                var s = new float[m]; m = 0; for (int i = 0; i < n; i++) if (a[i] > 0f) s[m++] = a[i];
                System.Array.Sort(s);
                return s[Mathf.Clamp((int)(q * (m - 1)), 0, m - 1)].ToString("0.00", ci);
            }
            long gcUsedMax = -1; for (int i = 0; i < n; i++) if (gcUsed[i] > gcUsedMax) gcUsedMax = gcUsed[i];
            long gcUsed1 = Value(gcUsedRec), gcRes1 = Value(gcResRec), sys1 = Value(sysRec);
            string summary = "{" + $"\"tier\":\"{HardwareClassifier.Label(PerformanceGovernor.ActiveTier)}\",\"walk\":{(walk ? "true" : "false")},\"frames\":{n},\"seconds\":{recorded.ToString("0.0", ci)}," +
                $"\"development_player\":{(Debug.isDebugBuild ? "true" : "false")}," +
                $"\"mean_ms\":{mean.ToString("0.00", ci)},\"p50_ms\":{P(0.5f).ToString("0.00", ci)},\"p95_ms\":{P(0.95f).ToString("0.00", ci)},\"p99_ms\":{P(0.99f).ToString("0.00", ci)}," +
                $"\"work_p50_ms\":{W(workMs, 0.5f)},\"work_p95_ms\":{W(workMs, 0.95f)},\"work_p99_ms\":{W(workMs, 0.99f)}," +
                $"\"cpu_main_p50_ms\":{W(cpuMs, 0.5f)},\"cpu_main_p99_ms\":{W(cpuMs, 0.99f)},\"gpu_p50_ms\":{W(gpuMs, 0.5f)},\"gpu_p95_ms\":{W(gpuMs, 0.95f)},\"gpu_p99_ms\":{W(gpuMs, 0.99f)}," +
                $"\"timing_read\":{(readTimings ? "true" : "false")},\"vsync_count\":{QualitySettings.vSyncCount},\"target_fps\":{Application.targetFrameRate}," +
                $"\"gc_valid\":{(gcValid ? "true" : "false")},\"gc_bytes_total\":{G(sum.ToString(ci))},\"gc_bytes_per_frame\":{G((n > 0 ? (double)sum / n : 0).ToString("0.0", ci))}," +
                $"\"frames_with_gc\":{G(withGc.ToString(ci))},\"gc_allocs_total\":{G(allocSum.ToString(ci))},\"gc_max_frame_bytes\":{G(max.ToString(ci))}," +
                $"\"draw_calls_p50\":{Q(draws, 0.5f)},\"draw_calls_p95\":{Q(draws, 0.95f)},\"draw_calls_max\":{Q(draws, 1f)}," +
                $"\"setpass_p50\":{Q(passes, 0.5f)},\"setpass_p95\":{Q(passes, 0.95f)},\"setpass_max\":{Q(passes, 1f)},\"batches_p50\":{Q(batches, 0.5f)}," +
                $"\"gc_used_start\":{L(gcUsed0)},\"gc_used_end\":{L(gcUsed1)},\"gc_used_max\":{L(gcUsedMax)},\"gc_reserved_start\":{L(gcRes0)},\"gc_reserved_end\":{L(gcRes1)}," +
                $"\"system_used_start\":{L(sys0)},\"system_used_end\":{L(sys1)},\"gc_collections\":{System.GC.CollectionCount(0) - collections0}" + "}";
            Debug.Log("OCHRE_GC " + summary);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (Handoff) ReportHandoff();
#endif
            if (LaunchArgs.Web) return;
            var sb = new StringBuilder("frame,dt_ms,gc_bytes,gc_allocs,draw_calls,setpass,batches,gc_used,cpu_main_ms,gpu_ms,work_ms\n");   // -1 = not available
            for (int i = 0; i < n; i++)
                sb.Append(i).Append(',').Append((dt[i] * 1000f).ToString("0.000", ci)).Append(',').Append(bytes[i]).Append(',').Append(allocs[i])
                  .Append(',').Append(draws[i]).Append(',').Append(passes[i]).Append(',').Append(batches[i]).Append(',').Append(gcUsed[i])
                  .Append(',').Append(cpuMs[i].ToString("0.000", ci)).Append(',').Append(gpuMs[i].ToString("0.000", ci)).Append(',').Append(workMs[i].ToString("0.000", ci)).Append('\n');
            try
            {
                File.WriteAllText(file, sb.ToString());
                File.WriteAllText(Path.ChangeExtension(file, ".json"), summary + "\n");
            }
            catch (System.Exception e) { Debug.LogError("[Ochrebound] GC probe could not write " + file + ": " + e.Message); }
            Application.Quit();
        }
    }
}
