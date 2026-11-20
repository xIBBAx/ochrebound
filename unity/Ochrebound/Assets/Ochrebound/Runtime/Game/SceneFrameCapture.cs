using System;
using System.IO;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>Captures the select screen frame by frame for review (-ochre-capture DIR -ochre-select-demo).</summary>
    public sealed class SceneFrameCapture : MonoBehaviour
    {
        public float Seconds = 7.5f;
        string dir; int frame;

        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-ochre-capture") dir = args[i + 1];
            if (dir == null || Array.IndexOf(args, "-ochre-select-demo") < 0) { enabled = false; return; }
            Directory.CreateDirectory(dir);
            Time.captureFramerate = 60;
        }

        void LateUpdate()
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"f{frame:D5}.png"));
            if (++frame >= Mathf.RoundToInt(Seconds * 60)) Application.Quit();
        }
    }
}
