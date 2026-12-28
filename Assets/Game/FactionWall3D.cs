using System.Collections.Generic;
using UnityEngine;
using GeneGearSim;
using GeneGearView;

// 阵营选择石墙（界面 X）：峡谷左侧一面石墙，1 行 4 列刻四种协议 LOGO。
// 与战斗场景 Y 同处一个场景，仅相机视角不同；墙体独立于棋盘根，
// 不随棋盘扩张/重开销毁。LOGO 程序化刻痕纹理（共生圆/方舟方/观测三角/混沌组合），
// 珐琅徽章随鼠标靠近逐渐变亮，未解锁时保持灰色。
public sealed class FactionWall3D : MonoBehaviour
{
    public static readonly string[] FactionOrder = { "plant", "human", "third", "chaos" };

    // 墙面朝 +X（朝向棋盘/相机），位于左峡谷外侧，避开 11x11 扩张后的岩壁
    public const float WallX = -10.5f;
    private const float FaceX = WallX + 0.32f;      // 墙面（刻痕所在平面）
    private const float LogoY = 2.35f;
    private const float LogoSize = 1.55f;
    private const float LogoSpacing = 2.25f;
    private const float GlowRadius = 2.7f;          // 鼠标靠近变亮的作用半径（世界单位）
    private const float PickRadius = 1.0f;          // 点击命中半径

    private sealed class Logo
    {
        public string FactionId;
        public bool Unlocked;
        public Vector3 Center;
        public Material Mat;
        public Transform Glyph;
        public TextMesh NameText;
        public Color FactionColor;
        public float Glow;        // 当前亮度 0..1（平滑逼近目标，渐变）
    }

    private readonly List<Logo> logos = new List<Logo>();
    float wallTime;
    private static readonly Color GrayColor = new Color(0.48f, 0.50f, 0.49f);

    public string HoveredFaction { get; private set; }
    public bool HoveredUnlocked { get; private set; }
    public float Residue { get; private set; }

    public void SetResidue(float amount)
    {
        Residue=Mathf.Clamp01(amount);
        foreach (var logo in logos) logo.Mat.SetFloat("_Blight",Residue);
    }

    // 选择界面相机位姿：正对石墙，按宽高比保证 1 行 4 列完整入画（移动端竖屏自动拉远）
    public static void SelectCameraPose(Camera cam, out Vector3 pos, out Quaternion rot)
    {
        float tanHalf = Mathf.Tan(42f * 0.5f * Mathf.Deg2Rad);
        float aspect = cam != null && cam.aspect > 0.1f ? cam.aspect : 1.78f;
        float dist = Mathf.Max(2.75f / tanHalf, 4.85f / (tanHalf * aspect));
        pos = new Vector3(FaceX + dist, LogoY + 0.15f, 0f);
        rot = Quaternion.LookRotation(new Vector3(WallX, LogoY, 0f) - pos);
    }

    public void SetMixedUnlocked(bool unlocked)
    {
        foreach (var logo in logos)
        {
            if (logo.FactionId != "chaos" || logo.Unlocked == unlocked) continue;
            logo.Unlocked = unlocked;
            logo.NameText.text = GameData.Faction("chaos").Name + (unlocked ? "" : "\n未解锁");
        }
    }

