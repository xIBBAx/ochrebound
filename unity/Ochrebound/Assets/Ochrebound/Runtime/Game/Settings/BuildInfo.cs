using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>"Milestone 1 · 1142674 · 21 Nov 2026": written into Resources/build_info.txt by OchreboundBuild before
    /// every build, shown on the title and in the pause menu, and stamped on every crash-log line.</summary>
    public static class BuildInfo
    {
        static string label;
        public static string Label
        {
            get
            {
                if (label != null) return label;
                var t = Resources.Load<TextAsset>("build_info");
                label = t != null && !string.IsNullOrWhiteSpace(t.text) ? t.text.Trim() : "Milestone 1 · editor";
                return label;
            }
        }
    }
}
