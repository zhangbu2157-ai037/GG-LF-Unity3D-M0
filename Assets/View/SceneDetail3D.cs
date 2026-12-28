using UnityEngine;

// 峡谷湿地场景细节由程序生成。
// 石砖纹理（石面噪点/裂纹/苔藓/潮湿反光）、岩壁、水面、芦苇蕨类、藤蔓、薄雾。
// 全部装饰无 Collider、不遮挡棋盘格中心、不干扰射线拾取；共享材质/网格控移动端开销。
namespace GeneGearView
{
    // Shared native resources last for one play session. Transform references belong to one board.
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public sealed class SceneDetail3D
    {
        private static Texture2D stoneTex, rockTex, grassTex, fernTex, mistTex, rippleTex;
        private static Material waterMat, rock, grass, fern, vineMat, mossMat, mistMat;
        private static Mesh[] rockMeshes;
        private static Mesh vineMesh;
        private readonly Transform[] mists = new Transform[7];
        private readonly Vector3[] mistOrigins = new Vector3[7];
        private Renderer river;
        private MaterialPropertyBlock current;
        private float lastTime=-1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void BeginSession()
        {
            waterMat=rock=grass=fern=vineMat=mossMat=mistMat=null;
            stoneTex=rockTex=grassTex=fernTex=mistTex=rippleTex=null;
            rockMeshes=null;
            vineMesh=null;
        }

        // ---------- 程序化纹理 ----------
        private static float Noise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3f - 2f * xf), v = yf * yf * (3f - 2f * yf);
            return Mathf.Lerp(
                Mathf.Lerp(Hash(xi, yi, seed), Hash(xi + 1, yi, seed), u),
                Mathf.Lerp(Hash(xi, yi + 1, seed), Hash(xi + 1, yi + 1, seed), u), v);
        }
        private static float Hash(int x, int y, int seed)
        {
            int h = x * 374761393 + y * 668265263 + seed * 974634211;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
        private static float Fbm(float x, float y, int seed)
        {
            float s = 0f, amp = 0.5f;
            for (int i = 0; i < 4; i++) { s += amp * Noise(x, y, seed + i * 17); x *= 2.1f; y *= 2.1f; amp *= 0.5f; }
            return s;
        }

        public static Texture2D StoneTexture()
        {
            if (stoneTex != null) return stoneTex;
            int n = 256;
            stoneTex = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float grain = Fbm(u * 14f, v * 14f, 3);
                    float large = Fbm(u * 4f, v * 4f, 11);
                    // 石面：灰青色，潮湿处更深
                    float wet = Mathf.Clamp01((large - 0.42f) * 2.2f);
                    Color c = Color.Lerp(new Color(0.48f, 0.495f, 0.46f),
                                         new Color(0.29f, 0.34f, 0.33f), wet);
                    c *= 0.65f + grain * 0.5f;
                    // 裂纹：噪声等值线
                    float crack = Mathf.Abs(Fbm(u * 6f, v * 6f, 29) - 0.5f);
                    float fissure = Mathf.Clamp01(1f-crack*70f)*Mathf.Clamp01((grain-.26f)*4);
                    float grit = Hash(x,y,94)-.5f;
                    c *= 1f-.47f*fissure+.16f*grit;
                    // 苔藓：边缘与低洼处更密
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    float moss = Fbm(u * 9f, v * 9f, 47) + (0.16f - edge) * 1.6f;
                    if (moss > 0.72f)
                        c = Color.Lerp(c, new Color(0.08f, 0.22f, 0.07f),
                                       Mathf.Clamp01((moss - 0.72f) * 3.5f));
                    // 边缘暗角（倒角/缝隙感）
                    if (edge < 0.035f) c *= 0.55f + edge / 0.035f * 0.45f;
                    c.a = Mathf.Clamp01(.37f+.44f*grain-.15f*wet-.23f*fissure+.038f*grit);
                    px[y * n + x] = c;
                }
            stoneTex.SetPixels(px); stoneTex.Apply();
            stoneTex.wrapMode = TextureWrapMode.Clamp;
            return stoneTex;
        }

        public static Texture2D RockTexture()
        {
            if (rockTex != null) return rockTex;
            int n = 256;
            rockTex = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float bend = Fbm(u*4f,v*3f,19);
                    float strata = Noise(u * 7f, v * 39f + bend*6f, 7);
                    float grain = Fbm(u * 16f, v * 16f, 13);
                    Color c = Color.Lerp(new Color(0.14f, 0.17f, 0.18f),
                                         new Color(0.38f, 0.4f, 0.37f), strata);
                    float grit = Hash(x,y,41)-.5f;
                    c *= .59f + grain * .69f + grit*.18f;
                    float moss = Fbm(u * 8f, v * 8f, 53);
                    if (moss > 0.60f && v > 0.22f)                        // 苔藓重覆盖
                        c = Color.Lerp(c, new Color(0.07f, 0.20f, 0.06f),
                                       Mathf.Clamp01((moss - 0.60f) * 3f));
                    c.a = Mathf.Clamp01(.18f+.28f*strata+.45f*grain+.07f*grit);
                    px[y * n + x] = c;
                }
            // Fade opposite edges into one another in both height and albedo before building mipmaps.
            for (int axis=0;axis<2;axis++)
                for (int i=0;i<n;i++)
                    for (int k=0;k<24;k++)
                    {
                        int a = axis==0 ? i*n+k : k*n+i;
                        int b = axis==0 ? i*n+n-1-k : (n-1-k)*n+i;
                        Color mid = (px[a]+px[b])*.5f;
                        float weight = Mathf.SmoothStep(1,0,k/24f);
                        px[a] = Color.Lerp(px[a],mid,weight);
                        px[b] = Color.Lerp(px[b],mid,weight);
                    }
            rockTex.SetPixels(px); rockTex.Apply(true,true);
            return rockTex;
        }

        private static Texture2D BladeTexture(bool fern)
        {
            int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var px = new Color[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0, 0, 0, 0);
            var rng = new System.Random(fern ? 20261225 : 20261224);
            int blades = fern ? 13 : 42;
            for (int b = 0; b < blades; b++)
            {
                float bx = 0.5f + (float)(rng.NextDouble() - 0.5) * (fern ? 0.25f : 0.85f);
                float lean = (float)(rng.NextDouble() - 0.5) * (fern ? 1.5f : 0.7f);
                float h = fern ? 0.95f : 0.55f + (float)rng.NextDouble() * 0.45f;
                Color col = Color.Lerp(new Color(0.09f, 0.20f, 0.135f),
                                       new Color(0.34f, 0.49f, 0.225f), (float)rng.NextDouble());
                int steps = 160;
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    float x = bx + lean * t * t * 0.5f;
                    float y = t * h;
                    float w = (fern ? 0.075f * (1f - t * 0.7f) : 0.026f * (1f - t));
                    // 蕨叶羽片：横向锯齿
                    if (fern) w *= 0.55f + 0.45f * Mathf.Sin(t * 40f);
                    int xi = Mathf.RoundToInt(x * n), yi = Mathf.RoundToInt(y * n);
                    int wi = Mathf.Max(1, Mathf.RoundToInt(w * n));
                    for (int dx = -wi; dx <= wi; dx++)
                    {
                        int xx = xi + dx;
                        if (xx < 0 || xx >= n || yi < 0 || yi >= n) continue;
                        float light = .42f + t*.73f + (dx == 0 ? .16f : 0);
                        px[yi * n + xx] = new Color(col.r*light, col.g*light, col.b*light, 1f);
                    }
                }
            }
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        private static Texture2D MistTexture()
        {
            if (mistTex != null) return mistTex;
            int n = 128;
            mistTex = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x / (float)n - 0.5f, dy = y / (float)n - 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                    float a = Mathf.Clamp01(1f - d) * 0.22f;
                    px[y * n + x] = new Color(0.55f, 0.65f, 0.60f, a);
                }
            mistTex.SetPixels(px); mistTex.Apply();
            return mistTex;
        }

        // ---------- 材质 ----------
        public static Material StoneMaterial(bool rock = false)
        {
            var mat = new Material(Resources.Load<Shader>("WetStone"));
            mat.mainTexture = rock ? RockTexture() : StoneTexture();
            mat.SetFloat("_Glossiness",rock ? .28f : .41f);
            mat.SetFloat("_Relief",rock ? 3.5f : 2.7f);
            return mat;
        }

        // Periodic value noise. Store both slopes and height to keep the water pass at two samples.
        static Texture2D Ripples()
        {
            if (rippleTex) return rippleTex;
            const int n = 128;
            var height = new float[n*n];
            for (int y=0;y<n;y++)
                for (int x=0;x<n;x++)
                {
                    float u = x/(float)n, v = y/(float)n;
                    float Field(float a,float b) => Fbm(a*11f,b*11f,113);
                    height[y*n+x] = Mathf.Lerp(
                        Mathf.Lerp(Field(u,v),Field(u-1,v),u),
                        Mathf.Lerp(Field(u,v-1),Field(u-1,v-1),u),v);
                }
            var px = new Color[n*n];
            for (int y=0;y<n;y++)
                for (int x=0;x<n;x++)
                {
                    float dx = height[y*n+(x+1)%n]-height[y*n+(x+n-1)%n];
                    float dy = height[((y+1)%n)*n+x]-height[((y+n-1)%n)*n+x];
                    px[y*n+x] = new Color(.5f-dx*1.45f,.5f-dy*1.45f,height[y*n+x],1);
                }
            rippleTex = new Texture2D(n,n,TextureFormat.RGBA32,true,true);
            rippleTex.SetPixels(px);
            rippleTex.Apply(true,true);
            return rippleTex;
        }
        private static Material PlantMaterial(bool fern)
        {
            if (fern && fernTex == null) fernTex = BladeTexture(true);
            if (!fern && grassTex == null) grassTex = BladeTexture(false);
            // The Windows player strips unused Standard cutout variants. Use a dedicated alpha shader.
            var m = new Material(Shader.Find("Unlit/Transparent"));
            m.mainTexture = fern ? fernTex : grassTex;
            return m;
        }

        private static GameObject Deco(Transform parent, PrimitiveType type, string name,
                                       Vector3 pos, Vector3 scale, Material mat,
                                       Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);          // 装饰不干扰拾取
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }


        // 自定义网格装饰（噪声岩体/曲线藤蔓），无 Collider
        private static GameObject DecoMesh(Transform parent, Mesh mesh, string name,
                                           Vector3 pos, Material mat, Quaternion? rot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.localPosition = pos;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }
        private static Mesh RockMesh(int seed, float amp)
        {
            var b = new MeshBuilder();
            b.Blob(1f, amp, seed, 0, Matrix4x4.identity, 14, 18);
            var mesh = b.Build("rock" + seed);
            mesh.RecalculateTangents();
            return mesh;
        }

        // ---------- 环境搭建 ----------
        // rows/cols 为棋盘尺寸；平台顶面 y=0（地砖顶），水面低于平台。
        public void Build(Transform parent, int rows, int cols)
        {
            var rng = new System.Random(20261224);
            float hw = cols * 0.5f, hd = rows * 0.5f;
            if (!rock) rock = StoneMaterial(true);
            if (!grass) grass = PlantMaterial(false);
            if (!fern) fern = PlantMaterial(true);

            // 平台基座（石砖下方的岩台，与水面形成落差）
            Deco(parent, PrimitiveType.Cube, "PlatformBase",
                 new Vector3(0f, -0.42f, 0f),
                 new Vector3(cols + 0.7f, 0.55f, rows + 0.7f), rock);
            Deco(parent, PrimitiveType.Cube, "PlatformSkirt",
                 new Vector3(0f, -0.78f, 0f),
                 new Vector3(cols + 1.6f, 0.35f, rows + 1.6f), rock);

            if (!waterMat) waterMat = new Material(Resources.Load<Shader>("CanyonWater"));
            waterMat.mainTexture = Ripples();
            waterMat.SetFloat("_Gain",.70f + DisplayBrightness.Read()*.006f);
            river = Deco(parent, PrimitiveType.Plane, "Water",
                 new Vector3(0f, -0.58f, 0f), new Vector3(5.5f, 1f, 5.5f), waterMat).GetComponent<Renderer>();
            current = new MaterialPropertyBlock();
            lastTime=-1f;

            if (rockMeshes==null || !rockMeshes[0]) rockMeshes = new[] { RockMesh(3, 0.34f), RockMesh(17, 0.42f), RockMesh(29, 0.3f), RockMesh(43, 0.48f) };
            // 峡谷岩壁：左右+后方噪声位移岩体（非方块堆叠），前方低矮不遮挡
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 26; i++)
                {
                    float z = -hd - 2f + i * (rows + 5f) / 25f;
                    float x = side * (hw + 2.35f + (float)rng.NextDouble() * 1.8f);
                    float h = 1.2f + (float)rng.NextDouble() * 3.6f;
                    var cliff = DecoMesh(parent, rockMeshes[i % 4], "Cliff",
                         new Vector3(x, h * 0.32f - 0.7f, z), rock,
                         Quaternion.Euler((float)rng.NextDouble() * 14f - 7f,
                                          (float)rng.NextDouble() * 50f,
                                          (float)rng.NextDouble() * 14f - 7f));
                    cliff.transform.localScale = new Vector3(1.1f + (float)rng.NextDouble() * 1.1f, h * 0.62f,
                                                             1.0f + (float)rng.NextDouble() * 0.9f);
                }
            for (int i = 0; i < 30; i++)   // 后壁（远景）
            {
                float x = -hw - 3f + i * (cols + 6f) / 29f;
                float h = 2.2f + (float)rng.NextDouble() * 4.2f;
                var back = DecoMesh(parent, rockMeshes[(i + 1) % 4], "CliffBack",
                     new Vector3(x, h * 0.32f - 0.7f, hd + 2.2f + (float)rng.NextDouble() * 1.6f),
                     rock, Quaternion.Euler(0f, (float)rng.NextDouble() * 50f, 0f));
                back.transform.localScale = new Vector3(1.3f + (float)rng.NextDouble() * 1.2f, h * 0.62f, 1.3f);
            }
            for (int i = 0; i < 12; i++)   // 前方散石（低）
            {
                float x = -hw - 1f + i * (cols + 2f) / 11f;
                var fr = DecoMesh(parent, rockMeshes[i % 4], "FrontRock",
                     new Vector3(x, -0.85f, -hd - 1.5f - (float)rng.NextDouble()), rock,
                     Quaternion.Euler(0f, (float)rng.NextDouble() * 180f, 0f));
                float fs = 0.45f + (float)rng.NextDouble() * 0.5f;
                fr.transform.localScale = new Vector3(fs, fs * 0.62f, fs);
            }

            // 植被：平台四周水边芦苇/蕨类/草丛（交叉面片）
            for (int i = 0; i < 12 * (rows + cols); i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rx = hw + 0.6f + (float)rng.NextDouble() * 1.7f;
                float rz = hd + 0.6f + (float)rng.NextDouble() * 1.7f;
                var pos = new Vector3(Mathf.Cos(ang) * rx, -0.60f, Mathf.Sin(ang) * rz);
                if (Mathf.Abs(pos.z) < hd + .87f && Mathf.Abs(pos.x) < hw + .87f) continue;
                if (pos.z < -hd - 0.4f && Mathf.Abs(pos.x) < hw) pos.y = -0.85f; // 前方压低
                bool isFern = rng.NextDouble() < 0.4;
                float s = isFern ? 1.1f + (float)rng.NextDouble() * 0.8f
                                 : 0.8f + (float)rng.NextDouble() * 0.7f;
                for (int k = 0; k < 2; k++)
                {
                    var q = Deco(parent, PrimitiveType.Quad, isFern ? "Fern" : "Reeds",
                                 pos + Vector3.up * s * 0.5f,
                                 new Vector3(s, s, 1f), isFern ? fern : grass,
                                 Quaternion.Euler(0f, k * 90f + (float)rng.NextDouble() * 40f, 0f));
                    q.GetComponent<Renderer>().receiveShadows = false;
                }
            }

            // 藤蔓：后壁/侧壁垂落 + 平台边缘爬藤
            if (!vineMat)
            {
                vineMat = new Material(Shader.Find("Standard"));
                vineMat.color = new Color(0.07f, 0.18f, 0.06f);
                vineMat.SetFloat("_Glossiness", 0.2f);
            }
            if (!vineMesh)
            {
                var vb = new MeshBuilder();
                vb.Tube(new[] { Vector3.zero, new Vector3(0.14f, -0.4f, 0.05f),
                                new Vector3(-0.1f, -0.75f, -0.04f), new Vector3(0.06f, -1f, 0f) },
                        0.035f, 0.012f, 0, Matrix4x4.identity, 7);
                vineMesh = vb.Build("vine");
            }
            for (int i = 0; i < 56; i++)
            {
                bool back = rng.NextDouble() < 0.55;
                float len = 0.8f + (float)rng.NextDouble() * 2.2f;
                Vector3 pos = back
                    ? new Vector3((float)(rng.NextDouble() * 2 - 1) * (hw + 2f),
                                  2.6f - len * 0.5f, hd + 1.55f)
                    : new Vector3((rng.NextDouble() < 0.5 ? -1 : 1) * (hw + 1.25f),
                                  2.2f - len * 0.5f,
                                  (float)(rng.NextDouble() * 2 - 1) * hd);
                var vine = DecoMesh(parent, vineMesh, "Vine",
                     pos + Vector3.up * len * 0.5f, vineMat,
                     Quaternion.Euler(0f, (float)rng.NextDouble() * 180f, 0f));
                vine.transform.localScale = new Vector3(1f, len, 1f);
                // 藤尖叶簇
                Deco(parent, PrimitiveType.Quad, "VineLeaf",
                     pos + new Vector3(0f, -len * 0.5f, 0f),
                     new Vector3(0.55f, 0.55f, 1f), fern,
                     Quaternion.Euler(0f, (float)rng.NextDouble() * 180f, 0f));
            }
            // 平台边缘苔藓斑（扁球，贴边不进格中心）
            if (!mossMat)
            {
                mossMat = StoneMaterial(true);
                mossMat.color = new Color(.48f,.76f,.34f);
                mossMat.SetFloat("_Glossiness", 0.3f);
            }
            for (int i = 0; i < 46; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                var edge = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                edge /= Mathf.Max(Mathf.Abs(edge.x),Mathf.Abs(edge.y));
                var pos = new Vector3(edge.x*(hw+.2f),-.15f,edge.y*(hd+.2f));
                var moss = DecoMesh(parent,rockMeshes[i%4],"MossPatch",pos,mossMat,
                    Quaternion.Euler(0f,(float)rng.NextDouble()*180f,0f));
                moss.transform.localScale = new Vector3(.16f+(float)rng.NextDouble()*.24f,
                    .035f,.09f+(float)rng.NextDouble()*.15f);
            }

            // 薄雾：后方水面与峡谷深处水平雾片，缓慢漂移
            if (!mistMat)
            {
                mistMat = new Material(Shader.Find("Unlit/Transparent"));
                mistMat.mainTexture = MistTexture();
                mistMat.renderQueue = 3100;
            }
            for (int i = 0; i < mists.Length; i++)
            {
                var pos = new Vector3((float)(rng.NextDouble() * 2 - 1) * (hw + 1f),
                                      0.25f + (float)rng.NextDouble() * 0.9f,
                                      hd * 0.4f + (float)rng.NextDouble() * (hd + 1.5f));
                var q = Deco(parent, PrimitiveType.Quad, "Mist", pos,
                             new Vector3(4.5f, 1.4f, 1f), mistMat,
                             Quaternion.Euler(-72f, 0f, 0f));
                q.GetComponent<Renderer>().receiveShadows = false;
                mists[i]=q.transform;
                mistOrigins[i]=pos;
            }
        }

        // 水面涟漪滚动 + 薄雾漂移（Refresh 每帧调用）
        public static void IlluminateWater(float gain) { if (waterMat) waterMat.SetFloat("_Gain",gain); }

        public void Animate(float time)
        {
            if (lastTime==time) return;
            lastTime=time;
            current.SetFloat("_Flow",time);
            river.SetPropertyBlock(current);
            for (int i = 0; i < mists.Length; i++)
            {
                var t = mists[i];
                if (t == null) continue;
                var p = mistOrigins[i];
                p.x += .38f*(Mathf.Sin(time * .22f + i*1.7f) - Mathf.Sin(i*1.7f));
                t.localPosition = p;
            }
        }
    }
}
