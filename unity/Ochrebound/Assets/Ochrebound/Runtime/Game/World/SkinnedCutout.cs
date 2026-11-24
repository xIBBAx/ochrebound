using System;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A figure cut from the painted plate, bent by bones (Hero Frame: the pressman pulling the lever, the woman lifting
    /// her sheet, the townsfolk talking). A grid mesh lies over the painting's own pixels; each vertex follows its two
    /// nearest bones with linear-blend skinning, so a spine leans, an arm lifts, a lever swings about its pivot and the
    /// painting stretches smoothly between them, never tearing at a joint. The mesh and its weights are made by the
    /// scene builder (HeroFrameBuilder) and kept here, rebuilt on enable; CutoutMotion sets the bone angles.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class SkinnedCutout : MonoBehaviour
    {
        [Serializable] public struct Bone { public string Name; public Vector2 Pivot, Tip; public int Parent; }
        public Bone[] Bones;
        public float[] Angles;                       // degrees, counter-clockwise, set every frame by CutoutMotion
        public Vector3[] Rest;
        public Vector2[] Uv;
        public int[] Triangles;
        public Vector2Int[] BoneOf;                  // the two bones of each vertex
        public float[] WeightA;                      // weight of the first (the second is 1 - it)
        public Texture2D Texture;
        Mesh mesh;
        Vector3[] work;
        Matrix4x4[] m;

        void OnEnable()
        {
            if (Rest == null || Rest.Length == 0) return;
            mesh = new Mesh { name = name + " (skinned cut-out)" };
            mesh.MarkDynamic();
            mesh.vertices = Rest; mesh.uv = Uv; mesh.triangles = Triangles;
            var cols = new Color[Rest.Length]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.white; mesh.colors = cols;
            mesh.RecalculateBounds();
            var b = mesh.bounds; b.Expand(0.6f); mesh.bounds = b;
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = GetComponent<MeshRenderer>();
            var mpb = new MaterialPropertyBlock(); r.GetPropertyBlock(mpb);
            if (Texture != null) mpb.SetTexture("_MainTex", Texture);
            r.SetPropertyBlock(mpb);
            work = new Vector3[Rest.Length];
            m = new Matrix4x4[Bones.Length];
            if (Angles == null || Angles.Length != Bones.Length) Angles = new float[Bones.Length];
            Deform();
        }

        void OnDisable() { if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); } }

        void LateUpdate() => Deform();

        public void Deform()
        {
            if (mesh == null || Bones == null) return;
            for (int i = 0; i < Bones.Length; i++)
            {
                var p = (Vector3)Bones[i].Pivot;
                var local = Matrix4x4.Translate(p) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, Angles[i])) * Matrix4x4.Translate(-p);
                m[i] = Bones[i].Parent >= 0 ? m[Bones[i].Parent] * local : local;   // parents come before children
            }
            for (int v = 0; v < Rest.Length; v++)
            {
                var bo = BoneOf[v]; float w = WeightA[v];
                work[v] = m[bo.x].MultiplyPoint3x4(Rest[v]) * w + m[bo.y].MultiplyPoint3x4(Rest[v]) * (1f - w);
            }
            mesh.vertices = work; mesh.RecalculateBounds();   // the culling box follows the swing
        }
    }
}
