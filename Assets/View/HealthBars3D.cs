using System.Collections.Generic;
using UnityEngine;

namespace GeneGearView
{
    // All camera-facing health bars share one mesh. Hover labels remain text, not geometry.
    internal sealed class HealthBars3D
    {
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Vector3> bands = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> indices = new List<int>();
        readonly Mesh mesh;
        readonly Material material;
        Vector3 right, cameraUp, up, front;
        public Quaternion Rotation { get; private set; }
        static readonly Color32 Base = new Color32(20,23,26,255);
        static readonly Color32 Red = new Color32(224,89,79,255);
        static readonly Color32 Green = new Color32(94,209,122,255);
        static readonly Color32 Shield = new Color32(78,209,255,255);
        static readonly Color32 Yellow = new Color32(245,196,66,255);
        static readonly Color32 Mint = new Color32(119,255,204,255);
        static readonly Color32 White = new Color32(240,240,245,255);
        static readonly Color32 Purple = new Color32(215,139,252,255);

        public HealthBars3D(Transform root)
        {
            var go = new GameObject("Health bars");
            go.transform.SetParent(root,false);
            mesh = new Mesh { name = "Health bars", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.MarkDynamic();
            material = new Material(Resources.Load<Shader>("FieldInk")) { renderQueue = 3002 };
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
            bands.Clear();
            Rotation = camera ? camera.transform.rotation : Quaternion.identity;
            right = Rotation * Vector3.right;
            cameraUp = Rotation * Vector3.up;
            front = Rotation * Vector3.back * .015f;
        }

        public void Add(Vector3 center, EntityViewState state, bool showIdentity)
        {
            // A second row would cover the rear bud. Hold the top of the shield
            // in place so this stack also clears the unit in the next lane.
            bool compact=showIdentity && state.HeadCount>0;
            up=compact ? cameraUp*.68f : cameraUp;
            if (compact) center+=(cameraUp-up)*.12f;
            float f = Mathf.Clamp01(state.HpFrac);
            Bar(center,.42f,.05f,Base);
            Bar(center+front+right*((f-1)*.4f),f*.4f,.035f,state.IsEnemy || f <= .25f ? Red : f > .5f ? Green : Yellow);
            if (state.ShieldFrac>0)
            {
                // Share the top border with HP in camera space, including during expansion.
                Vector3 top = center + up*.085f;
                Bar(top,.42f,.035f,Base);
                float shield=state.ShieldFrac;
                Bar(top+front+right*((shield-1)*.4f),shield*.4f,.023f,Shield);
            }
            if (showIdentity) Identity(center,state);
        }

        // Encode handedness by direction and immunity by count. The shield stays flush above HP.
        void Identity(Vector3 center,EntityViewState state)
        {
            var line=center-up*.135f;
            if (state.ShowHand)
            {
                var origin=line-right*.34f;
                Bar(origin,.08f,.080f,Base);
                var p=origin+front;
                if (state.Hand==0) Bar(p,.04f,.04f,White);
                else if (state.Hand==2)
                    Quad(p-right*.063f,p+up*.062f,p+right*.063f,p-up*.062f,Yellow);
                else
                {
                    var offset=right*(state.Hand*.055f);
                    var side=p-offset;
                    var width=up*.055f;
                    Quad(p+offset,side+width,side-width,p+offset,state.Hand<0 ? Mint : Shield);
                }
                int marks=state.Antibody==2 ? 2 : state.Antibody==0 ? 0 : 1;
                for(int i=0;i<marks;i++)
                {
                    var mark=line+right*(-.215f+.076f*i);
                    Bar(mark,.038f,.078f,Base);
                    Bar(mark+front,.022f,.05f,Yellow);
                }
                if (state.Exposure>0)
                {
                    float f=Mathf.Clamp01(state.Exposure);
                    // Keep the marked enemy's conversion bar clear of its three mass indicators.
                    var track=line+right*(state.IsEnemy ? -.04f : .16f);
                    Bar(track,.26f,.049f,Base);
                    Bar(track+front+right*(.246f*(f-1)),.246f*f,.028f,Purple);
                }
            }
            if (state.Mass<1) return;
            int blocks=state.Mass>=6 ? 3 : state.Mass>=3 ? 2 : 1;
            for(int i=0;i<blocks;i++)
            {
                var x=line+right*(.37f-.091f*i);
                Bar(x,.045f,.059f,Base);
                Bar(x+front,.029f,.042f,White);
            }
        }

        void Bar(Vector3 center, float w, float h, Color32 color)
        {
            var x = right*w;
            var y = up*h;
            Quad(center-x-y,center-x+y,center+x+y,center+x-y,color);
        }

        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color)
        {
            int i = points.Count;
            points.Add(a); points.Add(b); points.Add(c); points.Add(d);
            bands.Add(new Vector3(0,0,5)); bands.Add(new Vector3(0,1,5));
            bands.Add(new Vector3(1,1,5)); bands.Add(new Vector3(1,0,5));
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
            mesh.SetUVs(0,bands);
            mesh.SetTriangles(indices,0,points.Count/4*6,0);
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}
