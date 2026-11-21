using System.Runtime.InteropServices;

namespace Ochrebound.Game
{
    /// <summary>On the web the save and settings live in the browser's IndexedDB; this flushes them there right after a
    /// write (Plugins/WebGL/OchreSync.jslib), so closing the tab cannot lose progress. Elsewhere it does nothing.</summary>
    public static class WebSync
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void OchreSyncFs();
        public static void Sync() { try { OchreSyncFs(); } catch { } }
#else
        public static void Sync() { }
#endif
    }
}
