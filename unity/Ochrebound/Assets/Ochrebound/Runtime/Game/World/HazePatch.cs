using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Hot air over a fire (the smith's forge, the baker's oven): a quad lying exactly over a piece of a painted plane,
    /// drawn with that plane's own texture, normal map and sun mask through WorldLit with its heat warp on, so the same
    /// lights fall on it and only the shimmer differs. Rebuilt on enable from its serialized rect (the mesh is not saved).
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class HazePatch : MonoBehaviour
    {
        public Texture2D Plane, Normal, Mask;
        public Vector2 Size;                 // metres
        public Rect Uv;                      // the piece of the plane texture (0..1)
        public float Strength = 0.006f;
        Mesh mesh;

        void OnEnable()
        {
            ReleaseMesh();
            mesh = new Mesh { name = "heat haze", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[] { Vector3.zero, new Vector3(Size.x, 0f), new Vector3(0f, Size.y), new Vector3(Size.x, Size.y) };
            mesh.uv = new[] { Uv.min, new Vector2(Uv.xMax, Uv.yMin), new Vector2(Uv.xMin, Uv.yMax), Uv.max };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = GetComponent<MeshRenderer>();
            var mpb = new MaterialPropertyBlock(); r.GetPropertyBlock(mpb);
            if (Plane != null) mpb.SetTexture("_MainTex", Plane);
            if (Normal != null) mpb.SetTexture("_NormalMap", Normal);
            if (Mask != null) mpb.SetTexture("_MaskTex", Mask);
            mpb.SetFloat("_Warp", Strength);
            mpb.SetVector("_WarpRect", new Vector4(Uv.xMin, Uv.yMin, Uv.xMax, Uv.yMax));
            r.SetPropertyBlock(mpb);
        }

        void OnDisable() => ReleaseMesh();

        void ReleaseMesh()
        {
            if (mesh == null) return;
            var mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh == mesh) mf.sharedMesh = null;
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
            mesh = null;
        }
    }
}
