using GeneGearSim.Canonical;
using GeneGearView;
using NUnit.Framework;
using UnityEngine;

namespace GeneGearTests
{
    public class RadiationFieldTests
    {
        [TestCase(1.5f)]
        [TestCase(2.5f)]
        [TestCase(3.5f)]
        public void DecayFollowsActualFlightTime(float range)
        {
            var shot = new RadianceWave { Row=1, Col=3, MaxRadius=range, Duration=RadianceWave.TravelTime(range) };
            var start = new RadiationWave2D(shot,5,7,0);
            Assert.AreEqual(1,start.Amplitude);
            Assert.AreEqual(.5f,start.Radius);
            var next = new RadiationWave2D(shot,5,7,.025f);
            Assert.AreEqual(.55f,next.Radius,.0001f);
            Assert.AreEqual(0,shot.Age);
            shot.Age = shot.Duration*.5;
            var mid = new RadiationWave2D(shot,5,7,0);
            Assert.AreEqual(Mathf.Sqrt(RadiationWave2D.EdgeAmplitude),mid.Amplitude,.0001f);
            shot.Age = shot.Duration;
            var end = new RadiationWave2D(shot,5,7,0);
            Assert.AreEqual(range,end.Radius,.0001f);
            Assert.AreEqual(RadiationWave2D.EdgeAmplitude,end.Amplitude,.0001f);
            shot.Row++; shot.Col++;
            Assert.AreEqual(end.Center,new RadiationWave2D(shot,7,9,0).Center);
        }

        [Test]
        public void RealFieldAddsBeforeSquaringAndClearsWhenPulsesEnd()
        {
            var sim = CanonicalSimulation.CreateSandbox("ark_rad",rows:7);
            var board = new GameObject("FieldTest").AddComponent<BoardView3D>();
            var camera = Camera.main;
            var pixel = new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);
            var active = RenderTexture.active;
            try
            {
                board.Init(sim);
                var a = sim.SandboxUnit;
                var b = CanonicalSimulation.CreateSandbox("ark_rad",rows:7).SandboxUnit;
                b.Id = sim.NextEntityId++;
                a.Row=2; b.Row=4;
                sim.Units.Add(b);
                RadianceWave Pulse(int row) => new RadianceWave {
                    Row=row, Col=3, Age=.4, MaxRadius=3, Duration=RadianceWave.TravelTime(3)
                };
                a.RadWaves.Add(Pulse(a.Row));
                board.Refresh(0);
                var surface = board.transform.Find("Radiation field").GetComponent<MeshRenderer>();
                Assert.IsTrue(surface.enabled);
                Assert.IsNull(surface.GetComponent<Collider>());
                var mat = surface.sharedMaterial;
                var rt = (RenderTexture)mat.mainTexture;
                float Read(float z)
                {
                    RenderTexture.active = rt;
                    int row = rt.height/2+Mathf.RoundToInt(z*rt.height/(2*surface.transform.localScale.z));
                    pixel.ReadPixels(new Rect(rt.width/2,row,1,1),0,0,false);
                    var c = pixel.GetPixel(0,0);
                    RenderTexture.active = active;
                    float e = (c.r-c.g)*mat.GetFloat("_Scale");
                    return e*e;
                }
                float baseline = Read(0);
                Assert.Greater(baseline,.005f);
                Assert.Greater(Read(.25f),.16f);
                Assert.Less(Read(-1),.0001f);
                b.RadWaves.Add(Pulse(b.Row));
                board.Refresh(0);
                Assert.AreEqual(4,Read(0)/baseline,.025f);
                // At +1/4 wavelength the path difference is half a wavelength.
                Assert.Less(Read(.25f),.001f);
                float frozen = Read(0);
                board.Refresh(0);
                Assert.AreEqual(frozen,Read(0),.0001f);
                a.RadWaves.Clear();
                b.RadWaves.Clear();
                board.Refresh(0);
                Assert.IsFalse(surface.enabled);
            }
            finally
            {
                RenderTexture.active = active;
                Object.DestroyImmediate(pixel);
                Object.DestroyImmediate(board.gameObject);
                if (!camera && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }
    }
}
