using System.Collections;
using System.Collections.Generic;
using Ochrebound.Core.Camera;
using Ochrebound.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.Game.Menu.World
{
    /// <summary>
    /// Turns the title page's camera through the one painted world (docs/RESEARCH_360_MENU_ARCHITECTURE.md).
    ///
    /// The street is never touched. Every script runs with the level street camera and the planes where parallax puts them;
    /// only after the last of them (LateUpdate, 20000) does this hand the renderer the same world seen as it really stands:
    /// each plane pushed back along the rays from the street's eye to its true depth, D / (1 - f), and a lens that may turn.
    /// From the street's own eye that is the same picture, so there is no moment of change to hide. As soon as the frame has
    /// been drawn everything is put back, so the next frame's logic finds the street exactly as it left it.
    ///
    /// Nothing is allocated while it turns, and with the camera home it does nothing at all.
    /// </summary>
    [DefaultExecutionOrder(20000)]
    [DisallowMultipleComponent]
    public sealed class MenuCameraRig : MonoBehaviour
    {
        public const int Views = 5;
        const int FarOrder = -200, CloudOrder = -199, BirdOrder = -198, FallOrder = 201, ExtOrder = -40, PierOrder = -28, TreeOrder = -26, MidOrder = 39, NearOrder = 200;
        const float NearClip = 0.05f, FarClip = 6000f;

        public static MenuCameraRig Instance { get; private set; }
        /// <summary>The view asked for: the page's word on the web, a test's or the desktop pages' anywhere else.</summary>
        public static MenuView Wanted { get; set; }
        /// <summary>True from the first turned frame to the last: the street is being drawn at its true depths.</summary>
        public static bool Turned => Instance != null && Instance.turned;
        public bool Ready => paint != null && paint.Ready && stand.Ready && world != null;
        public bool Unavailable => world == null || (paint != null && paint.Failed) || stand.Failed;
        public MenuWorldAsset World => world;
        public MenuWorldPaint Paint => paint;
        /// <summary>The street front as it is built.</summary>
        public MenuStreet Street => stand;
        public OrbitBlend Blend => blend;
        public OrbitPath Path => path;
        /// <summary>How far along the street the room round the eye stands from where it was authored (m). The loggia, the lane
        /// and the paintings on them are never in the street's own picture, so they stand wherever the player stopped: the
        /// ways between the views, and the proof that nothing is in them, are the same at every step of the street.</summary>
        public float Along { get; private set; }
        /// <summary>This frame's pose, after the pointer: what the lens really is.</summary>
        public OrbitView Pose => pose;
        /// <summary>How much the picture belongs to a view, 0..1 (they sum to one).</summary>
        public float Weight(MenuView v) => blend == null ? (v == MenuView.Wander ? 1f : 0f) : blend.Look((int)v);
        /// <summary>The same as the page should show it: under Reduced Motion the picture changes at once beneath a dissolve,
        /// and the page's type gives way at the dissolve's pace, not the camera's.</summary>
        public float Share(MenuView v) => dissolve >= 1f ? Weight(v) : Mathf.Lerp(before[(int)v], Weight(v), Mathf.SmoothStep(0f, 1f, dissolve));
        /// <summary>The paint is on the card and both programs are linked: the first turn will not wait for anything.</summary>
        public bool Primed => primed;
        /// <summary>Tests and stills: hold the pointer here instead of reading it (-1..1).</summary>
        public Vector2? PointerOverride;
        /// <summary>Audits and stills: look from here, in the room's own axes, with the paint shared out as the blend stands.</summary>
        public OrbitView? PoseOverride;
        /// <summary>Tests: step the turn by hand.</summary>
        public float? StepOverride;
        /// <summary>Stills: the menu's paper as it lies over the left of the picture (0..1).</summary>
        public float? PaperOverride;

        // While something lies over the whole picture (the film once it is up off its wall, the Sound Folio, the title's own paper while the world is unpacked)
        // nobody sees the street, and at 4K it is the dearest thing on the card. Whoever covers it says so again every frame; the first frame nobody does, it is
        // all drawn, from where the camera has gone on to in the meantime. Between the last picture's arrival and the first turn everything has to be drawn once (Prime).
        /// <summary>This frame's picture lies wholly under something else: the street camera need not draw it.</summary>
        public static void Cover() { if (Instance != null) Instance.coveredAt = Time.frameCount; }
        /// <summary>The street camera is drawing nothing this frame, for something covers it.</summary>
        public static bool Covered => Instance != null && Instance.resting != null;
        int coveredAt = -1, sees; Camera resting;
        void Rest(bool now)
        {
            if (now == (resting != null)) return;
            if (!now) { resting.cullingMask = sees; resting = null; return; }
            resting = cam != null ? cam : Camera.main; if (resting != null) { sees = resting.cullingMask; resting.cullingMask = 0; }
        }

        // The menu's paper lies over the left of the picture while the head turns behind it. What a view is about is moved clear of it: the picture slides to the
        // side as a whole, as a view camera's does, so nothing in it changes its shape. With the paper gone it is where its painter had it.
        static readonly float[] Clear = { 0f, 0.06f, 0.03f, 0.03f, 0.08f }; float aside; bool shifted;

        MenuWorldAsset world; MenuWorldPaint paint; OrbitPath path; OrbitBlend blend; OrbitView pose;
        Camera cam; Transform camT; readonly List<ParallaxLayer> planes = new List<ParallaxLayer>();
        Vector3[] planePos; Vector3[] planeScale; float[] planeK;
        Light2D noRim; Transform root; Material sailing; MeshRenderer near, front, water, mid, ext, sky, clouds, east, tree, legs, yard, birds, fall, cloth, film, hung, lantern, terrace, fringe, fringeBeyond, reliefBeyond, reliefBeyondLeaves, reliefNear, reliefNearLeaves, reliefLegs, reliefLegsLeaves; readonly TerraceEnd end = new TerraceEnd(); readonly MenuPlateCovers covers = new MenuPlateCovers(); readonly MenuPlateCuts cuts = new MenuPlateCuts(); readonly MenuStreet stand = new MenuStreet(); MeshRenderer[] parts; int[] orders; Material shell, stone, lane, flowing, fixedShell, raisedBeyond, raisedBeyondLeaves, raisedNear, raisedNearLeaves, raisedLegs, raisedLegsLeaves, distant, eastWalls, leaves, live, thrown, cut, lamp, pieces; bool home; OrbitView story; Vector3 giantAt, flock; readonly List<Renderer> stoodDown = new List<Renderer>(); readonly List<(SpriteRenderer, Color)> secondTitan = new List<(SpriteRenderer, Color)>(); readonly List<(SpriteRenderer, Material)> sheets = new List<(SpriteRenderer, Material)>(); Material sheetTurned;
        bool turned, applied, primed; int primeFrames; float dissolve = 1f; readonly float[] before = new float[Views]; RenderTexture last; UnityEngine.UI.RawImage veil; Vector2 pointer, pointerSpeed; readonly float[] fit = new float[Views], fitSpeed = new float[Views];
        Vector3 camPos; Quaternion camRot; float camSize, camNear, camFar; bool camOrtho; Color camClear;
        Vector4 share, rest, line, spot, high; readonly Matrix4x4[] eyes = new Matrix4x4[4]; readonly Vector3[] eyeAt = new Vector3[4];
        static readonly int OrbitId = Shader.PropertyToID("_OchreOrbit"), OrbitEyeId = Shader.PropertyToID("_OchreOrbitEye"), ShareId = Shader.PropertyToID("_MenuShare"), RestId = Shader.PropertyToID("_MenuRest"), LineId = Shader.PropertyToID("_MenuLine"), SpotId = Shader.PropertyToID("_MenuSpot"),
            HourId = Shader.PropertyToID("_MenuHour"), ShadeId = Shader.PropertyToID("_MenuHourShade"), FrameId = Shader.PropertyToID("_MenuFrame"), Frame2Id = Shader.PropertyToID("_MenuFrame2"), InId = Shader.PropertyToID("_MenuIn"), HereId = Shader.PropertyToID("_MenuHere"), WriteId = Shader.PropertyToID("_ZWrite"), WestId = Shader.PropertyToID("_OchreWest"), LaidId = Shader.PropertyToID("_Laid"), PainterId = Shader.PropertyToID("_Painter"), TitanId = Shader.PropertyToID("_MenuTitan"),
            WindId = Shader.PropertyToID("_MenuWind"), FlowId = Shader.PropertyToID("_MenuFlow"), HighId = Shader.PropertyToID("_MenuHigh"), AtlasId = Shader.PropertyToID("_Atlas"), AirId = Shader.PropertyToID("_MenuAir"), GiantId = Shader.PropertyToID("_MenuGiant"), LookId = Shader.PropertyToID("_MenuLook"), ClockId = Shader.PropertyToID("_MenuClock"), FlockId = Shader.PropertyToID("_MenuFlock");
        static readonly int[] EyeIds = { Shader.PropertyToID("_MenuEye0"), Shader.PropertyToID("_MenuEye1"), Shader.PropertyToID("_MenuEye2"), Shader.PropertyToID("_MenuEye3") };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; Wanted = MenuView.Wander; Shader.SetGlobalVector(OrbitId, Vector4.zero); Shader.SetGlobalVector(MistId, Vector4.zero); }

        /// <summary>The rig of the open street (made on first asking).</summary>
        public static MenuCameraRig Ensure()
        {
            if (Instance != null) return Instance;
            var asset = Resources.Load<MenuWorldAsset>(MenuWorldAsset.ResourcePath);
            if (asset == null) return null;
            var rig = new GameObject("Menu world").AddComponent<MenuCameraRig>();
            rig.Begin(asset);
            return rig;
        }

        void Begin(MenuWorldAsset asset)
        {
            world = asset; path = street = asset.Path(); indoor = asset.Path(); blend = new OrbitBlend(Views, 0, asset.Weight); root = transform;
            shell = new Material(asset.Shell) { hideFlags = HideFlags.DontSave }; shell.SetVector("_Page", new Vector4(.25f, 0f, 0f, 0f)); stone = new Material(shell) { hideFlags = HideFlags.DontSave }; stone.SetFloat("_Loggia", 1f); lane = new Material(stone) { hideFlags = HideFlags.DontSave }; stone.SetVector("_Page", new Vector4(.5f, .25f, 0f, 0f)); distant = new Material(asset.Distant) { hideFlags = HideFlags.DontSave }; fixedShell = new Material(shell) { hideFlags = HideFlags.DontSave }; fixedShell.SetFloat("_Fixed", 1f);
            sky = Part("Sky", asset.Sky, distant, FarOrder); sailing = new Material(distant) { hideFlags = HideFlags.DontSave }; clouds = Part("Clouds that go by", asset.Clouds, sailing, CloudOrder);
            ext = Part("Beyond the street", asset.Ext, fixedShell, ExtOrder); mid = Part("The quay", asset.Mid, shell, MidOrder); front = Part("The lane", asset.Front, lane, NearOrder);
            lane.SetTexture("_Ripple", asset.Ripple); flowing = new Material(lane) { hideFlags = HideFlags.DontSave }; flowing.EnableKeyword("MENU_WATER"); water = Part("The channel", asset.Water, flowing, NearOrder);     // MenuWater.hlsl
            near = Part("The loggia", asset.Near, stone, NearOrder); legs = Part("The long aqueduct", asset.Legs, lane, ExtOrder); yard = Part("The first yard", asset.Yard, fixedShell, ExtOrder);
            eastWalls = new Material(asset.Card) { hideFlags = HideFlags.DontSave }; eastWalls.SetFloat(LaidId, 1f); eastWalls.SetFloat(WriteId, 1f); eastWalls.SetMatrix(PainterId, Cropped(Projector(asset.EastEye, 16f / 9f), asset.EastCrop));
            leaves = new Material(asset.Card) { hideFlags = HideFlags.DontSave }; leaves.SetFloat(LaidId, 0f); leaves.SetFloat(WriteId, 0f);
            east = Part("The street's end", asset.East, eastWalls, ExtOrder); tree = Part("The oak", asset.Tree, leaves, TreeOrder);
            live = new Material(asset.Live) { hideFlags = HideFlags.DontSave }; birds = Part("Birds", asset.Birds, live, BirdOrder); fall = Part("Leaves, dust and drops", asset.Fall, live, FallOrder); cloth = Part("Pennants", asset.Cloth, live, FallOrder);
            cut = new Material(asset.Card) { hideFlags = HideFlags.DontSave }; cut.SetFloat(LaidId, 1f); cut.SetFloat(WriteId, 0f); cut.SetTexture("_Paint", asset.HungPaint); lamp = new Material(cut) { hideFlags = HideFlags.DontSave }; lamp.SetFloat("_Lamp", 1f); cut.SetFloat("_Cloth", 1f);
            hung = Part("The awning next door", asset.Hung, cut, NearOrder + 1); lantern = Part("The lantern next door", asset.Lantern, lamp, NearOrder + 2);
            pieces = new Material(cut) { hideFlags = HideFlags.DontSave }; pieces.SetFloat(LaidId, 2f); pieces.SetTexture("_Paint", asset.FringePaint);
            fringe = Part("Tiles and ivy past the walls", asset.Fringe, pieces, NearOrder + 1); fringeBeyond = Part("Tiles and ivy past the houses beyond", asset.FringeBeyond, pieces, ExtOrder + 1);
            terrace = Part("The terrace's gate pier", asset.Terrace, fixedShell, PierOrder);      // after the street's wall and the mouths of its arches (BridgeDepth.cs), which run on behind it
            // What stands out from those walls or sits back in them (tools/art/menuworld/relief): on the houses beyond the lane, and in the room. Leaves and washing come
            // after the walls they hang before, what lies deepest first, and write no depth.
            Material Raised(Material of, bool leaf) { var m = new Material(of) { hideFlags = HideFlags.DontSave }; m.SetFloat("_Relief", 1f); if (leaf) m.SetFloat(WriteId, 0f); return m; }
            raisedBeyond = Raised(fixedShell, false); raisedBeyondLeaves = Raised(fixedShell, true); raisedNear = Raised(stone, false); raisedNearLeaves = Raised(stone, true); raisedLegs = Raised(lane, false); raisedLegsLeaves = Raised(lane, true);
            reliefBeyond = Part("What stands out on the houses beyond", asset.ReliefBeyond, raisedBeyond, ExtOrder); reliefBeyondLeaves = Part("Leaves and washing on the houses beyond", asset.ReliefBeyondLeaves, raisedBeyondLeaves, ExtOrder + 1);
            reliefNear = Part("What stands out in the loggia", asset.ReliefNear, raisedNear, NearOrder); reliefNearLeaves = Part("Leaves in the loggia", asset.ReliefNearLeaves, raisedNearLeaves, NearOrder + 1);
            reliefLegs = Part("What stands out on the long aqueduct", asset.ReliefLegs, raisedLegs, ExtOrder); reliefLegsLeaves = Part("Ivy on the long aqueduct", asset.ReliefLegsLeaves, raisedLegsLeaves, ExtOrder + 1);      // with the aqueduct, before the houses' leaves: never over what stands in front of it
            Hang(asset);
            // The children's rim is the street's only light of its kind (blend style 3). Turned away from it the 2D renderer would ask for every material without that kind of light,
            // programs nobody has linked yet: on a fresh browser the first turn stood still for seconds. A light of the same kind that gives nothing keeps them as they are.
            noRim = new GameObject("A rim that gives nothing").AddComponent<Light2D>(); noRim.enabled = false; noRim.transform.SetParent(root, false); noRim.lightType = Light2D.LightType.Global; noRim.blendStyleIndex = 3; noRim.color = Color.black; noRim.intensity = 0f; noRim.targetSortingLayers = System.Array.ConvertAll(SortingLayer.layers, l => l.id);
            parts = new[] { sky, clouds, ext, east, tree, mid, front, water, near, legs, yard, birds, fall, cloth, film, hung, lantern, terrace, fringe, fringeBeyond, reliefBeyond, reliefBeyondLeaves, reliefNear, reliefNearLeaves, reliefLegs, reliefLegsLeaves }; orders = System.Array.ConvertAll(parts, p => p.sortingOrder); home = true;
            for (int i = 0; i < 4; i++)
            {
                var v = path.View(i + 1); eyeAt[i] = new Vector3(v.X, v.Y, v.Z);
                foreach (var a in asset.Anchors) if ((int)a.View == i + 1) v = Painted(a);
                eyes[i] = Projector(v, PaintedAspect); high[i] = v.Y; Shader.SetGlobalMatrix(EyeIds[i], eyes[i]);
            }
            Shader.SetGlobalVector(HighId, high);
            { var m = Cropped(eyes[(int)MenuView.Story - 1], asset.HungCrop); cut.SetMatrix(PainterId, m); lamp.SetMatrix(PainterId, m); }
            Shader.SetGlobalVector(HourId, Vector4.one); Shader.SetGlobalVector(ShadeId, Vector4.one); Show(false);
            story = path.View((int)MenuView.Story); giantAt = new Vector3(story.X, story.Y, story.Z) + Quaternion.Euler(-asset.Giant.y, asset.Giant.x, 0f) * Vector3.forward * asset.Giant.z; PlaceGiant();
            paint = new MenuWorldPaint(); StartCoroutine(Fetch(asset));
        }

        System.Collections.IEnumerator Fetch(MenuWorldAsset asset)
        {
            yield return paint.Load(asset, stone, distant, eastWalls, leaves, new[] { raisedBeyond, raisedBeyondLeaves, raisedNear, raisedNearLeaves, raisedLegs, raisedLegsLeaves }, lane, flowing, shell, fixedShell, distant);
            flowing.SetTexture(AtlasId, asset.WaterPaint);                                  // the street's page is not the channel's
            // the clouds ask the same paintings what stands before the sky, and have paint of their own
            sailing.CopyPropertiesFromMaterial(distant); sailing.EnableKeyword("MENU_CLOUD"); sailing.SetTexture(AtlasId, asset.CloudPaint); sailing.SetFloat(WriteId, 0f);
            if (paint.Ready) yield return stand.Load(asset, paint["standing"]);
        }

        // --- at home. While the children are in their room (HomeFilm) the frame is a film of it. The menu's world has a wall that
        // films are thrown on, so that is where this one turns out to be: the first view then stands where the film fills the
        // frame, and every way leads back off the wall, past the lantern, to the view asked for; Resume goes back into the film.
        OrbitPath street, indoor; bool indoors; Mesh sheet; Vector3 filmAt; float filmWide;
        const float FilmStand = 2.5f;                             // metres from the wall
        static readonly Vector3[] Round_ = { new Vector3(8.2f, 4.3f, -8.4f), new Vector3(6.2f, 4.3f, -9.9f), new Vector3(9.4f, 4.0f, -8.4f), new Vector3(5.0f, 4.3f, -10.3f) };      // between the lantern and the arches, and out through the middle of one: Story, Options, Sound, Films (tools/art/menuworld/way/indoor.py)
        static readonly int FilmId = Shader.PropertyToID("_Film"), ShownId = Shader.PropertyToID("_Shown"), WallId = Shader.PropertyToID("_Wall");

        void Hang(MenuWorldAsset asset)
        {
            asset.TryLeaf("screen", out var leaf); filmAt = (leaf.A + leaf.C) * 0.5f; filmWide = Vector3.Distance(leaf.A, leaf.B); float w = filmWide * 0.5f, h = w * 9f / 16f; const float over = 0.02f; float x = filmAt.x + 0.006f;
            sheet = new Mesh { name = "The film on the wall", hideFlags = HideFlags.DontSave }; float a = w * (1f + 2f * over), b = h * (1f + 2f * over);
            sheet.SetVertices(new[] { new Vector3(x, filmAt.y - b, filmAt.z - a), new Vector3(x, filmAt.y + b, filmAt.z - a), new Vector3(x, filmAt.y + b, filmAt.z + a), new Vector3(x, filmAt.y - b, filmAt.z + a) });
            sheet.SetUVs(0, new[] { new Vector2(-over, -over), new Vector2(-over, 1f + over), new Vector2(1f + over, 1f + over), new Vector2(1f + over, -over) }); sheet.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0); sheet.RecalculateBounds();
            thrown = new Material(Resources.Load<Shader>("Shaders/OchreMenuFilm")) { hideFlags = HideFlags.DontSave }; film = Part("The film on the wall", sheet, thrown, FallOrder - 1);
        }

        /// <summary>Which first view this turn leaves from. Settled when it begins; the world stands still until it is over.</summary>
        void Stand()
        {
            indoors = HomeFilm.Instance != null && HomeFilm.Instance.Whole; path = indoors ? indoor : street; if (!indoors) return;
            float high = Mathf.Min(filmWide * 9f / 16f, filmWide / (cam != null ? cam.aspect : 16f / 9f));      // it covers the frame, as it does on the screen
            path.Move(0, new OrbitView(filmAt.x + FilmStand, filmAt.y, filmAt.z, -90f, 0f, 2f * Mathf.Atan(high * 0.5f / FilmStand) * Mathf.Rad2Deg));
            for (int i = 1; i < Views; i++) { OrbitView a = path.View(0), b = path.View(i); Vector3 c = Round_[i - 1]; path.Bend(0, i, c.x - (a.X + b.X) * 0.5f, c.y - (a.Y + b.Y) * 0.5f, c.z - (a.Z + b.Z) * 0.5f, 0f, 0f); }
            thrown.SetTexture(FilmId, HomeFilm.Instance.Picture);
        }

        /// The film on the screen gives way to the one on the wall (and back) while the camera stands exactly before it: a tenth of a second.
        bool Draw(float to, float dt)
        {
            var f = HomeFilm.Instance; if (f == null) return true;
            f.Veil = Calm ? to : Mathf.MoveTowards(f.Veil, to, dt / 0.12f); return Mathf.Approximately(f.Veil, to);
        }

        MeshRenderer Part(string name, Mesh mesh, Material m, int order)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.sortingOrder = order; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.allowOcclusionWhenDynamic = false;
            return r;
        }

        /// <summary>World point to a painting's own (u w, v w, w): what the painter's eye stood for (v up, as textures are read).</summary>
        public static Matrix4x4 Projector(in OrbitView v, float aspect)
        {
            var q = Quaternion.Euler(v.Pitch, v.Yaw, 0f); Vector3 r = q * Vector3.right, u = q * Vector3.up, f = q * Vector3.forward, e = new Vector3(v.X, v.Y, v.Z);
            float t = Mathf.Tan(v.Fov * 0.5f * Mathf.Deg2Rad); Vector3 a = r / (2f * t * aspect) + f * 0.5f, b = u / (2f * t) + f * 0.5f;
            var m = Matrix4x4.zero;
            m.SetRow(0, new Vector4(a.x, a.y, a.z, -Vector3.Dot(a, e))); m.SetRow(1, new Vector4(b.x, b.y, b.z, -Vector3.Dot(b, e)));
            m.SetRow(2, new Vector4(f.x, f.y, f.z, -Vector3.Dot(f, e))); m.SetRow(3, new Vector4(0f, 0f, 0f, 1f));
            return m;
        }

        /// <summary>The same, for a piece of the painting that ships on its own (left, top, width, height of 3840 x 2160).</summary>
        static Matrix4x4 Cropped(Matrix4x4 m, Vector4 c)
        {
            Vector4 u = m.GetRow(0), v = m.GetRow(1), w = m.GetRow(2);
            m.SetRow(0, (u * 3840f - w * c.x) / c.z); m.SetRow(1, (v * 2160f - w * (2160f - c.y - c.w)) / c.w);
            return m;
        }

        /// <summary>
        /// The giant has one place in the world, as far past the gate as a mountain stands (asset, Giant). From where the room stands
        /// now he has a bearing, a height and a size, and his painting is turned and grown to them as one piece: he always faces the
        /// eye he was painted for, so he is never sheared. The Story view looks for him, and at that distance the whole street hardly
        /// moves him: from its last step he still stands within the frame he was painted in. Only the look is moved, never the eye.
        /// </summary>
        void PlaceGiant()
        {
            var at = new Vector3(story.X + Along, story.Y, story.Z); Vector3 d0 = (giantAt - new Vector3(story.X, story.Y, story.Z)), d1 = giantAt - at; float grow = d0.magnitude / d1.magnitude;
            Quaternion q0 = Quaternion.LookRotation(d0), q1 = Quaternion.LookRotation(d1); Vector3 r0 = q0 * Vector3.right, u0 = q0 * Vector3.up, f0 = q0 * Vector3.forward, r1 = q1 * Vector3.right, u1 = q1 * Vector3.up, f1 = q1 * Vector3.forward;
            var m = Matrix4x4.identity;
            for (int i = 0; i < 3; i++) { Vector3 a = eyes[0].GetRow(i), b = r1 * (Vector3.Dot(a, r0) / grow) + u1 * (Vector3.Dot(a, u0) / grow) + f1 * Vector3.Dot(a, f0); m.SetRow(i, new Vector4(b.x, b.y, b.z, 0f)); }
            Shader.SetGlobalMatrix(TitanId, Cropped(m, world.GiantCrop));
            Vector3 e0 = q0.eulerAngles, e1 = q1.eulerAngles; var v = story; v.Yaw += Mathf.DeltaAngle(e0.y, e1.y); 
            // Nearer he stands higher and larger: the lens opens a little and the look rises just enough to keep his crown where the painter had it.
            const float Crown = 0.944f; float T(float fov, float share = 1f) => Mathf.Atan(Crown * share * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad)) * Mathf.Rad2Deg; float over = T(v.Fov) - v.Pitch + Mathf.DeltaAngle(0f, e0.x);
            v.Fov += 28f * Mathf.Max(0f, grow - 1f); v.Pitch = T(v.Fov) - over * grow + Mathf.DeltaAngle(0f, e1.x);
            // On a screen wider than the painting the lens closes (Aim), and the look goes up with it, for his crown again.
            if (cam != null && cam.aspect > PaintedAspect + 0.02f)
                foreach (var a in world.Anchors) if (a.View == MenuView.Story) for (int i = 0; i < 4; i++) v.Pitch = T(v.Fov, Mathf.Min(1f, PaintedFrame.Widest(v, cam.aspect, Painted(a), PaintedAspect, Inside))) - over * grow + Mathf.DeltaAngle(0f, e1.x);
            path.Move((int)MenuView.Story, v);
            flock = d1.normalized * 150f - d0.normalized * 150f;                       // the birds about his head go where he goes
        }

        void Awake() { if (Instance != null && Instance != this) { Destroy(gameObject); return; } Instance = this; RenderPipelineManager.beginContextRendering += Drawing; RenderPipelineManager.endContextRendering += Drawn; }
        void OnDestroy()
        {
            RenderPipelineManager.beginContextRendering -= Drawing; RenderPipelineManager.endContextRendering -= Drawn; Rest(false); PutBack(); stand.Dispose(); end.Dispose(); covers.Dispose(); cuts.Dispose(); Shader.SetGlobalVector(OrbitId, Vector4.zero); Shader.SetGlobalVector(MistId, Vector4.zero); paint?.Dispose(); if (last != null) RenderTexture.ReleaseTemporary(last);
            if (shell != null) Destroy(shell); if (stone != null) Destroy(stone); if (lane != null) Destroy(lane); if (flowing != null) Destroy(flowing); if (distant != null) Destroy(distant); if (sailing != null) Destroy(sailing); if (fixedShell != null) Destroy(fixedShell); if (raisedBeyond != null) Destroy(raisedBeyond); if (raisedBeyondLeaves != null) Destroy(raisedBeyondLeaves); if (raisedNear != null) Destroy(raisedNear); if (raisedNearLeaves != null) Destroy(raisedNearLeaves); if (raisedLegs != null) Destroy(raisedLegs); if (raisedLegsLeaves != null) Destroy(raisedLegsLeaves); if (eastWalls != null) Destroy(eastWalls); if (leaves != null) Destroy(leaves); if (live != null) Destroy(live); if (thrown != null) Destroy(thrown); if (cut != null) Destroy(cut); if (lamp != null) Destroy(lamp); if (pieces != null) Destroy(pieces); if (sheet != null) Destroy(sheet); if (sheetTurned != null) Destroy(sheetTurned); if (ironMesh != null) Destroy(ironMesh);
            if (Instance == this) Instance = null;
        }

        bool FindStreet()
        {
            if (cam != null) return true;
            cam = Camera.main; if (cam == null) return false; camT = cam.transform;
            planes.Clear();
            foreach (var p in FindObjectsByType<ParallaxLayer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p.Factor != 0f) planes.Add(p);
            planePos = new Vector3[planes.Count]; planeScale = new Vector3[planes.Count]; planeK = new float[planes.Count];
            for (int i = 0; i < planes.Count; i++) planeK[i] = 1f / (1f - planes[i].Factor);
            // The second Titan's drawing belongs to the walk past the Scar. In the wide world the painted one stands there, but only
            // where the street is not showing the drawing itself: what the player can see never goes away (Leave).
            stoodDown.Clear(); secondTitan.Clear();
            foreach (var g in FindObjectsByType<GiantActor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (g.transform.parent != null && g.transform.parent.name.StartsWith("Plane Titan ("))
                {
                    // he, and what was painted behind him only to close the hole he was cut from
                    var he = g.GetComponent<SpriteRenderer>(); if (he == null) continue;
                    foreach (var r in g.transform.parent.GetComponentsInChildren<SpriteRenderer>(true)) if (r == he || (r.sortingOrder < he.sortingOrder && r.name.StartsWith("Mend ("))) secondTitan.Add((r, r.color));
                }
            // Two of the planes' particle clouds keep their own size whatever their plane does; in depth they have to grow with it.
            foreach (var p in planes) foreach (var ps in p.GetComponentsInChildren<ParticleSystem>(true))
            {
                var m = ps.main; if (m.simulationSpace == ParticleSystemSimulationSpace.Local && m.scalingMode == ParticleSystemScalingMode.Local && ps.transform.lossyScale == Vector3.one) m.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            // The farthest plane's unlit sheets (the night's wash, the high wisps) have no ends of their own: turned, they borrow them.
            sheets.Clear(); if (sheetTurned == null) sheetTurned = new Material(Resources.Load<Shader>("Shaders/OchreSkySheet")) { hideFlags = HideFlags.DontSave };
            foreach (var p in planes) if (p.Factor > 0.93f) foreach (var r in p.GetComponentsInChildren<SpriteRenderer>(true)) if (r.sharedMaterial != null && r.sharedMaterial.shader.name.EndsWith("Sprite-Unlit-Default")) sheets.Add((r, r.sharedMaterial));
            washing.Clear(); if (washed == null) washed = Resources.Load<Texture2D>("Atmosphere/washing_line");
            if (washed != null) foreach (var c in FindObjectsByType<VerletCloth2D>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (c.Texture != null && c.Texture.name == "S_laundry_a" && c.Rest != null && c.Rest.Length > 0) washing.Add((c.GetComponent<MeshRenderer>(), c.Texture, Iron(c)));
            fires.Clear();
            foreach (var l in FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (l.lightType == Light2D.LightType.Point && l.pointLightOuterRadius < 5f && l.color.r > l.color.b * 1.3f && Mathf.Abs(l.transform.position.z) < 0.5f) fires.Add(l);
            // Vines that hang into the walk from over the frame's top edge: seen from the side they would hang from nothing.
            foreach (var p in planes) if (p.Factor < 0f) foreach (var r in p.GetComponentsInChildren<SpriteRenderer>(true)) if (r.name.StartsWith("Canopy ")) stoodDown.Add(r);
            return true;
        }

        /// <summary>Ask for a view. Any time, as often as you like: the turn in hand bends to it, it never starts again.</summary>
        public void Go(MenuView v)
        {
            Wanted = v; int i = (int)v;
            if (blend.Target == i) return;
            if (!turned) Stand();
            if (Calm) { if (dissolve >= 1f) Dissolve(i); return; }          // one at a time: the next is taken up when this one is through
            OrbitView at = path.View(0); if (turned) { at = pose; at.X -= Along; }                             // from where the head is, in the room's own axes
            blend.Go(i, path.Seconds(at, i, world.Cruise, world.Stride));
        }

        /// <summary>Stand at a view at once (a still, a test, Reduced Motion under its dissolve).</summary>
        public void Snap(MenuView v) { Wanted = v; blend.Snap((int)v); }

        static bool Calm => SettingsService.Current != null && SettingsService.Current.ReducedMotion;

        void Update()
        {
            PutBack();                                            // a frame that was never drawn (a minimised window) must not leave the street apart
            if (!Ready || !FindStreet()) return;
            if (!primed) { Prime(); return; }
            if (Wanted != (MenuView)blend.Target) Go(Wanted);
        }

        // Link the two programs and send every texture to the card behind the opaque sky, before anyone asks for a turn.
        void Prime()
        {
            if (primeFrames++ == 0)
            {
                Write(0f); foreach (var r in parts) { r.sortingOrder = -300; r.enabled = true; } covers.Make(root); covers.Prime(true); cuts.Make(); stand.Make(cuts); stand.Prime(true);
                Shader.SetGlobalVector(ShareId, Vector4.one); Shader.SetGlobalVector(InId, Vector4.one);
                return;
            }
            if (primeFrames < 4) return;
            Write(1f); covers.Prime(false); stand.Prime(false); for (int i = 0; i < parts.Length; i++) parts[i].sortingOrder = orders[i];
            Show(false); primed = true;
        }

        void Write(float on) { shell.SetFloat(WriteId, on); fixedShell.SetFloat(WriteId, on); stone.SetFloat(WriteId, on); lane.SetFloat(WriteId, on); flowing.SetFloat(WriteId, on); distant.SetFloat(WriteId, on); eastWalls.SetFloat(WriteId, on); raisedBeyond.SetFloat(WriteId, on); raisedNear.SetFloat(WriteId, on); raisedLegs.SetFloat(WriteId, on); }

        /// <summary>How deep the walkway is behind the children at the start of the street (m), up to the foot of the wall painted there.</summary>
        const float Walk = 1.6f;
        static readonly int WalkId = Shader.PropertyToID("_Walk"); MaterialPropertyBlock walk;

        void Show(bool on)
        {
            covers.Show(on); cuts.Show(on); noRim.enabled = on;
            // the houses beyond the lane and the first yard stand at the lower street's west end: up on the High Parapet, where that street is put away, so are they
            bool below = on && !end.Standing; ext.enabled = fringeBeyond.enabled = reliefBeyond.enabled = reliefBeyondLeaves.enabled = yard.enabled = tree.enabled = below; terrace.enabled = on && end.Standing;
            sky.enabled = clouds.enabled = east.enabled = mid.enabled = front.enabled = water.enabled = near.enabled = legs.enabled = birds.enabled = cloth.enabled = hung.enabled = lantern.enabled = fringe.enabled = reliefNear.enabled = reliefNearLeaves.enabled = reliefLegs.enabled = reliefLegsLeaves.enabled = on; fall.enabled = on && !Calm; film.enabled = on && indoors;
            if (walk == null) walk = new MaterialPropertyBlock(); walk.SetFloat(WalkId, home ? Walk : 0f); yard.SetPropertyBlock(walk);      // at the start of the street its own planes stand where the yard is, all but the walkway along its edge
        }

        void LateUpdate()
        {
            float dt = StepOverride ?? Mathf.Min(Time.unscaledDeltaTime, 0.05f); Rest(coveredAt == Time.frameCount && (primed || !Ready));
            if (dissolve < 1f) Lift(dt);
            bool back = blend.Settled && blend.Target == 0;
            if (!primed || cam == null || (back && (!turned || !indoors || Draw(0f, dt)))) { if (turned) Home(); if (dissolve >= 1f) PresshouseUIChoreographer.Rest(this); else PresshouseUIChoreographer.Publish(this); return; }
            if (!turned) Stand();
            if (!back && (!indoors || Draw(1f, dt))) blend.Step(dt);
            if (blend.Settled && blend.Target == 0 && !indoors) { Home(); PresshouseUIChoreographer.Rest(this); return; }
            if (!turned)
            {
                turned = true; Show(true); pointer = pointerSpeed = Vector2.zero; System.Array.Clear(fit, 0, Views);
                Leave();
            }
            Aim(dt); Air(dt); Turn(dt); PresshouseUIChoreographer.Publish(this);
        }

        /// <summary>The clock of everything that moves out there: one round is four minutes, and every wave, wing and drop goes a whole
        /// number of times into it, so it runs for ever without a step. The wind, the water and the birds keep the game's own time:
        /// when a pause stops the world they stop with it. The giant does not. While all the rest stands still, he still looks at you.</summary>
        public const float Round = 240f;
        readonly GiantGaze gaze = new GiantGaze(); double clock; int rounds; bool calm; float gust; static readonly int GustId = Shader.PropertyToID("_OchreWindGust");
        /// <summary>How long one copy of the channel's water is carried along it (s): a whole number of times into the round (MenuWater.hlsl).</summary>
        const double Copy = 2.0;
        /// <summary>How many rounds of the clock a cloud is on its way, from one end of the land to the other (MenuShell.shader, CLOUD_WAY).</summary>
        const int CloudRounds = 8;
        /// <summary>Tests and stills: the clock and the giant as they stand (seconds into the round, lids, eyes on the player).</summary>
        public float Clock { get => (float)clock; set => clock = value; }
        public Vector3? GiantOverride;
        /// <summary>How far above the street camera its own painted sky ends (m, as that camera measures).</summary>
        const float SkyTop = 5.0f;
        void Air(float dt)
        {
            if (Calm != calm) { calm = Calm; Show(true); }
            if (calm) gaze.Still(); else { gaze.Step(dt, blend.Look((int)MenuView.Story) > 0.94f); clock += StepOverride.HasValue || Time.timeScale > 0f ? dt : 0f; if (clock >= Round) { clock -= Round; rounds = (rounds + 1) % CloudRounds; } }
            float t = (float)(clock / Round), turn = 2f * Mathf.PI; float Wave(int rounds) => (float)(clock / Round * rounds % 1.0) * turn;
            Shader.SetGlobalVector(WindId, new Vector4(Wave(5), Wave(8), Wave(101), Wave(151)));
            Shader.SetGlobalVector(FlowId, new Vector4((float)(clock / Copy), (float)Copy, calm ? 0f : 1f, t));
            // the paintings know no place along the street: their leaves take the gust that passes the street's own camera (what stands in the world takes it where it stands, MenuGust.hlsl)
            float blow = calm ? 0f : Mathf.Clamp01((Shader.GetGlobalFloat(GustId) - 0.7f) / 1.9f); gust = Mathf.Lerp(blow, gust, Mathf.Exp(-2.2f * dt));
            float fire = 0.5f * Mathf.Sin(Wave(1130)) + 0.3f * Mathf.Sin(Wave(1931)) + 0.2f * Mathf.Sin(Wave(443));
            Shader.SetGlobalVector(AirId, new Vector4(calm ? 0f : 1f, 0f, calm ? 0f : 0.10f * fire, gust));
            Vector3 g = GiantOverride ?? new Vector3(gaze.Breath, gaze.Lid, gaze.Down ? 1f : 0f);
            Shader.SetGlobalVector(GiantId, new Vector4(g.x, calm ? 0f : Mathf.Sin(Wave(19)), g.y, g.z)); Shader.SetGlobalVector(LookId, new Vector4(pointer.x * 0.013f, pointer.y * 0.007f, 0f, 0f));
            Shader.SetGlobalVector(ClockId, new Vector4(t, Round, (float)((rounds + clock / Round) / CloudRounds), 0f)); Shader.SetGlobalVector(FlockId, flock);
        }

        void Home()
        {
            turned = false; Wash(0f); stand.Home(); end.Stand(false, null, null); Below(false); SkyDrift.Ends = 0f; Show(false); Shader.SetGlobalVector(OrbitId, Vector4.zero); Shader.SetGlobalVector(MistId, Vector4.zero);
            foreach (var r in stoodDown) Rendering.RenderHolds.Set(this, r, false);
            foreach (var (r, own) in sheets) if (r != null) r.sharedMaterial = own;
            foreach (var (r, _) in secondTitan) Rendering.RenderHolds.Set(this, r, false);
        }

        /// Lift-off: what only works from the street's own eye stands down, unless the street is showing it this very moment.
        void Leave()
        {
            foreach (var r in stoodDown) Rendering.RenderHolds.Set(this, r, true);
            foreach (var (r, _) in sheets) if (r != null) r.sharedMaterial = sheetTurned;
            end.Stand(true, world.Finial, transform); Show(true); Below(end.Standing); SkyDrift.Ends = DriftEnds; Shader.SetGlobalFloat(WestId, end.Standing ? 1f : 0f); Kindle();      // the oak grows from the street's own paint: up on the terrace that is put away, and the oak with it
            stand.Begin(!end.Standing);
            float x = camT.position.x, half = cam.orthographicSize * cam.aspect;
            foreach (var (r, _) in secondTitan) { var b = r.bounds; Rendering.RenderHolds.Set(this, r, b.min.x > x + half || b.max.x < x - half); }
        }

        /// <summary>Over how many metres a cloud or a ship thins out where its route ends (SkyDrift), while the camera can turn that far.</summary>
        const float DriftEnds = 2.4f;

        // Up on the High Parapet the street below is put away with its planes (VistaOverlookZone). What lies in it and belongs to no plane, the copied pages
        // and the grass at the Door, is out of the street camera's sight there; from the wide view it would hang in the air.
        readonly List<Renderer> loose = new List<Renderer>(64), some = new List<Renderer>(64); static readonly string[] Below_ = { "Street inspections", "Door grass (interactive)" };
        void Below(bool away)
        {
            foreach (var r in loose) Rendering.RenderHolds.Set(this, r, false); loose.Clear(); if (!away) return;
            foreach (var n in Below_) { var g = GameObject.Find(n); if (g == null) continue; g.GetComponentsInChildren(true, some); loose.AddRange(some); some.Clear(); }
            foreach (var r in loose) Rendering.RenderHolds.Set(this, r, true);
        }

        // The washing line in the second arch was cut from its painting with bits of the daylight behind it, and its far end hung from the
        // edge of that picture. Nobody can tell before the pale backdrop. Before the dark of a vault it wears a clean cut of the same cloths
        // (tools/art/menuworld/washing.py), once the turn is under way, and hangs from a second iron like its first.
        readonly List<(MeshRenderer line, Texture own, MeshRenderer iron)> washing = new List<(MeshRenderer, Texture, MeshRenderer)>(); Texture2D washed; Mesh ironMesh; MaterialPropertyBlock wash; bool clean;
        static readonly int MainTexId = Shader.PropertyToID("_MainTex"), TintId = Shader.PropertyToID("_Color");

        MeshRenderer Iron(VerletCloth2D c)
        {
            Vector3 a = c.Rest[0], b = c.Rest[c.Rest.Length - 1]; Vector3 At(float x, float y) => new Vector3(Mathf.LerpUnclamped(a.x, b.x, x / 387f), Mathf.LerpUnclamped(a.y, b.y, y / 178f), -0.004f);       // the sheet's own pixels
            float[] from = { 23f, 34f, 64f, 88f }, to = { -39f, -28f, 22f, 46f }; var at = new Vector3[8]; var uv = new Vector2[8]; var white = new Color[8]; var tri = new int[18];
            for (int i = 0; i < 4; i++) for (int j = 0; j < 2; j++) { at[2 * i + j] = At(319f + 21f * j, to[i]); uv[2 * i + j] = new Vector2((4f + 2f * (from[i] - 23f)) / 776f, 1f - (j == 0 ? 44f : 2f) / 356f); white[2 * i + j] = Color.white; }
            for (int i = 0; i < 3; i++) { int k = 2 * i, t = 6 * i; tri[t] = k; tri[t + 1] = k + 1; tri[t + 2] = k + 2; tri[t + 3] = k + 2; tri[t + 4] = k + 1; tri[t + 5] = k + 3; }
            if (ironMesh != null) Destroy(ironMesh); ironMesh = new Mesh { name = "washing line iron", hideFlags = HideFlags.DontSave, vertices = at, uv = uv, colors = white, triangles = tri }; ironMesh.RecalculateBounds();
            var go = new GameObject("Washing line's far iron") { hideFlags = HideFlags.DontSave }; go.transform.SetParent(c.transform, false); go.AddComponent<MeshFilter>().sharedMesh = ironMesh; var own = c.GetComponent<MeshRenderer>();
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = own.sharedMaterial; r.sortingLayerID = own.sortingLayerID; r.sortingOrder = own.sortingOrder; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false; return r;
        }

        void Wash(float away)
        {
            bool now = away > 0.10f; if (wash == null) wash = new MaterialPropertyBlock(); var tint = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.10f, 0.30f, away)));
            for (int i = 0; i < washing.Count; i++)
            {
                var (line, own, iron) = washing[i]; if (line == null || iron == null) continue;
                if (now != clean) { line.GetPropertyBlock(wash); wash.SetTexture(MainTexId, now ? washed : own); line.SetPropertyBlock(wash); iron.enabled = now; }
                if (now) { iron.GetPropertyBlock(wash); wash.SetTexture(MainTexId, washed); wash.SetColor(TintId, tint); iron.SetPropertyBlock(wash); }
            }
            clean = now;
        }

        void Aim(float dt)
        {
            // Wander is wherever the street's own camera is this very frame: its lens and its drift belong to the street
            Vector3 c = camT.position; float D = world.Distance;
            Along = c.x - StreetFraming.TitleAside - world.Hub.x; root.position = new Vector3(Along, 0f, 0f); ext.transform.position = fringeBeyond.transform.position = reliefBeyond.transform.position = reliefBeyondLeaves.transform.position = yard.transform.position = east.transform.position = tree.transform.position = terrace.transform.position = Vector3.zero;
            bool here = Mathf.Abs(Along) < 0.03f; if (here) Along = 0f; if (here != home) { home = here; Show(true); }
            PlaceGiant();
            if (!indoors) path.Move(0, new OrbitView(c.x - Along, c.y, -D, 0f, 0f, 2f * Mathf.Atan(cam.orthographicSize / D) * Mathf.Rad2Deg));
            pose = PoseOverride ?? path.At(blend);
            Vector2 to = PointerOverride ?? Pointer(); if (Calm) to = Vector2.zero;
            Follow(ref pointer.x, ref pointerSpeed.x, to.x, dt); Follow(ref pointer.y, ref pointerSpeed.y, to.y, dt);
            float lens = 1f;
            foreach (var a in world.Anchors)
            {
                if (a.View == MenuView.Wander) continue;
                // the head turned towards an edge of the painting, or a screen wider than it: the lens closes until the picture is all paint again (PaintedFrame)
                int i = (int)a.View; var at = path.View(i); at.Yaw += a.LookYaw * pointer.x; at.Pitch -= a.LookPitch * pointer.y; float most = Mathf.Min(1f, PaintedFrame.Widest(at, cam.aspect, Painted(a), PaintedAspect, Inside));
                if (dt <= 0f || fit[i] <= 0f) { fit[i] = most; fitSpeed[i] = 0f; } else Follow(ref fit[i], ref fitSpeed[i], most, dt, 9f);
                float w = blend.Look(i); if (w <= 0f) continue;
                lens += w * (fit[i] - 1f);
                pose.Yaw += w * a.LookYaw * pointer.x; pose.Pitch -= w * a.LookPitch * pointer.y;
                float yaw = pose.Yaw * Mathf.Deg2Rad; pose.X += w * a.LeanX * pointer.x * Mathf.Cos(yaw); pose.Z -= w * a.LeanX * pointer.x * Mathf.Sin(yaw); pose.Y += w * a.LeanY * pointer.y;
            }
            aside = 0f; float paper = PaperOverride ?? TitleWindow.Margin; if (paper > 0f) for (int i = 1; i < Views; i++) aside += blend.Look(i) * Clear[i] * paper;
            pose.X += Along;                                      // from the room's own axes to the street's
            if (lens < 1f) pose.Fov = 2f * Mathf.Atan(Mathf.Tan(pose.Fov * 0.5f * Mathf.Deg2Rad) * lens) * Mathf.Rad2Deg;
        }

        /// <summary>The paintings' own shape, and how much of their height stays out of sight at the edge, where they give way to the page (MenuShell, Edge).</summary>
        const float PaintedAspect = 16f / 9f, Inside = 0.013f;
        static OrbitView Painted(in MenuWorldAsset.Anchor a) { var v = a.Pose; if (a.Painted > 1f) v.Fov = a.Painted; return v; }

        static void Follow(ref float at, ref float speed, float to, float dt, float rate = 5f)
        {
            float d = at - to, k = Mathf.Exp(-rate * dt), c = speed + rate * d; at = to + (d + c * dt) * k; speed = (speed - rate * c * dt) * k;
        }

        void Turn(float dt)
        {
            float D = world.Distance;
            camPos = camT.position; camRot = camT.rotation; camSize = cam.orthographicSize; camNear = cam.nearClipPlane; camFar = cam.farClipPlane; camOrtho = cam.orthographic; camClear = cam.backgroundColor;
            DepthSpan.StandAll(camPos, D, camSize * cam.aspect, false);
            for (int i = 0; i < planes.Count; i++)
            {
                var t = planes[i].transform; Vector3 p = planePos[i] = t.position, s = planeScale[i] = t.localScale; float k = planeK[i];
                t.position = new Vector3(camPos.x + (p.x - camPos.x) * k, camPos.y + (p.y - camPos.y) * k, D * (k - 1f) + p.z * k);
                t.localScale = new Vector3(s.x * k, s.y * k, s.z);
            }
            DepthSpan.StandAll(camPos, D, camSize * cam.aspect, true);
            applied = true;
            cam.orthographic = false; cam.fieldOfView = pose.Fov; cam.nearClipPlane = NearClip; cam.farClipPlane = FarClip;
            if (aside > 1e-5f) { var m = cam.projectionMatrix; m.m02 = -2f * aside; cam.projectionMatrix = m; shifted = true; }
            var eye = new Vector3(pose.X, pose.Y, pose.Z); camT.SetPositionAndRotation(eye, Quaternion.Euler(pose.Pitch, pose.Yaw, 0f));
            // Some of the street's paint lets a hundredth part of what is behind it through. Where the covers have kept that from being drawn it is
            // this colour, so by night it is the night's and not the day's haze.
            cam.backgroundColor = Color.Lerp(camClear, new Color(0.10f, 0.14f, 0.28f, 1f), SceneLighting.Night);
            float away = indoors ? 1f : 1f - blend.Look(0);
            end.Place(eye, new Vector3(TerraceEnd.Pier, BallAt, -0.95f), away); stand.Stand(away, tree.transform, eye, eyeAt[(int)MenuView.Sound - 1]); covers.Lay(); cuts.Cut();      // (a sheet that is not drawn needs no cover, and the covers know a sheet by its whole picture)
            Vector2 iron = world.LanternAt; lantern.transform.SetLocalPositionAndRotation(new Vector3(iron.x, 0f, iron.y), Quaternion.Euler(0f, Mathf.Atan2(iron.x + root.position.x - eye.x, iron.y - eye.z) * Mathf.Rad2Deg, 0f));     // round as it is, it shows every eye the same side
            Shader.SetGlobalVector(OrbitId, new Vector4(camPos.x, camPos.y, D, 1f));
            Wash(away);
            // the arches under the street are vaults as deep as it is; in the street's own frame they keep the depth it has always had
            Shader.SetGlobalVector(OrbitEyeId, new Vector4(eye.x, eye.y, eye.z, Mathf.Lerp(BridgeDepth.DepthRatio * D, BridgeDepth.VaultDepth, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.35f, away)))));
            for (int i = 0; i < 4; i++)
            {
                share[i] = blend.Look(i + 1);
                float off = Vector3.Distance(eye - root.position, eyeAt[i]); rest[i] = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.07f, 0.35f, off)); line[i] = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.18f, off)); spot[i] = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.01f, 0.07f, off));
            }
            // And where the street does show that drawing, he sleeps on the far plane while he stands past the gate, wide awake. As the look comes
            // to the one, the other goes under in the haze.
            float under = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.70f, blend.Look((int)MenuView.Story)));
            if (under < 1f) foreach (var (r, own) in secondTitan) if (r != null) r.color = new Color(own.r, own.g, own.b, own.a * under);
            if (indoors) { share[3] += blend.Look(0); float films = blend.Look((int)MenuView.Films); thrown.SetFloat(ShownId, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.75f, films))); thrown.SetFloat(WallId, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.4f, 1f - blend.Look(0)))); }
            Shader.SetGlobalVector(ShareId, share); Shader.SetGlobalVector(RestId, rest); Shader.SetGlobalVector(LineId, line); Shader.SetGlobalVector(SpotId, spot); Shader.SetGlobalFloat(HereId, home ? 1f : 0f);
            var light = SceneLighting.Instance; Shader.SetGlobalVector(HourId, light != null ? (Vector4)light.DayTint(1f) : Vector4.one); Shader.SetGlobalVector(ShadeId, light != null ? (Vector4)light.DayTint(0f) : Vector4.one);     // vectors: the ratios are not colours
            // Inside the street's own frame the rest of the world comes in with the turn (MenuShell, Let). The title page looks from
            // beside its bay: a pier it has not stepped clear of yet waits until the eye stands in the opening, or is well on its way.
            float let = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.14f, away));
            float clear = Mathf.Max(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.15f, 0.45f, Mathf.Abs(eye.x - Along - world.Hub.x))), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.55f, away)));
            if (indoors) clear = 1f;
            Shader.SetGlobalVector(InId, new Vector4(let, let * clear, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.02f, away)), indoors ? 1f : 0f));
            Lamps(light); Mist(light, dt, away);
            Shader.SetGlobalVector(FrameId, new Vector4(camPos.x, camPos.y, camSize * cam.aspect, camSize)); Shader.SetGlobalVector(Frame2Id, new Vector4(SkyTop, 0f, 0f, 0f));
        }

        /// Early in the morning mist lies in the lane (MenuMist.hlsl). It thins out over some seconds when the hour is changed. The street one walks knows of
        /// none, so it comes with the turn and is gone before the way back is.
        static readonly int MistId = Shader.PropertyToID("_MenuMist"), MistColorId = Shader.PropertyToID("_MenuMistColor"); float mist;
        const float MistThick = 0.22f, MistHigh = 0.55f;      // how much of what stands in it a metre of it takes away where it lies (one over m), and how high it stands (m)
        void Mist(SceneLighting light, float dt, float away)
        {
            float want = light != null && light.CurrentHour == Ochrebound.Core.Settings.GameSettings.SunMorning ? 1f : 0f; mist = away < 0.02f || dt <= 0f ? want : Mathf.MoveTowards(mist, want, dt / 4f);
            float gone = (float)((rounds + clock / Round) * 0.5 % 1.0);      // half its own pattern's length in a round: 17 cm a second
            Shader.SetGlobalVector(MistId, new Vector4(MistThick * Mathf.SmoothStep(0f, 1f, mist) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.60f, away)), MistHigh, gone, 0f));
            Color c = light != null ? light.HazeColor : Color.white; Shader.SetGlobalVector(MistColorId, new Vector4(c.r, c.g, c.b, 1f));
        }

        /// <summary>The middle of the ball on the terrace's gate pier (m above the lane's own zero).</summary>
        const float BallAt = 5.32f;

        // The lamps of the room, in its own axes (xyz, how far each carries): the one that hangs in it, the magic lantern's light come back off
        // the wall, the iron lantern on the house next door, and the room's second lamp, behind whoever stands at the parapet: the ledger's.
        // What they throw on the masonry, with every shade, was traced once (tools/art/menuworld/light: these are its places and its strengths).
        static readonly Vector4[] LampAt = { new Vector4(2.54f, 5.33f, -13.38f, 11f), new Vector4(-0.60f, 3.90f, -12.35f, 16f), new Vector4(13.435f, 4.60f, -7.18f, 9f), new Vector4(8.7f, 5.15f, -10.9f, 9f) };
        static readonly Vector4[] LampMap = { new Vector4(2.72f, 1.822f, 0.9248f, 0f), new Vector4(5.6f, 4.312f, 2.576f, 0f), new Vector4(5.6f, 3.584f, 1.568f, 0f), new Vector4(0.9f, 0.603f, 0.306f, 0f) };
        static readonly Vector4[] LampLight = { new Vector4(3.4f, 2.278f, 1.156f, 0.3f), new Vector4(18f, 13.86f, 8.28f, 0.75f), new Vector4(2.8f, 1.792f, 0.784f, 0.25f), new Vector4(1.5f, 1.005f, 0.51f, 0.3f) };
        static readonly int LampsId = Shader.PropertyToID("_MenuLamps"), LampColsId = Shader.PropertyToID("_MenuLampCols"), LampMapId = Shader.PropertyToID("_MenuLampMap"), SunId = Shader.PropertyToID("_MenuSun"), RoomId = Shader.PropertyToID("_MenuRoom");
        readonly Vector4[] lampAt = new Vector4[4], lampLight = new Vector4[4], lampMap = new Vector4[4];
        /// Lit as the street's own hearths and windows are: half by dusk, full by night, not at all in the afternoon. By day the sun stands in the
        /// room's air as the hour has it, by night the moon; the magic lantern burns at every hour, and is seen best in the dark.
        void Lamps(SceneLighting light)
        {
            float night = SceneLighting.Night, lit = Mathf.Max(night, Mathf.Clamp01((SceneLighting.Hearth - 1.2f) / 0.7f) * 0.5f); float Turned(int rounds) => (float)(clock / Round * rounds % 1.0);
            for (int i = 0; i < 4; i++)
            {
                Vector4 l = LampAt[i]; l.x += Along; if (lit <= 0.001f) l.w = 0f; lampAt[i] = l;
                float unrest = calm ? 0f : 0.045f * Mathf.Sin(Turned(521 + 118 * i) * 2f * Mathf.PI) + 0.03f * Mathf.Sin(Turned(1249 + 77 * i) * 2f * Mathf.PI), by = lit * (1f + unrest);
                lampMap[i] = LampMap[i] * by; Vector4 c = LampLight[i] * by; c.w = LampLight[i].w; lampLight[i] = c;
            }
            Fires(lit <= 0.001f ? 0f : lit);
            Shader.SetGlobalVectorArray(LampsId, lampAt); Shader.SetGlobalVectorArray(LampColsId, lampLight); Shader.SetGlobalVectorArray(LampMapId, lampMap);
            float strength = light != null ? light.ShaftStrength : 1f; Color tint = (light != null ? light.ShaftTint : new Color(1f, 0.88f, 0.66f)).linear;
            Vector3 sun = new Vector3(tint.r, tint.g, tint.b) * (SunAir * strength), moon = MoonAir; sun = Vector3.Lerp(sun, moon, night);
            Shader.SetGlobalVector(SunId, new Vector4(sun.x, sun.y, sun.z, Mathf.Clamp01(strength) * (1f - night)));
            Shader.SetGlobalVector(RoomId, new Vector4(Along, BeamAir * Mathf.Lerp(0.35f, 1f, lit), calm ? 0f : Turned(2), 0f));
        }
        // What burns along the street, as the wet lane mirrors it at night: the ten that matter most from here, chosen as the turn begins so that
        // none comes or goes in the middle of one, each as bright as it burns this moment.
        readonly List<Light2D> fires = new List<Light2D>(); readonly Light2D[] mirrored = new Light2D[10]; readonly Vector4[] fireAt = new Vector4[10], fireCol = new Vector4[10];
        static readonly int FiresId = Shader.PropertyToID("_MenuFires"), FireColsId = Shader.PropertyToID("_MenuFireCols");
        void Kindle()
        {
            float x = camT.position.x + 12f; float Weight(Light2D l) { float d = (l.transform.position.x - x) / 18f; return l.pointLightOuterRadius * l.pointLightOuterRadius / (1f + d * d); }
            for (int i = 0; i < mirrored.Length; i++)
            {
                Light2D best = null; foreach (var l in fires) if (l != null && System.Array.IndexOf(mirrored, l, 0, i) < 0 && (best == null || Weight(l) > Weight(best))) best = l;
                mirrored[i] = best;
            }
        }
        void Fires(float lit)
        {
            for (int i = 0; i < mirrored.Length; i++)
            {
                var l = mirrored[i]; float on = l != null && l.isActiveAndEnabled ? l.intensity * lit * Wet : 0f; Vector3 at = l != null ? l.transform.position : Vector3.zero; Color c = l != null ? l.color : Color.black;
                fireAt[i] = new Vector4(at.x, at.y, 0f, lit); fireCol[i] = new Vector4(c.r, c.g, c.b, 0f) * on;
            }
            Shader.SetGlobalVectorArray(FiresId, fireAt); Shader.SetGlobalVectorArray(FireColsId, fireCol);
        }
        const float Wet = 1.5f;
        // the most the room's air gives where the sun stands in it, and where the moon does; and what a metre of the lantern's beam gives where it is as wide as the picture
        const float SunAir = 0.028f, BeamAir = 0.0060f; static readonly Vector3 MoonAir = new Vector3(0.0030f, 0.0050f, 0.0095f);

        /// <summary>Stills and tests: the world as the turn stands now, into <paramref name="into"/> (outside the frame loop; the
        /// street is put back before this returns). With the camera home this is the identity the whole idea rests on: the
        /// same picture as the street camera's own, drawn the other way.</summary>
        public void Still(RenderTexture into)
        {
            if (!FindStreet()) return;
            bool was = turned; if (!was) { turned = true; Show(true); Leave(); }
            var target = cam.targetTexture; cam.targetTexture = into; float aspect = cam.aspect; cam.aspect = into.width / (float)into.height;
            Aim(0f); Air(0f); Turn(0f); cam.Render(); PutBack();
            cam.targetTexture = target; cam.ResetAspect(); if (!was) Home();
        }

        void Drawing(ScriptableRenderContext context, List<Camera> cameras) { if (applied && cameras.Contains(cam)) stand.Place(new Vector3(pose.X, pose.Y, pose.Z)); }
        void Drawn(ScriptableRenderContext context, List<Camera> cameras) { if (applied && cameras.Contains(cam)) PutBack(); }

        void PutBack()
        {
            if (!applied) return;
            applied = false; stand.PutBack(); end.PutBack(); cuts.Whole();
            for (int i = 0; i < planes.Count; i++) if (planes[i] != null) { var t = planes[i].transform; t.position = planePos[i]; t.localScale = planeScale[i]; }
            foreach (var (r, own) in secondTitan) if (r != null) r.color = own;
            if (cam == null) return;
            if (shifted) { shifted = false; cam.ResetProjectionMatrix(); }
            cam.orthographic = camOrtho; cam.orthographicSize = camSize; cam.nearClipPlane = camNear; cam.farClipPlane = camFar; cam.backgroundColor = camClear; camT.SetPositionAndRotation(camPos, camRot);
        }

        Vector2 Pointer()
        {
            var m = UnityEngine.InputSystem.Mouse.current; if (m == null) return Vector2.zero;
            Vector2 p = m.position.ReadValue(); return new Vector2(Mathf.Clamp(2f * p.x / Mathf.Max(1, Screen.width) - 1f, -1f, 1f), Mathf.Clamp(2f * p.y / Mathf.Max(1, Screen.height) - 1f, -1f, 1f));
        }

        /// <summary>Where a leaf's corners fall on the screen now (0..1, y down); false when any of them is behind the lens.</summary>
        public bool Corners(in MenuWorldAsset.Leaf leaf, float[] into, int at)
        {
            float t = Mathf.Tan(pose.Fov * 0.5f * Mathf.Deg2Rad), aspect = cam != null ? cam.aspect : 16f / 9f; var q = Quaternion.Inverse(Quaternion.Euler(pose.Pitch, pose.Yaw, 0f)); var e = new Vector3(pose.X - Along, pose.Y, pose.Z);
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = q * ((i == 0 ? leaf.A : i == 1 ? leaf.B : i == 2 ? leaf.C : leaf.D) - e);
                if (p.z < 0.05f) return false;
                into[at + 2 * i] = 0.5f + aside + p.x / (2f * p.z * t * aspect); into[at + 2 * i + 1] = 0.5f - p.y / (2f * p.z * t);
            }
            return true;
        }

        const float DissolveTime = 0.34f;
        /// Reduced Motion: no turn. The picture that is there is kept, the view asked for is put in place behind it, and the
        /// old one is lifted off. Nothing moves and nothing goes dark.
        void Dissolve(int view)
        {
            for (int i = 0; i < Views; i++) before[i] = blend.Look(i);
            if (veil == null)
            {
                var go = new GameObject("Menu dissolve", typeof(Canvas), typeof(UnityEngine.UI.RawImage)); go.transform.SetParent(root, false);
                var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = -100;
                veil = go.GetComponent<UnityEngine.UI.RawImage>(); veil.raycastTarget = false;
            }
            last = RenderTexture.GetTemporary(Mathf.Max(1, cam.pixelWidth), Mathf.Max(1, cam.pixelHeight), 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, Mathf.Max(1, UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset != null ? UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset.msaaSampleCount : 1));     // with the edges the street itself has
            Still(last); veil.texture = last; veil.color = Color.white; veil.enabled = true;
            dissolve = 0f; blend.Snap(view);
        }

        void Lift(float dt)
        {
            dissolve = Mathf.Min(1f, dissolve + dt / DissolveTime);
            veil.color = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, dissolve));
            if (dissolve >= 1f) { veil.enabled = false; veil.texture = null; RenderTexture.ReleaseTemporary(last); last = null; }
        }
    }
}
