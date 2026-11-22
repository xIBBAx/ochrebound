using Ochrebound.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.EditorTools
{
    /// <summary>Gate 1 / Gate 2 movement room: flat run-up, ledges at jump heights, a wall to stop
    /// against, a gap for coyote time, and the wind. Built from code so it is reviewable and repeatable.</summary>
    public static class GateRoomBuilder
    {
        public const string ScenePath = ProjectSetup.Root + "/Scenes/GateRoom.unity";

        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var stone = AssetDatabase.LoadAssetAtPath<Sprite>(ProjectSetup.Root + "/Art/Textures/stone.png");
            var paper = AssetDatabase.LoadAssetAtPath<Sprite>(ProjectSetup.Root + "/Art/Textures/paper.png");

            var camGo = new GameObject("Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = CameraRigBuilder.BaseOrtho;   // fixed for the whole level: see CameraRigBuilder
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.937f, 0.898f, 0.812f);
            camGo.transform.position = new Vector3(0, 1.4f, -10);
            camGo.AddComponent<UniversalAdditionalCameraData>();

            var light = new GameObject("Sun (global)").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;
            light.color = Color.white;

            new GameObject("Wind").AddComponent<WindService>();

            var bg = new GameObject("Paper");
            var bsr = bg.AddComponent<SpriteRenderer>();
            bsr.sprite = paper;
            bsr.drawMode = SpriteDrawMode.Tiled;
            bsr.size = new Vector2(160, 40);
            bsr.sortingOrder = -100;
            bg.transform.position = new Vector3(20, 6, 5);

            // Gate 2 feel room. Open floor first (the run-up, full run and turnaround skid need ~12 m),
            // then a low ledge, a high ledge, a floating shelf and a 4 m gap between raised banks.
            Block("Ground", new Vector2(-20, -3), new Vector2(95, 3), stone);
            Block("Wall", new Vector2(-16, 0), new Vector2(1, 6), stone);
            Block("Ledge low", new Vector2(16, 0), new Vector2(3, 0.9f), stone);
            Block("Ledge high", new Vector2(21, 0), new Vector2(2.6f, 1.9f), stone);
            Block("Shelf", new Vector2(26.5f, 2.6f), new Vector2(3.5f, 0.35f), stone);
            Block("Before gap", new Vector2(24.5f, 0), new Vector2(5.5f, 1.2f), stone);
            Block("Gap far side", new Vector2(34, 0), new Vector2(12, 1.2f), stone);
            Block("Far wall", new Vector2(53, 0), new Vector2(1, 6), stone);
            // a low beam over the far bank (bank top 1.2 m): its underside, 1.12 m above the bank, is too low to stand under
            // (box 1.36 m) and clears the tucked box (0.86 m) and the drawn crouch (tallest drawing 1.086 m, motion gate)
            Block("Low beam", new Vector2(41.8f, 2.32f), new Vector2(3.6f, 0.45f), stone);

            var root = new GameObject("Ishia");
            root.transform.position = new Vector3(0, 0, 0);
            var input = root.AddComponent<PlayerInput2D>();
            var body = root.AddComponent<PlatformerController>();
            body.Input = input;
            body.Tuning = AssetDatabase.LoadAssetAtPath<MovementTuningAsset>(ProjectSetup.TuningPath);
            body.WorldMask = 1 << ProjectSetup.WorldLayer;
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = ProjectSetup.CharacterDye != null ? ProjectSetup.CharacterDye : ProjectSetup.SpriteLit;
            sr.sortingOrder = 10;
            var anim = visual.AddComponent<FrameAnimator>();
            anim.Art = AssetDatabase.LoadAssetAtPath<CharacterArt>(CharacterArtImporter.Root + "/Ishia/IshiaArt.asset");
            visual.AddComponent<DyeApplier>().Animator = anim;   // wears whatever the ledger says is equipped
            body.Visual = visual.transform;
            var driver = root.AddComponent<CharacterAnimationDriver>();
            driver.Body = body;
            driver.Anim = anim;
            driver.Sprite = sr;
            var scarf = new GameObject("Scarf tails");
            var mr = scarf.AddComponent<MeshRenderer>();
            scarf.AddComponent<MeshFilter>();
            mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + "/ScarfTail.mat");
            mr.sortingOrder = 9;
            var ribbon = scarf.AddComponent<ScarfRibbon>();
            ribbon.Driver = driver;
            ribbon.Body = body;
            var cap = root.AddComponent<CaptureDriver>();
            cap.Body = body;
            cap.Driver = driver;
            cap.Anim = anim;

            CameraRigBuilder.Build(cam, body, new Rect(-16f, -3f, 70f, 15f), out _);
            WorldBuilder.AddFoley(body, anim, driver, AssetDatabase.LoadAssetAtPath<Ochrebound.Game.Audio.SoundBank>(AudioBankBuilder.BankPath));

            var spawner = root.AddComponent<CharacterSpawner>();   // Ishia or Kai, as chosen
            spawner.Roster = SelectSceneBuilder.LoadOrCreateRoster();
            spawner.Animator = anim;
            spawner.ScarfTail = scarf;

            MenuBuilder.Pause(camGo, cam, CameraRigBuilder.BaseOrtho, false);
            MenuBuilder.Touch(camGo, cam, CameraRigBuilder.BaseOrtho);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static void Block(string name, Vector2 bottomLeft, Vector2 size, Sprite sprite)
        {
            var go = new GameObject(name) { layer = ProjectSetup.WorldLayer };
            go.transform.position = new Vector3(bottomLeft.x + size.x * 0.5f, bottomLeft.y + size.y * 0.5f, 0);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = size;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = size;
            sr.sortingOrder = 0;
            sr.sharedMaterial = ProjectSetup.SpriteLit;
        }
    }
}
