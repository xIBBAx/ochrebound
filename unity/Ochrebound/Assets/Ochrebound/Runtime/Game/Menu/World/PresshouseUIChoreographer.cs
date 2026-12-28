using System;
using Ochrebound.Game.Performance;
using Ochrebound.Game.World;
using UnityEngine;

namespace Ochrebound.Game.Menu.World
{
    /// <summary>
    /// Between the title page and the turning camera. The page's own type, sheets and film are HTML laid over the canvas, so
    /// they can only belong to the world if they know, every drawn frame, where the world is. The page says which view it
    /// wants; this answers with how far the picture has turned and where the open ledger and the lit wall lie on the screen
    /// (tools/web/turn.js reads the other half). Numbers only, one array for the life of the game: nothing is allocated.
    /// </summary>
    public static class PresshouseUIChoreographer
    {
        // 0..4 how much of the picture each view is; 5 street offset; 6 yaw, 7 pitch, 8 lens (deg); 9..16 the ledger, 17..24 the wall
        public const int Ledger = 9, Screen = 17, Fields = 25;
        /// <summary>What the page adds to the view it asks for: its film lies over the whole picture; its paper does, and waits for the world.</summary>
        const int Over = 16, Waiting = 32;
        /// <summary>A page state the browser understands: the world is here, or it is not coming.</summary>
        public enum Arrival { Waiting = 0, Ready = 1, None = -1 }

        public static readonly float[] Frame = new float[Fields];
        /// <summary>How much of the picture is the street's own view, 0..1.</summary>
        public static float Home => MenuCameraRig.Instance == null ? 1f : MenuCameraRig.Instance.Share(MenuView.Wander);
        static Arrival told; static bool turned; static MenuWorldAsset.Leaf ledger, screen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { told = Arrival.Waiting; turned = false; Array.Clear(Frame, 0, Fields); }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int OchreTurnWanted();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void OchreTurnFrame(float[] frame, int count);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void OchreTurnWorld(int state);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern float OchreWindowRead(int field);
#else
        static int OchreTurnWanted() => -1;
        static void OchreTurnFrame(float[] frame, int count) { }
        static void OchreTurnWorld(int state) { }
        static float OchreWindowRead(int field) => 0f;
#endif

        /// <summary>Once a frame while the title page is up: hear what it wants.</summary>
        public static void Tick(bool calm, int tier)
        {
            int want = OchreTurnWanted(); bool waiting = MenuWorldPaint.Hurry = want >= Waiting; if (waiting) want -= Waiting;
            if (want < 0 || told == Arrival.None) return;                     // the page has not asked for the world (yet, or at all)
            var rig = MenuCameraRig.Ensure();
            var state = rig == null || rig.Unavailable ? Arrival.None : rig.Primed ? Arrival.Ready : Arrival.Waiting;
            if (state != told) { told = state; OchreTurnWorld((int)state); }
            if (waiting && state == Arrival.Waiting) MenuCameraRig.Cover();
            if (state != Arrival.Ready) return;
            if (want >= Over) { want -= Over; MenuCameraRig.Cover(); }
            MenuCameraRig.Wanted = (MenuView)Mathf.Clamp(want, 0, MenuCameraRig.Views - 1);
            // the title keeps the browser's pointer to itself (title.js), so where the head turns to is the page's word too
            rig.PointerOverride = new Vector2(OchreWindowRead(6), OchreWindowRead(7));
        }

        /// <summary>The rig, each time it has aimed the lens: what was just drawn is what the page is told.</summary>
        internal static void Publish(MenuCameraRig rig)
        {
            if (!turned) { turned = true; rig.World.TryLeaf("ledger", out ledger); rig.World.TryLeaf("screen", out screen); }
            Write(rig); OchreTurnFrame(Frame, Fields);
        }

        /// <summary>The camera is home: one last word, so the page never stops a hair short.</summary>
        internal static void Rest(MenuCameraRig rig)
        {
            if (!turned) return;
            turned = false; Array.Clear(Frame, 0, Fields); Frame[0] = 1f; OchreTurnFrame(Frame, Fields);
        }

        static void Write(MenuCameraRig rig)
        {
            for (int i = 0; i < MenuCameraRig.Views; i++) Frame[i] = rig.Share((MenuView)i);
            var p = rig.Pose; Frame[5] = TitleWindow.Active ? TitleWindow.Offset : 0f; Frame[6] = p.Yaw; Frame[7] = p.Pitch; Frame[8] = p.Fov;
            if (!rig.Corners(ledger, Frame, Ledger)) for (int i = 0; i < 8; i++) Frame[Ledger + i] = -9f;
            if (!rig.Corners(screen, Frame, Screen)) for (int i = 0; i < 8; i++) Frame[Screen + i] = -9f;
        }
    }
}
