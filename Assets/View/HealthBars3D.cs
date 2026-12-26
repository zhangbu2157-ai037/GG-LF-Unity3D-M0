using System.Collections.Generic;
using UnityEngine;

namespace GeneGearView
{
    // All camera-facing health bars share one mesh. Hover labels remain text, not geometry.
    internal sealed class HealthBars3D
    {
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> indices = new List<int>();
        readonly Mesh mesh;
        readonly Material material;
        Vector3 right, up, front;
        public Quaternion Rotation { get; private set; }
        static readonly Color32 Base = new Color32(20,23,26,255);
        static readonly Color32 Red = new Color32(224,89,79,255);
        static readonly Color32 Green = new Color32(94,209,122,255);
        static readonly Color32 Shield = new Color32(78,209,255,255);
        static readonly Color32 Yellow = new Color32(245,196,66,255);

        public HealthBars3D(Transform root)
        {
            var go = new GameObject("Health bars");
            go.transform.SetParent(root,false);
            mesh = new Mesh { name = "Health bars", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.MarkDynamic();
            material = new Material(Shader.Find("Sprites/Default")) { renderQueue = 3002 };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void Begin(Camera camera)
        {
            points.Clear();
            colors.Clear();
            Rotation = camera ? camera.transform.rotation : Quaternion.identity;
            right = Rotation * Vector3.right;
            up = Rotation * Vector3.up;
            front = Rotation * Vector3.back * .015f;
        }

        public void Add(Vector3 center, float fraction, bool enemy, float shield)
        {
            float f = Mathf.Clamp01(fraction);
            Bar(center,.42f,.05f,Base);
            Bar(center+front+right*((f-1)*.4f),f*.4f,.035f,enemy || f <= .25f ? Red : f > .5f ? Green : Yellow);
            if (shield <= 0) return;
            // Share the top border with HP in camera space, including during expansion.
            Vector3 top = center + up*.085f;
            Bar(top,.42f,.035f,Base);
            Bar(top+front+right*((shield-1)*.4f),shield*.4f,.023f,Shield);
        }

        void Bar(Vector3 center, float w, float h, Color32 color)
        {
            int i = points.Count;
            var x = right*w;
            var y = up*h;
            points.Add(center-x-y); points.Add(center-x+y);
            points.Add(center+x+y); points.Add(center+x-y);
            for (int n=0; n<4; n++) colors.Add(color);
            if (indices.Count < points.Count/4*6)
            {
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }
        }

        public void Flush()
        {
            if (points.Count == 0 && mesh.vertexCount == 0) return;
            mesh.Clear();
            if (points.Count == 0) return;
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0,points.Count/4*6,0);
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}
