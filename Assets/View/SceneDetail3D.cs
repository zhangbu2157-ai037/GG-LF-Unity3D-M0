using UnityEngine;
using UnityEngine.Rendering;

namespace GeneGearView
{
    // Shared Blender geometry, one set of scene transforms and a separate water clock per board.
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public sealed class SceneDetail3D
    {
        static Material waterMat, cliffMat, garden, mistMat;
        static Texture2D stoneTex, rockTex;
        readonly Transform[] mists = new Transform[7];
        readonly Vector3[] mistOrigins = new Vector3[7];
        MaterialPropertyBlock current;
        Renderer river;
        ReflectionProbe environment;
        Renderer[] fronds;
        int detail = -1;
        Vector3 reflectionSize;
        bool needsReflection;
        float lastTime = -1;
        const int BankLayer = 2; // Ignore Raycast. Only the fixed scenery is reflected.

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void BeginSession()
        {
            waterMat=cliffMat=garden=mistMat=null;
            stoneTex=rockTex=null;
        }

        public static Texture2D StoneTexture()
        {
            if (!stoneTex) stoneTex=Resources.Load<Texture2D>("Art/Limestone");
            return stoneTex;
        }

        public static Texture2D RockTexture()
        {
            if (!rockTex) rockTex=Resources.Load<Texture2D>("Art/Basalt");
            return rockTex;
        }

        public static Material StoneMaterial(bool rock = false)
        {
            var mat = new Material(Resources.Load<Shader>("WetStone")) { enableInstancing=true };
            mat.mainTexture = rock ? RockTexture() : StoneTexture();
            mat.SetFloat("_Glossiness",rock ? .274f : .365f);
            mat.SetFloat("_Relief",rock ? 2.83f : 2.12f);
            mat.SetFloat("_Bank",rock ? 1 : 0);
            return mat;
        }

        public static Material Garden()
        {
            if (!garden)
            {
                garden = new Material(Resources.Load<Shader>("UnitPalette")) { enableInstancing=true };
                garden.SetFloat("_Landscape",1);
            }
            return garden;
        }

        static Transform Place(Transform parent,string key,string name,Vector3 pos,Vector3 scale,
                               Material mat,Quaternion rot,bool casts=true)
        {
            var obj = new GameObject(name) { layer=BankLayer };
            var t = obj.transform;
            t.SetParent(parent,false);
            t.localPosition = pos;
            t.localScale = scale;
            t.localRotation = rot;
            obj.AddComponent<MeshFilter>().sharedMesh = BlenderLibrary.Prop(key);
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
            // Don't sample the reflection probe while rendering its own contents.
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return t;
        }

        static Renderer Sheet(Transform parent,PrimitiveType type,string name,Vector3 pos,Vector3 scale,Material mat)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition = pos;
            obj.transform.localScale = scale;
            var hit = obj.GetComponent<Collider>();
            hit.enabled=false;
            Object.Destroy(hit);
            var renderer = obj.GetComponent<Renderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        public void Build(Transform parent,int rows,int cols)
        {
            float hw=cols*.5f, hd=rows*.5f;
            current = new MaterialPropertyBlock();
            var random = new System.Random(20261224);
            float Range(float lo, float hi) => Mathf.Lerp(lo,hi,(float)random.NextDouble());
            Quaternion Yaw() => Quaternion.Euler(0,Range(0,360),0);
            if (!cliffMat) cliffMat=StoneMaterial(true);
            var leaves=Garden();
            Place(parent,"base","PlatformBase",new Vector3(0,-.42f,0),
                  new Vector3(cols+.7f,.55f,rows+.7f),cliffMat,Quaternion.identity);
            Place(parent,"base","PlatformSkirt",new Vector3(0,-.78f,0),
                  new Vector3(cols+1.6f,.35f,rows+1.6f),cliffMat,Quaternion.identity);

            if (!waterMat)
            {
                waterMat = new Material(Resources.Load<Shader>("CanyonWater"));
                waterMat.mainTexture = Resources.Load<Texture2D>("Art/Flow");
            }
            IlluminateWater(.70f+DisplayBrightness.Read()*.006f);
            river=Sheet(parent,PrimitiveType.Plane,"Water",new Vector3(0,-.58f,0),new Vector3(5.5f,1,5.5f),waterMat);
            lastTime=-1;

            // Interlocking fault blocks. Keep the near bank low for the camera and pointer.
            for (int side=-1; side<=1; side+=2)
                for (int i=0; i<14; ++i)
                {
                    float z=-hd-2.4f+i*(rows+5f)/13;
                    float h=Range(1.65f,4.9f);
                    Place(parent,"cliff_"+i%4,"Cliff",new Vector3(side*(hw+Range(2.87f,3.97f)),h*.35f-.71f,z),
                          new Vector3(Range(1.21f,1.77f),h*.62f,Range(1.18f,1.73f)),cliffMat,Yaw());
                }
            for (int i=0; i<17; ++i)
            {
                float x=-hw-3f+i*(cols+6f)/16, h=Range(2.34f,4.95f);
                Place(parent,"cliff_"+((i+1)%4),"CliffBack",new Vector3(x,h*.34f-.7f,hd+Range(2.61f,3.86f)),
                      new Vector3(Range(1.18f,1.76f),h*.62f,1.38f),cliffMat,Quaternion.Euler(0,Range(-27,27),0));
            }
            for (int i=0; i<10; ++i)
            {
                float x=-hw-1f+i*(cols+2f)/9, s=Range(.42f,.82f);
                Place(parent,"cliff_"+i%4,"FrontRock", new Vector3(x,-.82f,-hd-Range(1.71f,2.74f)),
                      new Vector3(s,s*.68f,s),cliffMat,Yaw(),false);
            }
            fronds=new Renderer[6*(rows+cols)];
            for (int i=0; i<fronds.Length; ++i)
            {
                float a=Range(0,2*Mathf.PI);
                var dir = new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                dir /= Mathf.Max(Mathf.Abs(dir.x),Mathf.Abs(dir.y));
                var pos = new Vector3(dir.x*(hw+Range(.96f,2.08f)),-.59f,dir.y*(hd+Range(.96f,2.08f)));
                bool flower=i%9==0, fern=i%3!=1;
                float s=Range(.86f,1.54f);
                if (flower) pos.y=-.543f;
                else if (pos.z < -hd) s*=.62f;
                fronds[i]=Place(parent,flower ? "lotus" : fern ? "fern" : "reeds",
                    flower ? "Lotus" : fern ? "Fern" : "Reeds",pos,Vector3.one*s,leaves,Yaw(),false)
                    .GetComponent<Renderer>();
            }
            for (int i=0; i<33; ++i)
            {
                float length=Range(.77f,2.62f);
                Vector3 start = i%3!=0 ? new Vector3(Range(-hw-1,hw+1),2.55f,hd+1.52f) :
                    new Vector3((i%2==0 ? -1 : 1)*(hw+1.65f),2.21f,Range(-hd,hd));
                var turn = Quaternion.Euler(0,Range(-68,68),0);
                Place(parent,"vine","Vine",start,new Vector3(1.45f,length,1.45f),leaves,turn,false);
                Place(parent,"trail","VineLeaf",start+Vector3.down*length,Vector3.one,leaves,turn,false);
            }
            for (int i=0; i<26; ++i)
            {
                float a=Range(0,2*Mathf.PI);
                var dir = new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                dir /= Mathf.Max(Mathf.Abs(dir.x),Mathf.Abs(dir.y));
                var pos = new Vector3(dir.x*(hw+.165f),-.135f,dir.y*(hd+.165f));
                Place(parent,"moss","MossPatch",pos,new Vector3(Range(.147f,.272f),.156f,.13f),leaves,Yaw(),false);
            }
            if (!mistMat)
            {
                mistMat = new Material(Shader.Find("Unlit/Transparent"));
                mistMat.mainTexture=Resources.Load<Texture2D>("Art/Breath");
                mistMat.renderQueue=3100;
            }
            for (int i=0; i<mists.Length; ++i)
            {
                var pos = new Vector3(Range(-hw-1,hw+1),Range(.08f,.82f),hd+Range(.58f,1.75f));
                var q=Sheet(parent,PrimitiveType.Quad,"Mist",pos,new Vector3(4.5f,1.4f,1),mistMat);
                q.transform.localRotation=Quaternion.Euler(-52f,0,0);
                q.receiveShadows=false;
                mists[i]=q.transform;
                mistOrigins[i]=pos;
            }
            Fit(rows,cols);
        }

        // Also runs when changing quality while paused or on the protocol screen.
        public void RefreshQuality()
        {
            if (!river) return;
            if (detail!=PresentationOptions.Tier)
            {
                detail=PresentationOptions.Tier;
                foreach (var renderer in fronds)
                    renderer.shadowCastingMode=detail==2 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (environment) environment.enabled=detail>0;
                needsReflection=detail>0;
                if (detail>0)
                {
                    Shader.SetGlobalTexture("_GGCanopy",Resources.Load<Texture2D>("Art/Canopy"));
                    QualitySettings.realtimeReflectionProbes=true;
                }
            }
            if (!needsReflection || detail==0 || !river.gameObject.activeInHierarchy || !Application.isPlaying ||
                SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            if (!environment)
            {
                environment = new GameObject("Bank reflection").AddComponent<ReflectionProbe>();
                environment.transform.SetParent(river.transform.parent,false);
                environment.mode=ReflectionProbeMode.Realtime;
                environment.refreshMode=ReflectionProbeRefreshMode.ViaScripting;
                environment.timeSlicingMode=ReflectionProbeTimeSlicingMode.IndividualFaces;
                environment.cullingMask=1<<BankLayer;
                environment.clearFlags=ReflectionProbeClearFlags.SolidColor;
                environment.backgroundColor=new Color(.52f,.704f,.827f);
                environment.boxProjection=true;
                environment.hdr=false;
                environment.renderDynamicObjects=true;
                environment.intensity=.69f;
            }
            environment.resolution=detail==2 ? 256 : 128;
            environment.size=reflectionSize;
            environment.RenderProbe();
            needsReflection=false;
        }

        // Update only when the banks reach their final position. IndividualFaces spreads
        // the six faces over frames. Dynamic units, mist, UI and water are excluded.
        public void Fit(int rows,int cols)
        {
            current.SetVector("_Shore",new Vector4(cols*.5f+.344f,rows*.5f+.344f,0,0));
            river.SetPropertyBlock(current);
            reflectionSize=new Vector3(cols+4f,8,rows+4f);
            needsReflection=PresentationOptions.Tier>0;
            RefreshQuality();
        }

        public static void IlluminateWater(float gain)
        {
            if (waterMat) waterMat.SetFloat("_Gain",gain);
        }

        public void Animate(float time)
        {
            if (detail!=PresentationOptions.Tier || needsReflection) RefreshQuality();
            if (lastTime==time) return;
            lastTime=time;
            current.SetFloat("_Flow",time);
            river.SetPropertyBlock(current);
            for (int i=0;i<mists.Length;i++)
            {
                if (!mists[i]) continue;
                var p = mistOrigins[i];
                p.x+=.38f*(Mathf.Sin(time*.22f+i*1.7f)-Mathf.Sin(i*1.7f));
                mists[i].localPosition=p;
            }
        }
    }
}
