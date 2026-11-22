using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// Reads a profiler recording made by a development player (-ochre-perf FILE -ochre-profile RAW) and writes, for the
    /// slowest frames, the heaviest call chain on every thread that spent real time: the cause of a hitch, by name.
    ///   Unity -batchmode -executeMethod Ochrebound.EditorTools.ProfileReport.Run -ochreRaw RAW -ochreOut TXT [-ochreTop 12]
    /// </summary>
    public static class ProfileReport
    {
        static string Arg(string k, string d = null)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == k) return a[i + 1];
            return d;
        }

        public static void Run()
        {
            string raw = Arg("-ochreRaw"), outPath = Arg("-ochreOut");
            int top = int.Parse(Arg("-ochreTop", "12"));
            var sb = new StringBuilder();
            if (!ProfilerDriver.LoadProfile(raw, false)) { Debug.LogError("ProfileReport: cannot load " + raw); EditorApplication.Exit(1); return; }
            int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
            var times = new List<(float ms, int frame)>();
            for (int f = first; f <= last; f++)
                using (var v = ProfilerDriver.GetRawFrameDataView(f, 0)) if (v.valid) times.Add((v.frameTimeMs, f));
            var sorted = times.Select(t => t.ms).OrderBy(x => x).ToList();
            sb.AppendLine($"{raw}: frames {first}..{last} ({times.Count}); p50 {sorted[sorted.Count / 2]:0.00} ms, p99 {sorted[(int)(sorted.Count * 0.99)]:0.00} ms, worst {sorted[sorted.Count - 1]:0.0} ms");
            foreach (var (ms, frame) in times.OrderByDescending(t => t.ms).Take(top).OrderBy(t => t.frame))
            {
                sb.AppendLine($"\n=== frame {frame}: {ms:0.0} ms");
                for (int th = 0; th < 64; th++)
                {
                    using (var hv = ProfilerDriver.GetHierarchyFrameDataView(frame, th, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnTotalTime, false))
                    {
                        if (hv == null || !hv.valid) { if (th > 8) break; continue; }
                        int root = hv.GetRootItemID();
                        var kids = new List<int>(); hv.GetItemChildren(root, kids);
                        float tot = kids.Sum(k => hv.GetItemColumnDataAsFloat(k, HierarchyFrameDataView.columnTotalTime));
                        if (tot < 3f && th != 0) continue;
                        sb.AppendLine($"  [{hv.threadName}] {tot:0.0} ms");
                        Walk(hv, root, 2, sb, 0);
                    }
                }
            }
            System.IO.File.WriteAllText(outPath, sb.ToString());
            Debug.Log("ProfileReport written: " + outPath);
        }

        // every child over 1.5 ms, and the heaviest chain under it, five levels deep
        static void Walk(HierarchyFrameDataView hv, int id, int indent, StringBuilder sb, int depth)
        {
            if (depth > 7) return;
            var kids = new List<int>(); hv.GetItemChildren(id, kids);
            foreach (var k in kids.OrderByDescending(k => hv.GetItemColumnDataAsFloat(k, HierarchyFrameDataView.columnTotalTime)))
            {
                float t = hv.GetItemColumnDataAsFloat(k, HierarchyFrameDataView.columnTotalTime);
                if (t < 1.5f) break;
                float self = hv.GetItemColumnDataAsFloat(k, HierarchyFrameDataView.columnSelfTime);
                sb.AppendLine($"{new string(' ', indent * 2)}{hv.GetItemName(k)}  {t:0.00} ms (self {self:0.00})");
                Walk(hv, k, indent + 1, sb, depth + 1);
            }
        }
    }
}
