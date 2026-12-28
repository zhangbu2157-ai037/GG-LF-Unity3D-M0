using System.Collections.Generic;
using GeneGearSim.Canonical;
using UnityEngine;
using UnityEngine.Rendering;

namespace GeneGearView
{
    // One pulse in the board's XZ plane. Its origin stays where the shot was emitted.
    public readonly struct RadiationWave2D
    {
        // R and speed fix travel time. The chosen terminal amplitude fixes the decay rate.
        public const float EdgeAmplitude = .18f;
        public const float Wavelength = (float)(2 * RadianceWave.TickInterval * RadianceWave.Speed);
        public readonly Vector2 Center;
        public readonly float Radius, Amplitude;

        public static float DecayRate(double range)
        {
            double seconds = RadianceWave.TravelTime(range);
            return seconds > 0 ? (float)(-System.Math.Log(EdgeAmplitude)/seconds) : 0;
        }

        public RadiationWave2D(RadianceWave wave,int rows,int cols,float substep)
        {
            var p = ViewState.CellToWorld(wave.Row,wave.Col,rows,cols);
            Center = new Vector2(p.x,p.z);
            double elapsed = System.Math.Min(RadianceWave.TravelTime(wave.MaxRadius),
                wave.Age + Mathf.Clamp(substep,0,(float)CanonicalSimulation.DefaultStep));
            Radius = (float)wave.RadiusAt(elapsed);
            Amplitude = Mathf.Exp(-DecayRate(wave.MaxRadius)*(float)elapsed);
        }
    }

    // Build a single field even when pulses overlap. No transparent per-emitter rings:
    // summation must precede squaring, otherwise opposite phases cannot cancel.
    internal sealed class RadiationField2D
    {
        readonly Transform parent;
        readonly List<Vector3> positions = new List<Vector3>();
        readonly List<Vector4> parameters = new List<Vector4>();
        readonly List<int> triangles = new List<int>();
        Mesh sources, plane;
        Material accumulate, display;
        MeshRenderer renderer;
        RenderTexture field;
        CommandBuffer commands;
        bool normalized;

        public RadiationField2D(Transform parent) { this.parent = parent; }

        void Create()
        {
            var format = RenderTextureFormat.RGHalf;
            if (!SystemInfo.SupportsBlendingOnRenderTextureFormat(format))
                format = RenderTextureFormat.ARGBHalf;
            normalized = !SystemInfo.SupportsBlendingOnRenderTextureFormat(format);
            // Odd dimensions centre a texel on the origin for symmetric interference fringes.
            int size = Application.isMobilePlatform ? 385 : 641;
            field = new RenderTexture(size,size,0,normalized ? RenderTextureFormat.ARGB32 : format,
                RenderTextureReadWrite.Linear) {
                name = "Signed radiation field", filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp, useMipMap = false
            };
            commands = new CommandBuffer { name = "Sum radiation amplitudes" };
            sources = new Mesh { name = "Radiation sources", indexFormat = IndexFormat.UInt32 };
            sources.MarkDynamic();
            accumulate = new Material(Resources.Load<Shader>("RadiationAccumulate"));
            accumulate.SetFloat("_Wavelength",RadiationWave2D.Wavelength);
            display = new Material(Resources.Load<Shader>("RadiationDisplay")) { mainTexture = field };
            plane = new Mesh {
                name = "Radiation plane",
                vertices = new[] { new Vector3(-1,0,-1),new Vector3(-1,0,1),
                    new Vector3(1,0,1),new Vector3(1,0,-1) },
                uv = new[] { Vector2.zero,Vector2.up,Vector2.one,Vector2.right },
                triangles = new[] { 0,1,2,0,2,3 }
            };
            var go = new GameObject("Radiation field");
            go.transform.SetParent(parent,false);
            go.transform.localPosition = Vector3.up*.085f;
            go.AddComponent<MeshFilter>().sharedMesh = plane;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = display;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void Corner(RadiationWave2D wave,float x,float y)
        {
            float dx = wave.Radius*x, dy = wave.Radius*y;
            positions.Add(new Vector3(wave.Center.x+dx,0,wave.Center.y+dy));
            parameters.Add(new Vector4(dx,dy,wave.Radius,wave.Amplitude));
        }

        public void Draw(CanonicalSimulation sim,float substep)
        {
            positions.Clear();
            parameters.Clear();
            triangles.Clear();
            float extent = 4;
            void AddWave(RadianceWave wave)
            {
                if (wave.Done || wave.MaxRadius <= RadianceWave.StartRadius) return;
                var pulse = new RadiationWave2D(wave,sim.Rows,sim.Cols,substep);
                float reach = Mathf.Max(Mathf.Abs(pulse.Center.x),Mathf.Abs(pulse.Center.y))+(float)wave.MaxRadius;
                extent = Mathf.Max(extent,Mathf.Ceil(reach));
                int i = positions.Count;
                Corner(pulse,-1,-1); Corner(pulse,-1,1); Corner(pulse,1,1); Corner(pulse,1,-1);
                triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
                triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3);
            }
            foreach (var unit in sim.Units) foreach (var wave in unit.RadWaves) AddWave(wave);
            foreach (var pulse in sim.HostileWaves) AddWave(pulse.Wave);
            if (positions.Count == 0)
            {
                if (renderer && renderer.enabled) renderer.enabled = false;
                return;
            }
            if (!field) Create();
            if (!field.IsCreated()) field.Create();
            sources.Clear();
            sources.SetVertices(positions);
            sources.SetUVs(0,parameters);
            sources.SetTriangles(triangles,0);
            // Split positive/negative contributions into R/G. Scale only on UNorm targets
            // so combining many sources cannot clip either sign before subtraction.
            float scale = normalized ? positions.Count/4f : 1;
            accumulate.SetFloat("_InvScale",1/scale);
            accumulate.SetFloat("_InvExtent",1/extent);
            display.SetFloat("_Scale",scale);
            renderer.transform.localScale = new Vector3(extent,1,extent);
            renderer.enabled = true;
            commands.Clear();
            commands.SetRenderTarget(field);
            commands.ClearRenderTarget(false,true,Color.clear);
            commands.DrawMesh(sources,Matrix4x4.identity,accumulate,0,0);
            Graphics.ExecuteCommandBuffer(commands);
        }

        public void Dispose()
        {
            commands?.Release();
            if (field) field.Release();
            Object.Destroy(field);
            Object.Destroy(plane);
            Object.Destroy(sources);
            Object.Destroy(display);
            Object.Destroy(accumulate);
        }
    }
}