    public void Build(System.Func<string, bool> isUnlocked)
    {
        // 石墙主体：岩纹石板 + 深色内嵌面 + 上下横梁
        var rock = SceneDetail3D.StoneMaterial(true);
        rock.mainTextureScale = new Vector2(3f,1.5f);
        rock.color = new Color(0.85f, 0.90f, 0.85f);
        rock.SetFloat("_Glossiness", 0.35f);
        Slab("FactionWall", new Vector3(WallX, 1.95f, 0f),
             new Vector3(0.6f, 5.4f, 11.4f), rock);
        var inset = SceneDetail3D.StoneMaterial(true);
        inset.mainTextureScale = new Vector2(4f,1.25f);
        inset.color = new Color(.68f,.78f,.8f);
        inset.SetFloat("_Glossiness", .23f);
        Slab("FactionWallInset", new Vector3(FaceX - 0.03f, LogoY, 0f),
             new Vector3(0.06f, 3.1f, 10.2f), inset);
        var bronze = new Material(Shader.Find("Standard"));
        bronze.mainTexture = SceneDetail3D.RockTexture();
        bronze.mainTextureScale = new Vector2(6,1);
        bronze.color = new Color(1.9f,1.4f,.8f);
        bronze.SetFloat("_Metallic",.54f);
        bronze.SetFloat("_Glossiness",.48f);
        for (int side=-1;side<=1;side+=2)
            Slab("Inlay",new Vector3(FaceX,LogoY+side*1.55f,0),new Vector3(.06f,.046f,10.2f),bronze);
        Slab("FactionWallLintel", new Vector3(WallX + 0.1f, 4.85f, 0f),
             new Vector3(0.95f, 0.5f, 11.9f), rock);
        // 石墙前暖色聚光：照亮 LOGO 区，与峡谷冷绿形成对比
        var spotGo = new GameObject("FactionWallSpot");
        spotGo.transform.SetParent(transform);
        spotGo.transform.position = new Vector3(FaceX + 6.5f, 5.2f, 0f);
        spotGo.transform.LookAt(new Vector3(FaceX, LogoY, 0f));
        var spot = spotGo.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(1f, 0.86f, 0.66f);
        spot.intensity = 2.55f * (.70f + DisplayBrightness.Read() * .006f);
        spot.range = 18f;
        spot.spotAngle = 62f;
        spot.shadows = LightShadows.None;
        Slab("FactionWallBase", new Vector3(WallX + 0.15f, -0.85f, 0f),
             new Vector3(1.1f, 0.6f, 11.9f), rock);

        for (int i = 0; i < FactionOrder.Length; i++)
        {
            string id = FactionOrder[i];
            var def = GameData.Faction(id);
            bool unlocked = isUnlocked != null && isUnlocked(id);
            // 选择相机在墙 +X 侧朝 -X 看，屏幕右方是 +Z（2026-12-25 实机截图实证：
            // z 取负时共生出现在最右且文字镜像），故 z 随 i 递增：
            // 画面左->右为共生/方舟/观测/混沌（与 FactionOrder 一致）
            float z = (i - (FactionOrder.Length - 1) * 0.5f) * LogoSpacing;
            var center = new Vector3(FaceX + 0.02f, LogoY, z);

            var mat = new Material(Resources.Load<Shader>("Insignia"));
            mat.SetFloat("_Patina",i*1.62f);
            mat.mainTexture = GlyphTexture(def != null ? def.Symbol : id);
            mat.color = GrayColor;
            mat.renderQueue = 3200;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "FactionLogo_" + id;
            quad.transform.SetParent(transform);
            quad.transform.position = center;
            quad.transform.rotation = Quaternion.Euler(0f, -90f, 0f); // 正面朝 +X，与名称同向
            quad.transform.localScale = new Vector3(LogoSize, LogoSize, 1f);
            Destroy(quad.GetComponent<Collider>());
            var r = quad.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            var nameGo = new GameObject("FactionName_" + id);
            nameGo.transform.SetParent(transform);
            nameGo.transform.position = new Vector3(FaceX + 0.04f, LogoY - 1.12f, z);
            nameGo.transform.rotation = Quaternion.Euler(0f, -90f, 0f); // 本地 +X 朝屏幕右方 +Z，防镜像
            var tm = nameGo.AddComponent<TextMesh>();
            tm.text = (def != null ? def.Name : id) + (unlocked ? "" : "\n未解锁");
            tm.fontSize = 48;
            tm.characterSize = 0.052f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = GrayColor;
            var tr = nameGo.GetComponent<Renderer>();
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;

            logos.Add(new Logo
            {
                FactionId = id,
                Unlocked = unlocked,
                Center = center,
                Mat = mat,
                Glyph = quad.transform,
                NameText = tm,
                FactionColor = ParseHex(def != null ? def.Color : "#FFFFFF"),
                Glow = 0f,
            });
        }
    }

