using System.Collections.Generic;
using UnityEngine;

// 默认读取 Blender 模型库。旧配方提供骨架导出参考和缺少资源时的兼容路径。
// 共享网格和材质，每个实例仍有独立动画骨骼（见 docs/MODELING-PIPELINE.md）。
namespace GeneGearView
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class ModelFactory3D
    {
        private const int Main = 0, Deep = 1, Glow = 2, Light = 3, Dark = 4;
        private static readonly Dictionary<string, RigDefinition> rigCache = new Dictionary<string, RigDefinition>();
        private static readonly Dictionary<string, Material[]> matCache = new Dictionary<string, Material[]>();
        public static int LastTriCount;
        private static Shader palette;
        private static Material crowdFinish;
        internal static Material CrowdFinish(Material fallback)
        {
            if (crowdFinish) return crowdFinish;
            var shader=Resources.Load<Shader>("CrowdSurface");
            return crowdFinish=shader && shader.isSupported ? new Material(shader) : fallback;
        }
        private static bool paletteChecked;

        public static Color FactionColor(string faction)
        {
            switch (faction)
            {
                case "plant": return new Color(0.37f, 0.82f, 0.48f);
                case "human": return new Color(0.38f, 0.66f, 1f);
                case "third": return new Color(0.71f, 0.55f, 1f);
                case "chaos": return new Color(0.95f, 0.76f, 0.31f);
                default: return new Color(0.88f, 0.35f, 0.31f);
            }
        }

        private static Material[] Materials(string faction)
        {
            Material[] mats;
            if (matCache.TryGetValue(faction, out mats) && mats[0] != null) return mats;
            var main = FactionColor(faction);
            bool metal = faction == "human" || faction == "chaos";
            if (!paletteChecked)
            {
                palette = Resources.Load<Shader>("UnitPalette");
                paletteChecked = true;
            }
            if (palette && palette.isSupported)
            {
                var unified = new Material(palette) { color = main };
                unified.SetFloat("_Metal",metal ? 1f : 0f);
                return matCache[faction] = new[] { unified };
            }
            // Preserve the separate Standard materials on platforms without the palette shader.
            mats = new Material[5];
            mats[Main] = Pbr(main * 0.85f, metal ? 0.75f : 0.05f, metal ? 0.55f : 0.3f);
            mats[Deep] = Pbr(main * 0.32f, metal ? 0.6f : 0.0f, 0.35f);
            var glow = Pbr(main * .48f, 0f, 0.65f);
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", main * .92f);
            mats[Glow] = glow;
            mats[Light] = Pbr(Color.Lerp(main, Color.white, 0.55f), metal ? 0.5f : 0.1f, 0.5f);
            mats[Dark] = Pbr(new Color(0.08f, 0.09f, 0.10f), metal ? 0.7f : 0.2f, 0.4f);
            matCache[faction] = mats;
            return mats;
        }
        private static Material Pbr(Color c, float metallic, float gloss)
        {
            var m = new Material(Shader.Find("Standard"));
            m.color = c; m.SetFloat("_Metallic", metallic); m.SetFloat("_Glossiness", gloss);
            return m;
        }

        public static GameObject Build(string faction, bool isEnemy)
        {
            return Build(isEnemy ? "crawler" : "sprout", faction, isEnemy);
        }

        public static GameObject Build(string defId, string faction, bool isEnemy)
        {
            return BuildRig(defId, faction, isEnemy).gameObject;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCaches()
        {
            LastTriCount=0;
            rigCache.Clear();
            matCache.Clear();
            paletteChecked = false;
            crowdFinish = null;
            palette = null;
        }

        public static void PrepareOpening()
        {
            foreach (var key in new[]{"sym_amp","sprout","ark_oil","ark_infantry",
                "space_accumulator","observer","protocol_tower","crawler"})
            {
                var faction=GeneGearSim.GameData.Card(key)?.Faction ?? "enemy";
                Definition(key,0,Materials(faction).Length==1);
            }
            // Binding and the first pose also have a one-off cost on the Windows Mono player.
            var sample=BuildRig("sprout","plant",false);
            sample.gameObject.SetActive(false);
            sample.Sample(RigPose.Rest(0));
            Object.Destroy(sample.gameObject);
        }

        public static ModelRig3D BuildRig(string defId, string faction, bool isEnemy, int heads = 2, GeneGearSim.Canonical.Strain variant = 0)
        {
            if (string.IsNullOrEmpty(defId)) defId = isEnemy ? "crawler" : "sprout";
            var mats = Materials(faction);
            heads = defId == "multi_shooter" ? Mathf.Clamp(heads,2,7) : 0;
            var definition = Definition(defId, heads, mats.Length == 1,variant);
            LastTriCount = definition.Triangles;
            var root = new GameObject((isEnemy ? "Enemy3D_" : "Unit3D_") + defId);
            var rig = root.AddComponent<ModelRig3D>();
            rig.Initialize(definition, mats, isEnemy ? "enemy" : faction, heads);
            return rig;
        }

        // Surviving branches share their skeleton between the two forms and every head count.
        internal static RigDefinition Definition(string id, int heads, bool palette,GeneGearSim.Canonical.Strain variant=0,
            bool reduced=false,bool dualLock=false)
        {
            string key = heads == 0 ? id : id + "_" + heads;
            if (dualLock) key+="_dual";
            if (variant!=0) key+="_v"+(int)variant;
            if (reduced) key+="_lod";
            if (!palette) key+="_pbr";
            if (!rigCache.TryGetValue(key, out var definition) || definition.Mesh == null)
            {
                if (palette && BlenderLibrary.TryRig(id,heads,dualLock,variant,reduced,out definition))
                    return rigCache[key] = definition;
                var builder = CreateBuilder(id);
                builder.Mesh.Reduced=reduced;
                if (!FrontierModel(id,builder)) Recipe(id, builder, heads, dualLock);
                if (variant!=0) Crest(builder,variant);
                definition = builder.Build(id);
                if (palette) MergePalette(definition.Mesh);
                rigCache[key] = definition;
            }
            return definition;
        }

        private static void MergePalette(Mesh mesh)
        {
            var masks = new Color32[mesh.vertexCount];
            var indices = new List<int>();
            var part = new List<int>();
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                mesh.GetTriangles(part,i);
                var mask = new Color32((byte)(i==Main ? 255 : 0),(byte)(i==Deep ? 255 : 0),
                                       (byte)(i==Glow ? 255 : 0),(byte)(i==Light ? 255 : 0));
                foreach (int vertex in part) masks[vertex] = mask;
                indices.AddRange(part);
            }
            mesh.colors32 = masks;
            mesh.subMeshCount = 1;
            mesh.SetTriangles(indices,0,false);
        }

        private static RigBuilder CreateBuilder(string id)
        {
            switch (id)
            {
                case "fission": case "parasite": case "commander": case "capacitor":
                case "crawler": case "biter": case "gearhost": case "blightlord":
                case "wallbreaker": case "acid_spitter": case "mod_forger": case "spore_reclaimer":
                    return new RigBuilder(JointMotion.Thorax, id == "crawler" ? .3f : .48f);
                case "ark_infantry": case "ark_sniper": case "ark_rad": case "ark_shieldman": case "arc_scatterer":
                    return new RigBuilder(JointMotion.Hull, .44f);
                case "sym_amp": case "sym_converter": case "sym_core": case "sym_rooter":
                case "sprout": case "devourer": case "wood_wall": case "weaver": case "multi_shooter":
                case "gene_lab": case "silencer":
                    return new RigBuilder(JointMotion.Stem, .16f);
                case "silicon_foundry": case "ark_oil": case "ark_wall": case "ark_amp": case "ark_guard": case "phase_anchor":
                    return new RigBuilder(JointMotion.Hull, .32f);
                default:
                    return new RigBuilder(JointMotion.Float, .78f);
            }
        }

        // 保留旧的手动姿态预览入口。战场使用连续的 RigPose。
        public static void ApplyPose(GameObject model, Pose pose, float time)
        {
            if (!model.TryGetComponent<ModelRig3D>(out var rig)) return;
            var p = RigPose.Rest(time);
            if (pose == Pose.Attack) p.AttackAge = .085f;
            if (pose == Pose.Wounded) { p.HitAge = .055f; p.Injury = 1f; }
            rig.Sample(p, pose == Pose.Attack && rig.HeadCount > 0 ? 0 : -1);
        }

        // ---------- 通用曲面部件 ----------
        private static Vector2[] Prof(params float[] ry)
        {
            var p = new Vector2[ry.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(ry[i * 2], ry[i * 2 + 1]);
            return p;
        }
        private static void Roots(MeshBuilder b, int n, float len, float r, int mat = Deep)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f + 0.4f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                b.Tube(new[] { dir * 0.08f + Vector3.up * 0.22f, dir * len * 0.55f + Vector3.up * 0.07f,
                               dir * len + Vector3.up * 0.01f }, r, r * 0.35f, mat, Matrix4x4.identity, 7);
            }
        }
        private static void Leaves(RigBuilder rig, int n, float y, float len, float tilt, int mat = Main)
        {
            for (int i = 0; i < n; i++)
            {
                float yaw = i * 360f / n;
                Vector3 hinge = Quaternion.Euler(0, yaw, 0) * Vector3.right;
                var pivot = Vector3.up * y;
                var socket = pivot + Quaternion.Euler(tilt, yaw, 0) * Vector3.up * .105f;
                rig.Add("Leaf_" + i, JointMotion.Petal, socket, phase: yaw * Mathf.Deg2Rad, axis: hinge);
                rig.Mesh.Blade(len, len * .37f, len * .26f, mat,
                               M.TRS(pivot, new Vector3(tilt, yaw, 0), Vector3.one));
                rig.Mesh.Tube(new[] { pivot, pivot + Quaternion.Euler(tilt, yaw, 0) *
                    new Vector3(0, len * .78f, len * .18f) }, .016f, .006f, Light, Matrix4x4.identity, 5);
            }
        }
        private static void Trunk(MeshBuilder b, float h, float r, int mat = Deep)
        {
            b.Lathe(Prof(r * 1.5f, 0f, r * 1.1f, h * 0.25f, r * 0.8f, h * 0.7f, r * 0.95f, h), mat, Matrix4x4.identity);
        }
        private static void Barrel(MeshBuilder b, Vector3 from, Vector3 to, float r, int mat = Dark)
        {
            b.Tube(new[] { from, Vector3.Lerp(from, to, 0.55f), to }, r * 1.35f, r * 0.8f, mat, Matrix4x4.identity, 10);
            b.Ring(r * 1.25f, r * 0.32f, Glow, M.TRS(to, new Vector3(90, 0, 0), Vector3.one), 16, 6);
        }
        private static void Legs(RigBuilder rig, int n, float spread, float hipY, int mat = Dark)
        {
            var b = rig.Mesh;
            for (int i = 0; i < n; i++)
            {
                // 双足在左右而非前后。多足在每侧交替支撑，对侧同列相位相反。
                float angle = n == 2 ? i * Mathf.PI : (i + .5f) * 2f * Mathf.PI / n;
                var dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var hip = dir * (spread * .43f) + Vector3.up * hipY;
                var knee = n == 2 ? dir * .14f + new Vector3(0, hipY * .55f, .116f)
                                  : dir * spread + Vector3.up * (hipY * .83f);
                var toe = dir * (n == 2 ? .15f : spread * 1.04f) + Vector3.up * .033f;
                float thick = n == 2 ? .08f : .046f;
                float phase = n == 3 ? i * (2f * Mathf.PI / 3f) : i % 2 * Mathf.PI;
                int upper = rig.Add("Hip_" + i, JointMotion.UpperLeg, hip, RigBuilder.Anchor, phase);
                b.Tube(new[] { hip, knee }, thick * 1.14f, thick, mat, Matrix4x4.identity, 7);
                b.Blob(thick * 1.23f, 0, 1, Main, M.T(knee.x, knee.y, knee.z), 5, 7);
                int lower = rig.Add("Knee_" + i, JointMotion.LowerLeg, knee, upper);
                b.Tube(new[] { knee, toe }, thick, thick * .58f, mat, Matrix4x4.identity, 7);
                rig.Add("Foot_" + i, JointMotion.Foot, toe, lower);
                if (n == 2)
                    b.Blob(.08f, 0, 1, Dark, M.TRS(toe + Vector3.forward * .024f, Vector3.zero,
                           new Vector3(1.08f, .49f, 1.55f)), 5, 8);
                else
                    b.Tube(new[] { toe, toe + dir * .041f - Vector3.up * .026f }, .029f, .004f, Light, Matrix4x4.identity, 5);
            }
            rig.Bind(RigBuilder.Body);
        }
        private static void Eye(MeshBuilder b, Vector3 pos, float r, int mat = Glow)
        {
            b.Blob(r, 0.05f, 7, mat, M.TRS(pos, Vector3.zero, new Vector3(1, 1, 0.7f)), 8, 10);
        }
        private static void Tentacles(RigBuilder rig, int n, float y, float len, int mat = Main)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var side = new Vector3(-dir.z, 0, dir.x);
                var socket = dir * .16f + Vector3.up * y;
                int joint = rig.Add("Tendril_" + i, JointMotion.Tendril, socket, phase: a, axis: side);
                rig.Bind(joint, y, y - .21f);
                rig.Mesh.Tube(new[] { socket,
                               dir * len * 0.6f + side * 0.12f + Vector3.up * (y - 0.1f),
                               dir * len + side * 0.2f + Vector3.up * (y - 0.34f) },
                       0.05f, 0.015f, mat, Matrix4x4.identity, 7);
            }
        }
        private static void ArmorShell(MeshBuilder b, float r, float y, int mat = Main)
        {
            for (int i = 0; i < 4; i++)
                b.Lathe(Prof(r * 0.55f, y + r * 0.85f, r, y + r * 0.35f, r * 1.05f, y - r * 0.3f),
                        mat, Matrix4x4.identity, 10, 74f, i * 90f + 8f);
        }
        private static void Teeth(MeshBuilder b, float y, float z, float span, int mat = Light)
        {
            for (int i = -2; i <= 2; i++)
                b.Tube(new[] { new Vector3(i * span, y, z), new Vector3(i * span * 1.15f, y + 0.26f, z + 0.07f) },
                       0.03f, 0.004f, mat, Matrix4x4.identity, 6);
        }

        // 两扇捕虫叶共用铰点。唇缘和齿列沿椭圆前沿生长，闭合时上下齿错开。
        private static void Trap(RigBuilder rig)
        {
            var b = rig.Mesh;
            var hinge = new Vector3(0, .78f, -.13f);
            b.Blob(.24f, .06f, 5, Deep, M.T(0, .64f, -.12f), 9, 13);
            for (int side = -1; side <= 1; side += 2)
            {
                float angle = -side * 28f - 14f;
                var turn = Quaternion.Euler(angle, 0, 0);
                var jaw = hinge + turn * new Vector3(0, side * .045f, .237f);
                rig.Add(side == 1 ? "UpperTrap" : "LowerTrap", JointMotion.Trap, hinge, phase: side);
                var euler = new Vector3(angle, 0, 0);
                b.Blob(.32f, .035f, 8, Main, M.TRS(jaw, euler, new Vector3(.98f, .31f, .98f)), 8, 14);
                var lip = jaw + turn * Vector3.down * (side * .061f);
                b.Blob(.271f, 0, 4, Deep, M.TRS(lip, euler, new Vector3(1, .2f, 1)), 6, 12);
                b.Ring(.275f, .026f, Light, M.TRS(lip, euler, Vector3.one), 22, 5);
                for (int i = -3; i <= 3; i++)
                {
                    float a = i * .39f + side * .098f;
                    var p = lip + turn * new Vector3(.27f * Mathf.Sin(a), 0, .27f * Mathf.Cos(a));
                    b.Tube(new[] { p, p + turn * new Vector3(0, -side * .11f, -.038f) },
                           .026f, .003f, Light, Matrix4x4.identity, 6);
                }
                Eye(b, jaw + turn * Vector3.up * (side * .098f), .062f);
            }
            Leaves(rig, 5, .38f, .39f, 74f);
        }

        // ---------- 每单位配方（剪影独一无二） ----------
        // Stagger depth as well as height so all seven buds remain visible from the battle camera.
        // Fixed attachment positions keep surviving necks in place when a neighbour is lost.
        static readonly Vector3[] BudPositions = {
            new Vector3(-.18f,.98f, .20f), new Vector3(.18f,.94f, .20f),
            new Vector3(0,1.01f,-.08f),
            new Vector3(-.18f,1.06f,-.36f), new Vector3(.18f,1.01f,-.36f),
            new Vector3(.36f,.89f,-.08f), new Vector3(-.36f,1.10f,-.08f)
        };

        static void ShooterHead(RigBuilder rig, int index, bool dualLock)
        {
            var b = rig.Mesh;
            var root = new Vector3(0,.43f,0);
            var bud = BudPositions[index];
            var tilt = new Vector3(58f,bud.x * 32f,0);
            var forward = Quaternion.Euler(tilt) * Vector3.up;
            var tip = bud + forward * .225f;
            int neck = rig.Add("Neck_" + index, JointMotion.Branch, root, phase:index);
            var bend = Vector3.Lerp(root,bud,.55f) - Vector3.forward*.14f;
            b.Tube(new[] { root, (9*root+6*bend+bud)/16, (root+2*bend+bud)*.25f,
                           (root+6*bend+9*bud)/16, bud },
                   .043f,.031f,Deep, Matrix4x4.identity,7);
            int head = rig.Add("Bud_" + index, JointMotion.Bud, bud, neck, index);
            b.Lathe(Prof(.032f,-.075f,.075f,-.04f,.096f,.01f),Deep,M.TRS(bud,tilt,Vector3.one),10);
            b.Lathe(Prof(.038f,-.05f,.104f,.016f,.116f,.09f,.081f,.17f,.062f,.221f),
                    Main,M.TRS(bud,tilt,Vector3.one),12);
            // Small paired sepals travel with this bud, independently of the neighbouring stalks.
            for (int side = -1; side <= 1; side += 2)
                b.Blade(.145f,.047f,.035f,Main,
                    M.TRS(bud-forward*.028f,new Vector3(-48f,tilt.y+side*53f,0),Vector3.one),4);
            if (dualLock)
            {
                // The living calyx and toothed collar follow THIS bud, including its individual recoil.
                var socket=M.TRS(bud,tilt,Vector3.one);
                b.Gear(.137f,8,.033f,Dark,socket*M.T(0,.05f,0)*M.R(-90,0,0));
                b.Ring(.115f,.011f,Light,socket*M.T(0,.078f,0),12,4);
                for (int side=-1;side<=1;side+=2)
                {
                    var axis=socket*M.R(0,side*32,0);
                    b.Blade(.152f,.042f,.034f,Light,axis*M.T(0,.024f,-.096f)*M.R(-150,0,0));
                    b.Tube(new[]{new Vector3(0,.08f,-.114f),new Vector3(0,.13f,-.10f),
                        new Vector3(0,.18f,-.079f),new Vector3(0,.203f,-.069f)},.013f,.007f,Deep,axis,5);
                }
            }
            b.Ring(.063f,.016f,Light,M.TRS(tip,tilt,Vector3.one),12,5);
            rig.Add("Spore_" + index, JointMotion.Spore, tip, head, index, forward);
            Eye(b,tip,.053f);
        }

        private static void Recipe(string id, RigBuilder rig, int heads, bool dualLock)
        {
            var b = rig.Mesh;
            switch (id)
            {
                // ===== 共生：有机曲线 =====
                case "sym_amp":
                    rig.Bind(RigBuilder.Anchor);
                    Roots(b, 6, 0.42f, 0.05f);
                    rig.Bind(RigBuilder.Body, .08f, .46f);
                    Trunk(b, 0.75f, 0.13f);
                    b.Lathe(Prof(.1f, .7f, .08f, .88f, .16f, .98f), Deep, Matrix4x4.identity, 12);
                    b.Ring(.34f, .045f, Main, M.TRS(new Vector3(0, 1.02f, .09f), new Vector3(55, 0, 0), Vector3.one));
                    rig.Add("SunCup", JointMotion.Crown, new Vector3(0, .9f, 0));
                    b.Lathe(Prof(0.02f, 0f, 0.34f, 0.05f, 0.4f, 0.13f, 0.3f, 0.2f), Glow,
                            M.TRS(new Vector3(0, 0.95f, 0), new Vector3(55, 0, 0), Vector3.one));
                    Leaves(rig, 8, 0.55f, 0.42f, 65f); break;
                case "sym_converter":
                    rig.Bind(RigBuilder.Anchor);
                    Roots(b, 5, 0.4f, 0.05f);
                    rig.Bind(RigBuilder.Body, .08f, .46f);
                    Trunk(b, 0.6f, 0.15f);
                    b.Lathe(Prof(.065f, .52f, .06f, .86f), Main, Matrix4x4.identity, 10);
                    rig.Add("Impeller", JointMotion.Rotor, new Vector3(0, .85f, 0), phase: 86f, axis: Vector3.up);
                    for (int i = 0; i < 3; i++)
                        b.Blade(0.55f, 0.2f, 0.1f, i == 1 ? Light : Main,
                                   M.TRS(new Vector3(0, 0.85f, 0), new Vector3(61, i * 120f, 0), Vector3.one));
                    Eye(b, new Vector3(0, 0.85f, 0), 0.11f); break;
                case "sym_core":
                    rig.Bind(RigBuilder.Anchor);
                    Roots(b, 8, 0.5f, 0.07f);
                    rig.Bind(RigBuilder.Body, .08f, .46f);
                    Trunk(b, 0.5f, 0.24f);
                    rig.Bind(RigBuilder.Body);
                    b.Lathe(Prof(0.3f, 0.45f, 0.42f, 0.75f, 0.3f, 1.05f, 0.38f, 1.3f), Main, Matrix4x4.identity, 20);
                    rig.Add("Core", JointMotion.Lens, new Vector3(0, 1.32f, 0));
                    Eye(b, new Vector3(0, 1.32f, 0), 0.17f);
                    Leaves(rig, 6, 0.35f, 0.6f, 80f, Deep); break;
                case "sym_rooter":
                    rig.Bind(RigBuilder.Body, 0f, .64f);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI / 2f + 0.78f;
                        var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        b.Tube(new[] { dir * 0.45f, dir * 0.3f + Vector3.up * 0.5f, Vector3.up * 0.72f },
                               0.07f, 0.05f, Deep, Matrix4x4.identity, 8);
                    }
                    rig.Bind(RigBuilder.Body);
                    b.Blob(0.2f, 0.25f, 3, Main, M.T(0, 0.78f, 0));
                    Leaves(rig, 5, 0.85f, 0.4f, 50f); break;
                case "sprout":
                    rig.Bind(RigBuilder.Anchor);
                    Roots(b, 5, 0.36f, 0.04f);
                    rig.Bind(RigBuilder.Body, .08f, .46f);
                    Trunk(b, 0.55f, 0.11f);
                    b.Blob(.195f, .06f, 13, Deep, M.TRS(new Vector3(0, .61f, -.04f), Vector3.zero, new Vector3(1, .8f, 1)));
                    for (int i = -1; i <= 1; i++)
                        b.Blade(.43f, .115f, .13f, i == 0 ? Light : Main,
                                M.TRS(new Vector3(0, .61f, -.06f), new Vector3(-44, i * 54, 0), Vector3.one));
                    int bud = rig.Add("Bud", JointMotion.Crown, new Vector3(0, .54f, 0));
                    b.Lathe(Prof(0.16f, 0f, 0.2f, 0.22f, 0.13f, 0.45f, 0.05f, 0.58f), Main,
                            M.TRS(new Vector3(0, 0.6f, 0), new Vector3(38, 0, 0), Vector3.one));
                    b.Ring(.105f, .027f, Light, M.TRS(new Vector3(0, .982f, .30f), new Vector3(38, 0, 0), Vector3.one), 16, 6);
                    rig.Add("Spore", JointMotion.Lens, new Vector3(0, 1.02f, .3f), bud);
                    Eye(b, new Vector3(0, 1.02f, 0.3f), 0.07f);
                    Leaves(rig, 4, 0.4f, 0.36f, 70f); break;
                case "devourer":
                    rig.Bind(RigBuilder.Anchor);
                    Roots(b, 6, 0.44f, 0.06f);
                    rig.Bind(RigBuilder.Body, .08f, .46f);
                    Trunk(b, 0.45f, 0.16f);
                    rig.Bind(RigBuilder.Body);
                    Trap(rig); break;
                case "wood_wall":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.46f, 0f, 0.42f, 0.5f, 0.44f, 0.95f, 0.4f, 1.05f), Deep, Matrix4x4.identity, 22);
                    b.Lathe(Prof(0.38f, 1.05f, 0.26f, 1.1f, 0.12f, 1.13f, 0.01f, 1.14f), Light, Matrix4x4.identity, 22);
                    Roots(b, 7, 0.52f, 0.07f);
                    Leaves(rig, 3, 1.1f, 0.34f, 55f); break;
                case "weaver":
                    rig.Bind(RigBuilder.Anchor);
                    Roots(b, 6, 0.46f, 0.05f);
                    rig.Bind(RigBuilder.Body);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i / 6f * Mathf.PI * 2f;
                        var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        b.Tube(new[] { dir * 0.1f + Vector3.up * 0.3f, dir * 0.44f + Vector3.up * 1.05f },
                               0.035f, 0.02f, Deep, Matrix4x4.identity, 7);
                    }
                    rig.Add("Web", JointMotion.Orbit, new Vector3(0, .9f, 0), phase: 26f);
                    b.Ring(0.4f, 0.022f, Glow, M.T(0, 0.95f, 0));
                    b.Ring(0.26f, 0.018f, Main, M.T(0, 0.78f, 0));
                    rig.Bind(RigBuilder.Body);
                    b.Blob(0.17f, 0.2f, 9, Main, M.T(0, 0.45f, 0)); break;
                case "multi_shooter":
                    rig.Bind(RigBuilder.Anchor);
                    Roots(b, 6, 0.42f, 0.05f);
                    rig.Bind(RigBuilder.Body, .08f, .46f);
                    Trunk(b, 0.5f, 0.14f);
                    rig.Bind(RigBuilder.Body);
                    b.Blob(.155f,.08f,11,Main,M.TRS(Vector3.up*.42f,Vector3.zero,new Vector3(1,.7f,1)),6,10);
                    for (int leaf=0; leaf<6; leaf++)
                        b.Blade(.37f,.14f,.115f,Main,
                            M.TRS(Vector3.up*.32f,new Vector3(53f,leaf*60f,0),Vector3.one));
                    for (int i = 0; i < heads; i++) ShooterHead(rig,i,dualLock);
                    break;
                case "spore_reclaimer":
                    Legs(rig, 6, 0.4f, 0.3f, Deep);
                    b.Blob(0.3f, 0.22f, 11, Main, M.TRS(new Vector3(0, 0.48f, -0.08f), Vector3.zero, new Vector3(1, 0.9f, 1.25f)));
                    b.Blob(0.2f, 0.3f, 13, Glow, M.T(0, 0.78f, -0.22f));
                    rig.Bind(RigBuilder.Body);
                    b.Tube(new[] { new Vector3(0, 0.5f, 0.3f), new Vector3(0, 0.42f, 0.52f), new Vector3(0, 0.3f, 0.62f) },
                           0.09f, 0.13f, Deep, Matrix4x4.identity, 10);
                    Eye(b, new Vector3(0.14f, 0.62f, 0.24f), 0.05f);
                    Eye(b, new Vector3(-0.14f, 0.62f, 0.24f), 0.05f); break;

                // ===== 方舟：机械装甲 =====
                case "ark_oil":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.42f, 0f, 0.38f, 0.18f, 0.3f, 0.3f), Dark, Matrix4x4.identity, 8);
                    b.Tube(new[] { new Vector3(0, 0.25f, -0.3f), new Vector3(0, 1.0f, -0.1f) }, 0.07f, 0.05f, Main, Matrix4x4.identity, 8);
                    rig.Add("Beam", JointMotion.Pump, new Vector3(0, .98f, -.1f));
                    b.Tube(new[] { new Vector3(0, 1.02f, -0.42f), new Vector3(0, 0.92f, 0.38f) }, 0.06f, 0.09f, Main, Matrix4x4.identity, 8);
                    b.Tube(new[] { new Vector3(0, 0.92f, 0.38f), new Vector3(0, 0.3f, 0.38f) }, 0.035f, 0.035f, Glow, Matrix4x4.identity, 8);
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.16f, 0.18f, 0.18f, 0.55f, 0.1f, 0.62f), Deep, M.T(0.28f, 0, -0.25f), 12); break;
                case "ark_accel":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.4f, 0f, 0.34f, 0.25f, 0.22f, 0.5f), Dark, Matrix4x4.identity, 8);
                    rig.Add("Orbit_A", JointMotion.Orbit, new Vector3(0, .85f, 0), phase: 50f);
                    b.Ring(0.34f, 0.05f, Main, M.TRS(new Vector3(0, 0.85f, 0), new Vector3(90, 0, 0), Vector3.one));
                    rig.Add("Orbit_B", JointMotion.Orbit, new Vector3(0, .85f, 0), phase: -75f);
                    b.Ring(0.24f, 0.04f, Glow, M.TRS(new Vector3(0, 0.85f, 0), new Vector3(90, 0, 0), Vector3.one));
                    rig.Add("Core", JointMotion.Lens, new Vector3(0, 0.85f, 0));
                    Eye(b, new Vector3(0, 0.85f, 0), 0.1f); break;
                case "ark_amp":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.42f, 0f, 0.36f, 0.2f, 0.2f, 0.35f), Dark, Matrix4x4.identity, 8);
                    rig.Add("Coils", JointMotion.Orbit, new Vector3(0, .74f, 0), phase: 28f);
                    for (int i = 0; i < 4; i++)
                        b.Ring(0.3f - i * 0.035f, 0.045f, i % 2 == 0 ? Main : Glow, M.T(0, 0.45f + i * 0.2f, 0), 22, 8);
                    rig.Bind(RigBuilder.Anchor);
                    b.Tube(new[] { new Vector3(0, 0.35f, 0), new Vector3(0, 1.35f, 0) }, 0.05f, 0.02f, Dark, Matrix4x4.identity, 8);
                    rig.Add("Core", JointMotion.Lens, new Vector3(0, 1.42f, 0));
                    Eye(b, new Vector3(0, 1.42f, 0), 0.09f); break;
                case "ark_guard":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.44f, 0f, 0.4f, 0.22f, 0.28f, 0.4f), Dark, Matrix4x4.identity, 8);
                    rig.Bind(RigBuilder.Body);
                    ArmorShell(b, 0.36f, 0.55f);
                    rig.Add("Orbit_A", JointMotion.Orbit, new Vector3(0, .62f, 0), phase: 38f);
                    b.Ring(0.44f, 0.03f, Glow, M.TRS(new Vector3(0, 0.62f, 0), new Vector3(18, 0, 0), Vector3.one));
                    rig.Add("Core", JointMotion.Lens, new Vector3(0, 0.95f, 0));
                    Eye(b, new Vector3(0, 0.95f, 0), 0.12f); break;
                case "ark_infantry":
                    Legs(rig, 2, 0.24f, 0.42f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var shoulder = new Vector3(.22f * side, .8f, 0);
                        var elbow = new Vector3(.32f * side, .56f, -.025f);
                        int arm = rig.Add("Arm_" + side, JointMotion.Arm, shoulder, phase: side);
                        b.Tube(new[] { shoulder, elbow }, .088f, .069f, Dark, Matrix4x4.identity);
                        b.Blob(.13f, .01f, 8, Main, M.TRS(shoulder, Vector3.zero, new Vector3(1, .85f, 1.18f)), 6, 8);
                        rig.Add("Elbow_" + side, JointMotion.Forearm, elbow, arm, side);
                        b.Blob(.082f, 0, 1, Dark, M.T(elbow.x, elbow.y, elbow.z), 5, 8);
                        b.Tube(new[] { elbow, new Vector3(.25f * side, .69f, .225f) },
                               .073f, .085f, Deep, Matrix4x4.identity);
                    }
                    rig.Bind(RigBuilder.Body);
                    b.Lathe(Prof(0.2f, 0.42f, 0.27f, 0.68f, 0.22f, 0.92f, 0.12f, 1.0f), Main, Matrix4x4.identity, 10);
                    ArmorShell(b, 0.26f, 0.78f, Light);
                    rig.Add("Helmet", JointMotion.Crown, new Vector3(0, .93f, 0));
                    b.Lathe(Prof(.135f, .92f, .17f, 1.04f, .155f, 1.14f, .09f, 1.2f, .005f, 1.21f), Main, Matrix4x4.identity, 9);
                    b.Blob(.16f, 0, 9, Dark, M.TRS(new Vector3(0, 1.055f, .08f), Vector3.zero, new Vector3(1, .5f, .86f)), 6, 9);
                    b.Blob(.125f, 0, 8, Glow, M.TRS(new Vector3(0, 1.055f, .173f), Vector3.zero, new Vector3(1, .19f, .51f)), 5, 9);
                    b.Extrude(new[] { new Vector2(-.07f, -.08f), new Vector2(.07f, -.08f),
                                new Vector2(.07f, .07f), new Vector2(-.07f, .07f) }, .32f, Deep, M.T(.24f, .79f, .23f));
                    rig.Add("Carbine", JointMotion.Recoil, new Vector3(.24f, .79f, .1f));
                    Barrel(b, new Vector3(0.24f, 0.78f, 0.1f), new Vector3(0.24f, 0.82f, 0.62f), 0.045f);
                    rig.Bind(RigBuilder.Body);
                    b.Blob(.125f, 0, 4, Deep, M.TRS(new Vector3(-.16f, .83f, -.15f), Vector3.zero, new Vector3(.68f, 1.32f, .9f)), 6, 9);
                    b.Tube(new[] { new Vector3(-.17f, .86f, -.15f), new Vector3(-0.3f, 1.3f, -0.16f) },
                           0.02f, 0.008f, Dark, Matrix4x4.identity, 6); break;
                case "ark_wall":
                    rig.Bind(RigBuilder.Anchor);
                    b.Extrude(new[] { new Vector2(-0.46f, 0f), new Vector2(0.46f, 0f), new Vector2(0.4f, 0.95f),
                                      new Vector2(0.18f, 1.12f), new Vector2(-0.18f, 1.12f), new Vector2(-0.4f, 0.95f) },
                              0.22f, Main, Matrix4x4.identity);
                    rig.Add("Emitter", JointMotion.Shield, new Vector3(0, .62f, .14f));
                    for (int i = -1; i <= 1; i++)
                        b.Tube(new[] { new Vector3(i * 0.26f, 0.15f, 0.13f), new Vector3(i * 0.26f, 0.95f, 0.13f) },
                               0.03f, 0.03f, Glow, Matrix4x4.identity, 8);
                    b.Ring(0.16f, 0.03f, Glow, M.TRS(new Vector3(0, 0.62f, 0.16f), new Vector3(90, 0, 0), Vector3.one), 20, 6); break;
                case "ark_sniper":
                    Legs(rig, 3, 0.34f, 0.4f);
                    b.Lathe(Prof(0.17f, 0.4f, 0.23f, 0.66f, 0.15f, 0.9f), Main, Matrix4x4.identity, 10);
                    Eye(b, new Vector3(0.1f, 0.84f, 0.14f), 0.05f);
                    rig.Add("Railgun", JointMotion.Recoil, new Vector3(0, .8f, .1f));
                    Barrel(b, new Vector3(0, 0.8f, 0.1f), new Vector3(0, 0.88f, 0.95f), 0.035f);
                    b.Lathe(Prof(0.05f, 0f, 0.06f, 0.16f, 0.04f, 0.22f), Dark,
                            M.TRS(new Vector3(0, 0.94f, 0.35f), new Vector3(90, 0, 0), Vector3.one), 10); break;
                case "ark_rad":
                    Legs(rig, 4, 0.36f, 0.45f);
                    b.Lathe(Prof(0.18f, 0.45f, 0.26f, 0.7f, 0.16f, 0.88f), Main, Matrix4x4.identity, 10);
                    rig.Add("Orbit_A", JointMotion.Orbit, new Vector3(0, 1.02f, 0), phase: 47f);
                    // Ferrite housing, exposed induction loops and a small ceramic emitter.
                    b.Lathe(Prof(.28f,0,.415f,.045f,.41f,.09f,.22f,.125f,.08f,.135f),Deep,M.T(0,.94f,0),24);
                    b.Ring(.405f,.024f,Main,M.T(0,1.032f,0),24,6);
                    b.Ring(.266f,.021f,Glow,M.T(0,1.07f,0),20,6);
                    b.Ring(.151f,.018f,Main,M.T(0,1.085f,0),16,6);
                    for (int spoke=0;spoke<4;spoke++)
                    {
                        var axis=Quaternion.Euler(0,90*spoke,0)*Vector3.right;
                        b.Tube(new[]{Vector3.up*1.08f+axis*.15f,Vector3.up*1.06f+axis*.38f},.032f,.046f,
                            Dark,Matrix4x4.identity,6);
                    }
                    Eye(b,new Vector3(0,1.09f,0),.105f);
                    rig.Bind(RigBuilder.Body);
                    Eye(b, new Vector3(0, 0.78f, 0.2f), 0.07f); break;
                case "ark_shieldman":
                    Legs(rig, 2, 0.26f, 0.42f);
                    b.Lathe(Prof(0.2f, 0.42f, 0.27f, 0.7f, 0.18f, 0.95f), Deep, Matrix4x4.identity, 10);
                    rig.Add("Buckler", JointMotion.Shield, new Vector3(0, .66f, .3f));
                    b.Extrude(new[] { new Vector2(-0.4f, 0.08f), new Vector2(0.4f, 0.08f), new Vector2(0.44f, 0.75f),
                                      new Vector2(0.3f, 1.18f), new Vector2(-0.3f, 1.18f), new Vector2(-0.44f, 0.75f) },
                              0.1f, Main, M.T(0, 0, 0.3f));
                    b.Ring(0.2f, 0.035f, Glow, M.TRS(new Vector3(0, 0.68f, 0.38f), new Vector3(90, 0, 0), Vector3.one), 22, 6);
                    rig.Bind(RigBuilder.Body);
                    Eye(b, new Vector3(0, 0.92f, 0.16f), 0.05f); break;
                case "arc_scatterer":
                    Legs(rig, 2, 0.24f, 0.42f);
                    b.Lathe(Prof(0.19f, 0.42f, 0.26f, 0.68f, 0.17f, 0.92f), Main, Matrix4x4.identity, 10);
                    rig.Add("ArcFork", JointMotion.Recoil, new Vector3(0, .84f, .1f));
                    for (int i = -1; i <= 1; i++)
                    {
                        b.Tube(new[] { new Vector3(i * 0.1f, 0.85f, 0.1f), new Vector3(i * 0.3f, 1.05f, 0.42f),
                                       new Vector3(i * 0.42f, 1.0f, 0.66f) },
                               0.035f, 0.02f, Dark, Matrix4x4.identity, 8);
                        Eye(b, new Vector3(i * 0.42f, 1.0f, 0.68f), 0.055f);
                    }
                    break;

                // ===== 观测：几何悬浮 =====
                case "space_accumulator":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.4f, 0f, 0.34f, 0.16f, 0.2f, 0.28f), Dark, Matrix4x4.identity, 6);
                    int crystal = rig.Add("Orbit_A", JointMotion.Orbit, new Vector3(0, .85f, 0), phase: 40f);
                    b.Extrude(new[] { new Vector2(0, 0.42f), new Vector2(0.24f, 0f), new Vector2(0, -0.42f), new Vector2(-0.24f, 0f) },
                                 0.24f, Main, M.T(0, 0.85f, 0));
                    rig.Add("Core", JointMotion.Lens, new Vector3(0, .85f, .14f), crystal);
                    Eye(b, new Vector3(0, 0.85f, 0.14f), 0.08f); break;
                case "protocol_tower":
                    rig.Bind(RigBuilder.Anchor);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI / 2f + 0.78f;
                        var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        b.Tube(new[] { dir * 0.4f, dir * 0.3f + Vector3.up * 0.7f, dir * 0.16f + Vector3.up * 1.15f },
                               0.055f, 0.04f, Deep, Matrix4x4.identity, 8);
                    }
                    rig.Add("Orbit_A", JointMotion.Orbit, new Vector3(0, .95f, 0), phase: 46f);
                    b.Ring(0.3f, 0.04f, Main, M.TRS(new Vector3(0, 0.95f, 0), new Vector3(90, 0, 0), Vector3.one));
                    rig.Add("Core", JointMotion.Lens, new Vector3(0, 0.95f, 0));
                    Eye(b, new Vector3(0, 0.95f, 0), 0.11f); break;
                case "curvature_amp":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.42f, 0f, 0.34f, 0.2f, 0.18f, 0.34f), Dark, Matrix4x4.identity, 6);
                    rig.Add("Orbit_A", JointMotion.Orbit, new Vector3(0, .8f, 0), phase: 50f);
                    b.Ring(0.38f, 0.045f, Main, M.TRS(new Vector3(0, 0.8f, 0), new Vector3(65, 0, 20), Vector3.one));
                    rig.Add("Orbit_B", JointMotion.Orbit, new Vector3(0, .8f, 0), phase: -64f);
                    b.Ring(0.28f, 0.035f, Glow, M.TRS(new Vector3(0, 0.8f, 0), new Vector3(115, 0, -20), Vector3.one));
                    rig.Add("Core", JointMotion.Lens, new Vector3(0, 0.8f, 0));
                    Eye(b, new Vector3(0, 0.8f, 0), 0.1f); break;
                case "gravity_controller":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.44f, 0f, 0.38f, 0.18f, 0.24f, 0.3f), Dark, Matrix4x4.identity, 6);
                    rig.Bind(RigBuilder.Body);
                    b.Lathe(Prof(0.42f, 1.05f, 0.3f, 0.78f, 0.13f, 0.55f, 0.2f, 0.42f), Main, Matrix4x4.identity, 20);
                    rig.Add("Orbit_B", JointMotion.Orbit, new Vector3(0, 1f, 0), phase: -45f);
                    b.Ring(0.34f, 0.03f, Glow, M.T(0, 1.0f, 0));
                    rig.Add("Core", JointMotion.Lens, new Vector3(0, 0.5f, 0));
                    Eye(b, new Vector3(0, 0.5f, 0), 0.09f); break;
                case "observer":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.3f, 0f, 0.24f, 0.14f, 0.12f, 0.26f), Dark, Matrix4x4.identity, 6);
                    rig.Bind(RigBuilder.Body);
                    for (int side = -1; side <= 1; side += 2)
                        b.Blade(.33f, .085f, .13f, Deep, M.TRS(new Vector3(side * .18f, .78f, 0),
                                new Vector3(-37, 0, -side * 53), Vector3.one));
                    b.Blob(0.24f, 0.06f, 21, Light, M.TRS(new Vector3(0, 0.78f, 0), Vector3.zero, new Vector3(1.15f, 0.85f, 0.9f)));
                    b.Ring(.14f, .034f, Deep, M.TRS(new Vector3(0, .78f, .17f), new Vector3(90, 0, 0), Vector3.one), 18, 6);
                    rig.Add("Iris", JointMotion.Lens, new Vector3(0, .78f, .18f));
                    Eye(b, new Vector3(0, 0.78f, 0.18f), 0.11f);
                    rig.Add("Orbit_A", JointMotion.Orbit, new Vector3(0, .78f, 0), phase: 36f);
                    b.Ring(0.36f, 0.025f, Main, M.TRS(new Vector3(0, 0.78f, 0), new Vector3(78, 0, 0), Vector3.one)); break;
                case "gravity_well":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.3f, 0f, 0.24f, 0.14f, 0.12f, 0.3f), Dark, Matrix4x4.identity, 6);
                    for (int i = 0; i < 3; i++)
                    {
                        rig.Add("Orbit_" + i, JointMotion.Orbit, new Vector3(0, .75f, 0), phase: i == 1 ? -60f : 28f + 8f * i);
                        b.Ring(0.16f + i * 0.13f, 0.028f, i == 1 ? Glow : Main,
                                  M.T(0, 0.72f + (i % 2) * 0.07f, 0), 26, 7);
                    }
                    rig.Add("Core", JointMotion.Lens, new Vector3(0, 0.78f, 0));
                    Eye(b, new Vector3(0, 0.78f, 0), 0.09f); break;
                case "chrono_anchor":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.34f, 0f, 0.28f, 0.14f, 0.14f, 0.26f), Dark, Matrix4x4.identity, 6);
                    rig.Bind(RigBuilder.Body);
                    b.Lathe(Prof(0.26f, 1.15f, 0.24f, 0.95f, 0.07f, 0.72f, 0.24f, 0.48f, 0.26f, 0.3f),
                            Light, Matrix4x4.identity, 16);
                    rig.Add("Orbit_A", JointMotion.Orbit, new Vector3(0, .72f, 0), phase: 42f);
                    b.Ring(0.34f, 0.03f, Main, M.TRS(new Vector3(0, 0.72f, 0), new Vector3(90, 0, 0), Vector3.one));
                    rig.Add("Core", JointMotion.Lens, new Vector3(0, 0.72f, 0));
                    Eye(b, new Vector3(0, 0.72f, 0), 0.08f); break;
                case "overclock":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.32f, 0f, 0.26f, 0.14f, 0.13f, 0.28f), Dark, Matrix4x4.identity, 6);
                    int prism = rig.Add("Orbit_B", JointMotion.Orbit, new Vector3(0, .85f, 0), phase: -36f);
                    b.Extrude(new[] { new Vector2(0, 0.5f), new Vector2(0.3f, 0.12f), new Vector2(0.18f, -0.38f),
                                         new Vector2(-0.18f, -0.38f), new Vector2(-0.3f, 0.12f) },
                                 0.3f, Main, M.T(0, 0.85f, 0));
                    rig.Add("Core", JointMotion.Lens, new Vector3(0, .9f, .17f), prism);
                    Eye(b, new Vector3(0, 0.9f, 0.17f), 0.09f);
                    rig.Add("Orbit_A", JointMotion.Orbit, new Vector3(0, .85f, 0), phase: 41f);
                    b.Ring(0.42f, 0.025f, Glow, M.TRS(new Vector3(0, 0.85f, 0), new Vector3(25, 0, 35), Vector3.one)); break;
                case "phase_anchor":
                    rig.Bind(RigBuilder.Anchor);
                    b.Extrude(new[] { new Vector2(-0.42f, 0f), new Vector2(-0.3f, 0f), new Vector2(-0.3f, 1.1f), new Vector2(-0.42f, 1.1f) },
                              0.16f, Deep, Matrix4x4.identity);
                    b.Extrude(new[] { new Vector2(0.3f, 0f), new Vector2(0.42f, 0f), new Vector2(0.42f, 1.1f), new Vector2(0.3f, 1.1f) },
                              0.16f, Deep, Matrix4x4.identity);
                    b.Extrude(new[] { new Vector2(-0.42f, 1.02f), new Vector2(0.42f, 1.02f), new Vector2(0.34f, 1.2f), new Vector2(-0.34f, 1.2f) },
                              0.16f, Main, Matrix4x4.identity);
                    rig.Add("Field", JointMotion.Lens, new Vector3(0, .55f, 0));
                    b.Lathe(Prof(0.26f, 0.25f, 0.28f, 0.55f, 0.26f, 0.85f), Glow,
                            M.TRS(Vector3.zero, Vector3.zero, new Vector3(1, 1, 0.18f)), 18);
                    break;

                // ===== 混沌建筑 =====
                case "chaos_infinite_energy":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.42f, 0f, 0.34f, 0.22f, 0.2f, 0.38f), Dark, Matrix4x4.identity, 8);
                    rig.Add("Orbit_A", JointMotion.Orbit, new Vector3(0, .85f, 0), phase: 48f);
                    b.Ring(0.34f, 0.06f, Main, M.TRS(new Vector3(0, 0.85f, 0), new Vector3(70, 0, 30), Vector3.one));
                    rig.Add("Orbit_B", JointMotion.Orbit, new Vector3(0, .85f, 0), phase: -58f);
                    b.Ring(0.34f, 0.06f, Glow, M.TRS(new Vector3(0, 0.85f, 0), new Vector3(110, 0, -30), Vector3.one));
                    rig.Add("Core", JointMotion.Lens, new Vector3(0, 0.85f, 0));
                    Eye(b, new Vector3(0, 0.85f, 0), 0.11f); break;
                case "chaos_singularity_device":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.44f, 0f, 0.36f, 0.2f, 0.22f, 0.36f), Dark, Matrix4x4.identity, 8);
                    rig.Bind(RigBuilder.Body);
                    b.Blob(0.19f, 0.03f, 31, Dark, M.T(0, 0.82f, 0));
                    rig.Add("Orbit_A", JointMotion.Orbit, new Vector3(0, .82f, 0), phase: 52f);
                    b.Ring(0.42f, 0.035f, Glow, M.TRS(new Vector3(0, 0.82f, 0), new Vector3(14, 0, 8), Vector3.one), 34, 7);
                    rig.Add("Orbit_B", JointMotion.Orbit, new Vector3(0, .82f, 0), phase: -48f);
                    b.Ring(0.3f, 0.028f, Main, M.TRS(new Vector3(0, 0.82f, 0), new Vector3(-10, 0, -14), Vector3.one), 30, 7); break;
                case "chaos_curvature_collector":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(0.4f, 0f, 0.32f, 0.2f, 0.18f, 0.36f), Dark, Matrix4x4.identity, 8);
                    rig.Add("Orbit_A", JointMotion.Orbit, new Vector3(0, .4f, 0), phase: 29f);
                    for (int i = 0; i < 3; i++)
                        b.Blade(0.85f, 0.3f, 0.35f, Main,
                                M.TRS(new Vector3(0, 0.4f, 0), new Vector3(32, i * 120f, 0), Vector3.one));
                    rig.Add("Core", JointMotion.Lens, new Vector3(0, 0.62f, 0));
                    Eye(b, new Vector3(0, 0.62f, 0), 0.12f); break;

                // ===== 敌人 =====
                case "crawler":
                    Legs(rig, 8, 0.42f, 0.26f, Deep);
                    b.Blob(0.3f, 0.3f, 41, Main, M.TRS(new Vector3(0, 0.34f, 0), Vector3.zero, new Vector3(1, 0.75f, 1.3f)));
                    for (int i = 0; i < 5; i++)
                        b.Tube(new[] { new Vector3(0, 0.5f, 0.28f - i * 0.14f), new Vector3(0, 0.72f, 0.22f - i * 0.14f) },
                               0.035f, 0.005f, Dark, Matrix4x4.identity, 6);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        b.Blob(.165f, .04f, 21, Deep, M.TRS(new Vector3(side * .128f, .46f, -.04f),
                               new Vector3(0, side * 12, side * -28), new Vector3(.82f, .85f, 1.66f)), 6, 9);
                        var jaw = new Vector3(side * .135f, .31f, .24f);
                        rig.Add("Fang_" + side, JointMotion.Jaw, jaw);
                        b.Tube(new[] { jaw, new Vector3(side * .19f, .23f, .435f), new Vector3(side * .077f, .26f, .5f) },
                               .065f, .004f, Light, Matrix4x4.identity, 7);
                        rig.Bind(RigBuilder.Body);
                    }
                    Eye(b, new Vector3(0.13f, 0.42f, 0.34f), 0.05f);
                    Eye(b, new Vector3(-0.13f, 0.42f, 0.34f), 0.05f); break;
                case "biter":
                    b.Blob(0.3f, 0.22f, 43, Main, M.T(0, 0.52f, 0));
                    Tentacles(rig, 9, 0.55f, 0.52f, Deep);
                    rig.Bind(RigBuilder.Body);
                    Eye(b, new Vector3(0, 0.58f, 0.26f), 0.1f);
                    rig.Add("Fangs", JointMotion.Jaw, new Vector3(0, .42f, .3f));
                    for (int i = -1; i <= 1; i++)
                        b.Tube(new[] { new Vector3(i * 0.1f, 0.42f, 0.3f), new Vector3(i * 0.12f, 0.24f, 0.38f) },
                               0.03f, 0.004f, Light, Matrix4x4.identity, 6); break;
                case "gearhost":
                    Legs(rig, 4, 0.42f, 0.4f, Dark);
                    rig.Add("Cog", JointMotion.Rotor, new Vector3(0, .72f, 0), phase: 82f, axis: Vector3.forward);
                    b.Gear(0.42f, 9, 0.18f, Main, M.TRS(new Vector3(0, 0.72f, 0), Vector3.zero, Vector3.one));
                    rig.Bind(RigBuilder.Body);
                    b.Blob(0.22f, 0.25f, 47, Deep, M.T(0, 0.72f, 0.12f));
                    Eye(b, new Vector3(0, 0.78f, 0.32f), 0.08f);
                    Tentacles(rig, 5, 0.5f, 0.5f, Deep); break;
                case "blightlord":
                    Roots(b, 7, 0.5f, 0.08f, Deep);
                    b.Blob(0.38f, 0.32f, 53, Main, M.TRS(new Vector3(0, 0.62f, 0), Vector3.zero, new Vector3(1.05f, 1, 1.1f)));
                    rig.Add("Maw", JointMotion.Jaw, new Vector3(0, .95f, .2f));
                    b.Blade(0.6f, 0.4f, -0.3f, Deep, M.TRS(new Vector3(0, 0.95f, 0.2f), new Vector3(-62, 0, 0), Vector3.one));
                    Teeth(b, 0.7f, 0.42f, 0.13f);
                    rig.Bind(RigBuilder.Body);
                    Eye(b, new Vector3(0.2f, 0.85f, 0.3f), 0.06f);
                    Eye(b, new Vector3(-0.2f, 0.85f, 0.3f), 0.06f); break;
                case "wallbreaker":
                    Legs(rig, 4, 0.44f, 0.42f, Dark);
                    b.Lathe(Prof(0.3f, 0.4f, 0.38f, 0.72f, 0.28f, 1.0f), Main, Matrix4x4.identity, 10);
                    ArmorShell(b, 0.36f, 0.85f, Deep);
                    rig.Add("Ram", JointMotion.Shield, new Vector3(0, .65f, .42f));
                    b.Extrude(new[] { new Vector2(-0.3f, 0.45f), new Vector2(0.3f, 0.45f), new Vector2(0.2f, 0.95f), new Vector2(-0.2f, 0.95f) },
                              0.34f, Dark, M.T(0, 0, 0.42f));
                    rig.Bind(RigBuilder.Body);
                    b.Blade(.56f, .16f, .1f, Light, M.TRS(new Vector3(0, 1.0f, -.1f), new Vector3(-38, 0, 0), Vector3.one));
                    Eye(b, new Vector3(0, 0.92f, 0.3f), 0.06f); break;
                case "silencer":
                    rig.Bind(RigBuilder.Body, 0f, .64f);
                    b.Lathe(Prof(0.42f, 0f, 0.34f, 0.4f, 0.24f, 0.85f, 0.2f, 1.15f, 0.05f, 1.3f),
                            Deep, Matrix4x4.identity, 18);
                    rig.Bind(RigBuilder.Body);
                    b.Blob(0.17f, 0.08f, 59, Light, M.TRS(new Vector3(0, 1.08f, 0.05f), Vector3.zero, new Vector3(0.9f, 1.15f, 0.9f)));
                    rig.Add("Orbit_A", JointMotion.Orbit, new Vector3(0, 1.28f, 0), phase: 38f);
                    b.Ring(0.3f, 0.025f, Main, M.TRS(new Vector3(0, 1.28f, 0), new Vector3(12, 0, 0), Vector3.one));
                    Tentacles(rig, 6, 0.35f, 0.5f, Deep); break;
                case "acid_spitter":
                    Legs(rig, 6, 0.4f, 0.3f, Deep);
                    b.Blob(0.32f, 0.28f, 61, Main, M.TRS(new Vector3(0, 0.52f, -0.1f), Vector3.zero, new Vector3(1, 0.95f, 1.2f)));
                    rig.Add("Core", JointMotion.Lens, new Vector3(0, 0.82f, 0));
                    b.Blob(0.18f, 0.2f, 67, Glow, M.T(0, 0.82f, -0.24f));
                    rig.Add("Siphon", JointMotion.Recoil, new Vector3(0, .6f, .22f));
                    b.Tube(new[] { new Vector3(0, 0.6f, 0.22f), new Vector3(0, 0.72f, 0.48f), new Vector3(0, 0.68f, 0.66f) },
                           0.1f, 0.06f, Deep, Matrix4x4.identity, 10);
                    rig.Bind(RigBuilder.Body);
                    Eye(b, new Vector3(0.15f, 0.68f, 0.18f), 0.05f);
                    Eye(b, new Vector3(-0.15f, 0.68f, 0.18f), 0.05f); break;
                case "mod_forger":
                    Legs(rig, 4, 0.42f, 0.42f, Dark);
                    b.Lathe(Prof(0.32f, 0.4f, 0.4f, 0.75f, 0.3f, 1.02f), Main, Matrix4x4.identity, 10);
                    b.Lathe(Prof(.31f, .98f, .31f, 1.05f, .23f, 1.1f), Deep, Matrix4x4.identity, 10);
                    b.Ring(.17f, .027f, Glow, M.T(0, 1.1f, 0), 18, 6);
                    b.Tube(new[] { new Vector3(.28f, .95f, 0), new Vector3(.48f, .95f, 0) }, .09f, .076f, Dark, Matrix4x4.identity);
                    Eye(b, new Vector3(0, 0.72f, 0.34f), 0.13f);
                    rig.Add("Cog", JointMotion.Rotor, new Vector3(.42f, .95f, 0), phase: -92f, axis: Vector3.right);
                    b.Gear(0.24f, 8, 0.1f, Deep, M.TRS(new Vector3(0.42f, 0.95f, 0), new Vector3(0, 90, 0), Vector3.one));
                    rig.Add("ForgeArm", JointMotion.Hammer, new Vector3(-.3f, .9f, 0));
                    b.Tube(new[] { new Vector3(-0.3f, 0.9f, 0), new Vector3(-0.55f, 0.65f, 0.2f), new Vector3(-0.5f, 0.35f, 0.35f) },
                           0.07f, 0.05f, Dark, Matrix4x4.identity, 8);
                    b.Blob(.102f, 0, 34, Deep, M.T(-.55f, .65f, .2f), 6, 8);
                    b.Lathe(Prof(.138f, -.095f, .107f, .032f, .138f, .17f), Deep, M.T(-.5f, .3f, .38f), 8);
                    b.Blob(0.13f, 0.15f, 71, Glow, M.T(-0.5f, 0.3f, 0.38f)); break;
                default:
                    rig.Bind(RigBuilder.Anchor);
                    Roots(b, 5, 0.4f, 0.05f);
                    rig.Bind(RigBuilder.Body);
                    b.Blob(0.3f, 0.2f, (id.GetHashCode() & 63) + 1, Main, M.T(0, 0.6f, 0));
                    Eye(b, new Vector3(0, 0.68f, 0.26f), 0.08f); break;
            }
        }
    }
}
