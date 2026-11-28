using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The ground's living extras (28 Nov 2026), kept in Resources/World/GroundStyle.asset (made by Editor/GroundAssets):
    /// the painted grass tufts and their GrassTuft material, and the dry fig leaf for the footstep motes. They join the
    /// Hero Frame street when it loads (a GrassField along the Door's grass; GroundFX's leaf), so the scene file (and the
    /// music component it holds) is never re-saved for them. Nothing is added twice (a scene that already has a
    /// GrassField keeps its own).
    /// </summary>
    [CreateAssetMenu(menuName = "Ochrebound/Ground Style")]
    public sealed class GroundStyle : ScriptableObject
    {
        public Sprite[] Tufts;
        public Material GrassMaterial;
        public Sprite Leaf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene;
            Join(SceneManager.GetActiveScene());
        }

        static void OnScene(Scene s, LoadSceneMode m) => Join(s);

        static void Join(Scene s)
        {
            if (s.name != "HeroFrame_OldQuarter") return;
            var st = Resources.Load<GroundStyle>("World/GroundStyle");
            if (st == null) { Debug.LogWarning("[Ochrebound] Resources/World/GroundStyle is missing: no interactive grass, no fig leaves"); return; }
            foreach (var fx in Object.FindObjectsByType<GroundFX>(FindObjectsSortMode.None)) if (fx.Leaf == null) fx.Leaf = st.Leaf;
            if (Object.FindAnyObjectByType<GrassField>() != null) return;
            var go = new GameObject("Door grass (interactive)");
            SceneManager.MoveGameObjectToScene(go, s);
            var gf = go.AddComponent<GrassField>();
            gf.Tufts = st.Tufts; gf.Material = st.GrassMaterial;
        }
    }
}