    private void Slab(string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(transform);
        go.transform.position = pos;
        go.transform.localScale = scale;
        Destroy(go.GetComponent<Collider>()); // 不干扰战场射线拾取
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = true;
    }

    // 每帧更新：鼠标射线与墙面交点到各 LOGO 的距离决定目标亮度，平滑渐变。
    // 未解锁 LOGO 目标亮度恒为 0（靠近不变色）。
    public void UpdateGlow(Camera cam, Vector2 screenPos, float dt)
    {
        wallTime += dt;
        Vector3? hit = WallPoint(cam, screenPos);
        HoveredFaction = null;
        HoveredUnlocked = false;
        float nearest = float.MaxValue;
        foreach (var logo in logos)
        {
            float target = 0f;
            if (hit.HasValue)
            {
                float d = Vector3.Distance(hit.Value, logo.Center);
                if (d < nearest && d <= PickRadius)
                {
                    nearest = d;
                    HoveredFaction = logo.FactionId;
                    HoveredUnlocked = logo.Unlocked;
                }
                if (logo.Unlocked)
                {
                    float t = Mathf.Clamp01(1f - d / GlowRadius);
                    target = t * t * (3f - 2f * t); // smoothstep，越近越亮
                }
            }
            logo.Glow = Mathf.MoveTowards(logo.Glow, target, dt * 2.2f);
            float glow = logo.Unlocked ? logo.Glow : 0f;
            var rest = logo.Unlocked ? Color.Lerp(GrayColor,logo.FactionColor,.52f) : GrayColor;
            logo.Mat.color = Color.Lerp(rest,logo.FactionColor,glow);
            logo.Mat.SetFloat("_Focus",glow);
            logo.NameText.color = Color.Lerp(rest,Color.white,glow);
            // Keep the hit centre and title fixed while the emblem responds to focus.
            float zoom = 1f, roll = 0f, rise = 0f;
            switch (logo.FactionId)
            {
                case "plant":
                    zoom += glow*(.06f+.035f*Mathf.Sin(3f*wallTime));
                    break;
                case "human":
                    float lockIn = Mathf.SmoothStep(0,1,glow);
                    zoom += lockIn*.065f;
                    rise = .05f*lockIn;
                    break;
                case "third":
                    rise = glow*(.07f+.05f*Mathf.Sin(2f*wallTime));
                    roll = glow*4f*Mathf.Sin(wallTime);
                    break;
                case "chaos":
                    roll = glow*7f*Mathf.Sin(wallTime*2.1f);
                    zoom += glow*(.05f+.035f*Mathf.Cos(wallTime*4.2f));
                    break;
            }
            logo.Glyph.SetPositionAndRotation(logo.Center+Vector3.up*rise,Quaternion.Euler(0,-90,roll));
            logo.Glyph.localScale = new Vector3(LogoSize*zoom,LogoSize*zoom,1f);
        }
    }

    // 点击命中：返回 LOGO 阵营 id（未解锁也返回，由调用方提示）；未命中返回 null
    public string Pick(Camera cam, Vector2 screenPos, out bool unlocked)
    {
        unlocked = false;
        Vector3? hit = WallPoint(cam, screenPos);
        if (!hit.HasValue) return null;
        string best = null;
        float nearest = float.MaxValue;
        foreach (var logo in logos)
        {
            float d = Vector3.Distance(hit.Value, logo.Center);
            if (d < nearest && d <= PickRadius)
            {
                nearest = d;
                best = logo.FactionId;
                unlocked = logo.Unlocked;
            }
        }
        return best;
    }

