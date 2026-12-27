using System;
using Ochrebound.Core.Camera;
using UnityEngine;

namespace Ochrebound.Game.Menu.World
{
    /// <summary>The menu's views, in the order the blend, the shader and the page all use.</summary>
    public enum MenuView { Wander, Story, Options, Sound, Films }

    /// <summary>
    /// The world round the title page, as authored (Editor/MenuWorldBuilder.cs makes it from the blockout): where each view
    /// stands and looks, how the ways between them bend, the shell's meshes, and the flat places a page can be laid on.
    /// </summary>
    public sealed class MenuWorldAsset : ScriptableObject
    {
        public const string ResourcePath = "Menu/MenuWorld";

        [Serializable] public struct Anchor
        {
            public MenuView View;
            [Tooltip("Unwound degrees; the eye in metres, on the street's own axes")] public OrbitView Pose;
            [Tooltip("How far the pointer turns the head here (deg)")] public float LookYaw, LookPitch;
            [Tooltip("How far it moves the eye (m); below zero the eye goes round what is close by, against the look")] public float LeanX, LeanY;
            [Tooltip("The lens its painting was painted through (deg): a little wider than the view's own, so a turned head still looks at paint")] public float Painted;
        }
        [Serializable] public struct Bend { public MenuView From, To; public Vector3 Offset; public Vector2 Look; }
        /// <summary>A flat place in the world a page can lie on: top left, top right, bottom right, bottom left as the view sees it.</summary>
        [Serializable] public struct Leaf { public string Name; public MenuView View; public Vector3 A, B, C, D; }
        /// <summary>Who works at a stall, out of the picture of that stall at rest: corners as parts of the picture, from its bottom left, and the triangles between them.</summary>
        [Serializable] public struct Figure { public string Stall; public Vector2[] Corners; public ushort[] Triangles; }

        [Tooltip("The street camera's distance from the street (m): fixes the depth of every plane")] public float Distance = 9f;
        [Tooltip("Where the street camera stands when the title page lets go of it")] public Vector2 Hub = new Vector2(7.42f, 3.806867f);
        public Anchor[] Anchors = Array.Empty<Anchor>();
        public Bend[] Bends = Array.Empty<Bend>();
        public Leaf[] Leaves = Array.Empty<Leaf>();
        [Tooltip("How heavy the head is: the rate of the lags it follows a wish through (1/s)")] public float Weight = 10f;
        [Tooltip("How fast a wish travels to its view (deg/s), and how much faster for every degree there is to turn")] public float Cruise = 72f, Stride = 0.12f;
        public Mesh Near, Front, Mid, Ext, Sky;
        [Tooltip("The street past its last house, the old oak, the long aqueduct behind the houses, and the yard behind the street's first arch")] public Mesh East, Tree, Legs, Yard;
        [Tooltip("The channel in the lane, below its kerbs: their inner side and the water; the painters' own water, straight and endless; and small ripples, as slopes")] public Mesh Water; public Texture2D WaterPaint, Ripple;
        [Tooltip("What flies far off, what falls and floats close by, and the pennants at the belfry")] public Mesh Birds, Fall, Cloth;
        [Tooltip("The clouds that go by behind the giant, and the painters' own clouds, cut off their sky")] public Mesh Clouds; public Texture2D CloudPaint;
        [Tooltip("The gate pier the High Parapet ends at, and the ball on it")] public Mesh Terrace; public Sprite Finial;
        [Tooltip("What hangs on the house next door, cut out of the Story painting: the bracket with the awning, and the lantern, which turns to whoever looks")] public Mesh Hung, Lantern;
        [Tooltip("Their piece of that painting, cut out (left, top, width, height, of 3840 x 2160)")] public Texture2D HungPaint; public Vector4 HungCrop;
        [Tooltip("What the painters let hang out past a wall's straight edge (tiles, ivy), as cards at the depth of that wall: on the room's own walls, and on the street's; and their packed paint")] public Mesh Fringe, FringeBeyond; public Texture2D FringePaint;
        [Tooltip("What stands out from the walls or sits back in them (windows, shutters, sills, eaves, pots), and the leaves and washing before it: on the houses beyond the lane, and in the room")] public Mesh ReliefBeyond, ReliefBeyondLeaves, ReliefNear, ReliefNearLeaves;
        [Tooltip("What stands out on the long aqueduct behind the houses (its face, cornice and parapet) and the ivy that hangs from it: it goes along with the room, as the aqueduct does")] public Mesh ReliefLegs, ReliefLegsLeaves;
        [Tooltip("The lantern's own upright (x and z, m)")] public Vector2 LanternAt;
        public Material Shell, Distant, Card, Live;
        [Tooltip("The street's own shader as the things of it wear it when it stands as it is built (MenuStreet.cs)")] public Material Street;
        [Tooltip("The people at their stalls, and the cat. A loop holds only what moves in it; whatever of them keeps still is in the picture under it, which goes as the street stands up. So they are cut out of it (MenuStreet.cs)")] public Figure[] Figures = Array.Empty<Figure>();
        [Tooltip("Where the street's far end was painted from, and the lens (deg)")] public OrbitView EastEye;
        [Tooltip("The piece of that painting that ships: left, top, width, height, of 3840 x 2160")] public Vector4 EastCrop;
        [Tooltip("The size the oak ships at (px)")] public Vector2Int TreeSize;
        [Tooltip("The giant's piece of the Story painting: left, top, width, height, of 3840 x 2160")] public Vector4 GiantCrop = new Vector4(800f, 40f, 2504f, 1668f);
        [Tooltip("Where his face is in it (bearing and height, deg), and how far off he stands (m): as far as a mountain, so that the whole street hardly moves him")] public Vector3 Giant = new Vector3(74.1f, 30.8f, 12000f);

        [Tooltip("One word for the paint files as they are: the page asks for them by it (Editor/MenuWorldBuilder.cs, Stamp)")] public string Paint = "";

        public OrbitPath Path()
        {
            var at = new OrbitView[5];
            foreach (var a in Anchors) at[(int)a.View] = a.Pose;
            var p = new OrbitPath(at);
            foreach (var b in Bends) p.Bend((int)b.From, (int)b.To, b.Offset.x, b.Offset.y, b.Offset.z, b.Look.x, b.Look.y);
            return p;
        }
        public bool TryLeaf(string name, out Leaf leaf)
        {
            foreach (var l in Leaves) if (l.Name == name) { leaf = l; return true; }
            leaf = default; return false;
        }
    }
}
