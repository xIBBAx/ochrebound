using System.Runtime.InteropServices;

namespace Ochrebound.Game
{
    /// <summary>The browser side of the game (Plugins/WebGL/OchreSync.jslib). On the web the save and settings live in
    /// IndexedDB: Sync() flushes them there right after a write and State says honestly how the last flush went, so the
    /// game shows "kept" only once the bytes are in the browser's storage and says so when they are not. The page also
    /// reports which play keys it sees held, focus and visibility changes, and is told when the first frame is drawn.
    /// Elsewhere every call is a no-op (saves on the desktop are fsynced by SaveStore itself).</summary>
    public static class WebSync
    {
        public enum Persist { Kept, Pending, Failed }
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void OchreWebInit();
        [DllImport("__Internal")] static extern void OchreSyncFs();
        [DllImport("__Internal")] static extern int OchreSyncState();
        [DllImport("__Internal")] static extern int OchreBrowserKeys();
        [DllImport("__Internal")] static extern int OchreFocusLostCount();
        [DllImport("__Internal")] static extern int OchrePageHidden();
        [DllImport("__Internal")] static extern void OchreFirstFrame();
        [DllImport("__Internal")] static extern void OchreRequestFullscreen();
        [DllImport("__Internal")] static extern void OchreLog(string s);
        [DllImport("__Internal")] static extern int OchreIsFullscreen();
        static bool init;
        static void Init() { if (!init) { init = true; try { OchreWebInit(); } catch (System.Exception e) { F("page bridge init", e); } } }
        static void F(string site, System.Exception e) => Ochrebound.Core.Diag.Fallback(site, e);
        public static void Sync() { Init(); try { OchreSyncFs(); } catch (System.Exception e) { F("save flush to IndexedDB", e); } }
        public static Persist State { get { Init(); try { int s = OchreSyncState(); return s == 1 ? Persist.Pending : s == 2 ? Persist.Failed : Persist.Kept; } catch (System.Exception e) { F("save flush state", e); return Persist.Kept; } } }
        /// <summary>Bitmask of the play keys the browser has seen go down and not up (see the jslib), or -1 if unknown.</summary>
        public static int BrowserKeys { get { Init(); try { return OchreBrowserKeys(); } catch (System.Exception e) { F("browser key state", e); return -1; } } }
        public static int FocusLostCount { get { Init(); try { return OchreFocusLostCount(); } catch (System.Exception e) { F("browser focus count", e); return 0; } } }
        public static bool PageHidden { get { Init(); try { return OchrePageHidden() != 0; } catch (System.Exception e) { F("page visibility", e); return false; } } }
        public static void FirstFrame() { Init(); try { OchreFirstFrame(); } catch (System.Exception e) { F("first-frame signal", e); } }
        public static void RequestFullscreen() { Init(); try { OchreRequestFullscreen(); } catch (System.Exception e) { F("fullscreen request", e); } }
        public static void Log(string s) { try { OchreLog(s); } catch (System.Exception e) { F("page console log", e); UnityEngine.Debug.Log(s); } }
        public static bool Fullscreen { get { try { return OchreIsFullscreen() != 0; } catch (System.Exception e) { F("fullscreen state", e); return false; } } }
        public static bool Available => true;
#else
        public static void Sync() { }
        public static Persist State => Persist.Kept;
        public static int BrowserKeys => -1;
        public static int FocusLostCount => 0;
        public static bool PageHidden => false;
        public static void FirstFrame() { }
        public static void RequestFullscreen() { }
        public static void Log(string s) { UnityEngine.Debug.Log(s); }
        public static bool Fullscreen => UnityEngine.Screen.fullScreen;
        public static bool Available => false;
#endif
    }
}