    private static Vector3? WallPoint(Camera cam, Vector2 screenPos)
    {
        if (cam == null) return null;
        Ray ray = cam.ScreenPointToRay(screenPos);
        if (Mathf.Abs(ray.direction.x) < 1e-5f) return null;
        float t = (FaceX - ray.origin.x) / ray.direction.x;
        if (t < 0f) return null;
        return ray.origin + ray.direction * t;
    }

    private static Color ParseHex(string hex)
    {
        if (string.IsNullOrEmpty(hex) || hex.Length < 7) return Color.white;
        int r = System.Convert.ToInt32(hex.Substring(1, 2), 16);
        int g = System.Convert.ToInt32(hex.Substring(3, 2), 16);
        int b = System.Convert.ToInt32(hex.Substring(5, 2), 16);
        return new Color(r / 255f, g / 255f, b / 255f);
    }

    // ---------- 程序化刻痕纹理：线段距离场 ----------
    private struct Seg { public Vector2 A, B; public Seg(Vector2 a, Vector2 b) { A = a; B = b; } }

    private static void AddRing(List<Seg> segs, Vector2 c, float radius, int n)
    {
        for (int i = 0; i < n; i++)
        {
            float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
            segs.Add(new Seg(c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius,
                             c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius));
        }
    }

    private static void AddPoly(List<Seg> segs, Vector2 c, float radius, int sides, float rotDeg)
    {
        for (int i = 0; i < sides; i++)
        {
            float a0 = (rotDeg + i * 360f / sides) * Mathf.Deg2Rad;
            float a1 = (rotDeg + (i + 1) * 360f / sides) * Mathf.Deg2Rad;
            segs.Add(new Seg(c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius,
                             c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius));
        }
    }

    private static Texture2D GlyphTexture(string symbol)
    {
        var segs = new List<Seg>();
        var o = Vector2.zero;
        switch (symbol)
        {
            case "circle": // 共生：圆环 + 内环 + 中心点
                AddRing(segs, o, 0.74f, 48);
                AddRing(segs, o, 0.34f, 32);
                AddRing(segs, o, 0.07f, 12);
                break;
            case "square": // 方舟：外方 + 内方（45° 菱形）
                AddPoly(segs, o, 0.78f, 4, 45f);
                AddPoly(segs, o, 0.42f, 4, 0f);
                AddRing(segs, o, 0.07f, 12);
                break;
            case "triangle": // 观测：三角 + 内倒三角 + 中心点
                AddPoly(segs, o, 0.82f, 3, 90f);
                AddPoly(segs, o, 0.40f, 3, -90f);
                AddRing(segs, o, 0.07f, 12);
                break;
            default: // 混沌：圆/方/三角三形交叠
                AddRing(segs, new Vector2(-0.22f, 0.20f), 0.46f, 36);
                AddPoly(segs, new Vector2(0.26f, 0.18f), 0.50f, 4, 45f);
                AddPoly(segs, new Vector2(0f, -0.30f), 0.52f, 3, 90f);
                break;
        }
        // Lock state is indicated by desaturation and the caption below the emblem.

        int n = 256;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true);
        var px = new Color[n * n];
        var grains = new System.Random(781);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x / (float)(n - 1) * 2f - 1f,
                                    y / (float)(n - 1) * 2f - 1f);
                float d = float.MaxValue;
                foreach (var s in segs)
                {
                    Vector2 ab = s.B - s.A;
                    float t = Mathf.Clamp01(Vector2.Dot(p - s.A, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                    float dd = (p - s.A - ab*t).sqrMagnitude;
                    if (dd < d) d = dd;
                }
                // Distance in red, fine scratches and a brushed grain in green/blue.
                float brushed = Mathf.PerlinNoise(x*.043f,y*.71f);
                px[y * n + x] = new Color(Mathf.Clamp01(Mathf.Sqrt(d)*5f),
                    (float)grains.NextDouble(),brushed,1);
            }
        tex.SetPixels(px);
        tex.Apply(true,true);
        tex.wrapMode = TextureWrapMode.Clamp;
        return tex;
    }
}
