using System.Collections.Generic;
using UnityEngine;

// 单位模型工厂：每单位独一无二剪影，程序化曲面网格（车削/管线/挤出/噪声团），
// 非简单几何体拼搭。材质语言：共生=有机哑光+发光孢点，方舟=金属装甲+发光条，
// 观测=深色棱面+悬浮环+高亮核心，敌人=锈红有机+暗部。网格/材质全局缓存共享。
// 正式美术资产到位后按 defId 映射替换（见 docs/MODELING-PIPELINE.md）。
namespace GeneGearView
{
    public static class ModelFactory3D
    {
        private const int Main = 0, Deep = 1, Glow = 2, Light = 3, Dark = 4;
        private static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Mesh> spinCache = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Material[]> matCache = new Dictionary<string, Material[]>();
        public static int LastTriCount;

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
            if (matCache.TryGetValue(faction, out mats)) return mats;
            var main = FactionColor(faction);
            bool metal = faction == "human" || faction == "chaos";
            mats = new Material[5];
            mats[Main] = Pbr(main * 0.85f, metal ? 0.75f : 0.05f, metal ? 0.55f : 0.3f);
            mats[Deep] = Pbr(main * 0.32f, metal ? 0.6f : 0.0f, 0.35f);
            var glow = Pbr(main, 0f, 0.9f);
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", main * 1.6f);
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
            var root = new GameObject(isEnemy ? "Enemy3D" : "Unit3D");
            Mesh body;
            if (!meshCache.TryGetValue(defId, out body))
            {
                var b = new MeshBuilder(); var s = new MeshBuilder();
                Recipe(defId, b, s);
                body = b.Build(defId); LastTriCount = b.TriCount + s.TriCount;
                meshCache[defId] = body;
                spinCache[defId] = s.TriCount > 0 ? s.Build(defId + "_spin") : null;
            }
            AddMesh(root, body, Materials(faction), "Body");
            var spin = spinCache[defId];
            if (spin != null) AddMesh(root, spin, Materials(faction), "Spin");
            return root;
        }
        private static GameObject AddMesh(GameObject parent, Mesh mesh, Material[] mats, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform);
            go.transform.localPosition = Vector3.zero;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }

        public static void ApplyPose(GameObject model, Pose pose, float time)
        {
            float lean = pose == Pose.Attack ? 14f : pose == Pose.Wounded ? -16f : Mathf.Sin(time * 2f) * 2.5f;
            float squash = pose == Pose.Wounded ? 0.82f : 1f + Mathf.Sin(time * 2.4f) * 0.015f;
            model.transform.localScale = new Vector3(1f, squash, 1f);
            model.transform.localRotation = Quaternion.Euler(lean, model.transform.localEulerAngles.y, 0f);
            var spin = model.transform.Find("Spin");
            if (spin != null) spin.localRotation = Quaternion.Euler(0f, time * 55f, 0f);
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
        private static void Leaves(MeshBuilder b, int n, float y, float len, float tilt, int mat = Main)
        {
            for (int i = 0; i < n; i++)
                b.Blade(len, len * 0.34f, len * 0.3f, mat,
                        M.TRS(new Vector3(0, y, 0), new Vector3(tilt, i * 360f / n, 0), Vector3.one));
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
        private static void Legs(MeshBuilder b, int n, float spread, float hipY, int mat = Dark)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f + Mathf.PI / n;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                b.Tube(new[] { dir * spread * 0.35f + Vector3.up * hipY,
                               dir * spread + Vector3.up * hipY * 0.55f,
                               dir * spread * 1.05f + Vector3.up * 0.02f },
                       0.045f, 0.03f, mat, Matrix4x4.identity, 7);
            }
        }
        private static void Eye(MeshBuilder b, Vector3 pos, float r, int mat = Glow)
        {
            b.Blob(r, 0.05f, 7, mat, M.TRS(pos, Vector3.zero, new Vector3(1, 1, 0.7f)), 8, 10);
        }
        private static void Tentacles(MeshBuilder b, int n, float y, float len, int mat = Main)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var side = new Vector3(-dir.z, 0, dir.x);
                b.Tube(new[] { dir * 0.16f + Vector3.up * y,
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

        // ---------- 每单位配方（剪影独一无二） ----------
        private static void Recipe(string id, MeshBuilder b, MeshBuilder spin)
        {
            switch (id)
            {
                // ===== 共生：有机曲线 =====
                case "sym_amp":
                    Roots(b, 6, 0.42f, 0.05f); Trunk(b, 0.75f, 0.13f);
                    b.Lathe(Prof(0.02f, 0f, 0.34f, 0.05f, 0.4f, 0.13f, 0.3f, 0.2f), Glow,
                            M.TRS(new Vector3(0, 0.95f, 0), new Vector3(55, 0, 0), Vector3.one));
                    Leaves(b, 8, 0.55f, 0.42f, 65f); break;
                case "sym_converter":
                    Roots(b, 5, 0.4f, 0.05f); Trunk(b, 0.6f, 0.15f);
                    for (int i = 0; i < 3; i++)
                        spin.Blade(0.55f, 0.2f, 0.1f, i == 1 ? Light : Main,
                                   M.TRS(new Vector3(0, 0.85f, 0), new Vector3(0, i * 120f, 0), Vector3.one));
                    Eye(b, new Vector3(0, 0.85f, 0), 0.11f); break;
                case "sym_core":
                    Roots(b, 8, 0.5f, 0.07f); Trunk(b, 0.5f, 0.24f);
                    b.Lathe(Prof(0.3f, 0.45f, 0.42f, 0.75f, 0.3f, 1.05f, 0.38f, 1.3f), Main, Matrix4x4.identity, 20);
                    Eye(b, new Vector3(0, 1.32f, 0), 0.17f);
                    Leaves(b, 6, 0.35f, 0.6f, 80f, Deep); break;
                case "sym_rooter":
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI / 2f + 0.78f;
                        var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        b.Tube(new[] { dir * 0.45f, dir * 0.3f + Vector3.up * 0.5f, Vector3.up * 0.72f },
                               0.07f, 0.05f, Deep, Matrix4x4.identity, 8);
                    }
                    b.Blob(0.2f, 0.25f, 3, Main, M.T(0, 0.78f, 0));
                    Leaves(b, 5, 0.85f, 0.4f, 50f); break;
                case "sprout":
                    Roots(b, 5, 0.36f, 0.04f); Trunk(b, 0.55f, 0.11f);
                    b.Lathe(Prof(0.16f, 0f, 0.2f, 0.22f, 0.13f, 0.45f, 0.05f, 0.58f), Main,
                            M.TRS(new Vector3(0, 0.6f, 0), new Vector3(38, 0, 0), Vector3.one));
                    Eye(b, new Vector3(0, 1.02f, 0.3f), 0.07f);
                    Leaves(b, 4, 0.4f, 0.36f, 70f); break;
                case "devourer":
                    Roots(b, 6, 0.44f, 0.06f); Trunk(b, 0.45f, 0.16f);
                    b.Blob(0.34f, 0.18f, 5, Main, M.TRS(new Vector3(0, 0.72f, 0), Vector3.zero, new Vector3(1, 0.85f, 1.15f)));
                    b.Blade(0.55f, 0.34f, -0.25f, Light, M.TRS(new Vector3(0, 0.92f, 0.18f), new Vector3(-58, 0, 0), Vector3.one));
                    Teeth(b, 0.78f, 0.36f, 0.11f);
                    Eye(b, new Vector3(0, 0.66f, 0.3f), 0.09f); break;
                case "wood_wall":
                    b.Lathe(Prof(0.46f, 0f, 0.42f, 0.5f, 0.44f, 0.95f, 0.4f, 1.05f), Deep, Matrix4x4.identity, 22);
                    b.Lathe(Prof(0.38f, 1.05f, 0.26f, 1.1f, 0.12f, 1.13f, 0.01f, 1.14f), Light, Matrix4x4.identity, 22);
                    Roots(b, 7, 0.52f, 0.07f);
                    Leaves(b, 3, 1.1f, 0.34f, 55f); break;
                case "weaver":
                    Roots(b, 6, 0.46f, 0.05f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i / 6f * Mathf.PI * 2f;
                        var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        b.Tube(new[] { dir * 0.1f + Vector3.up * 0.3f, dir * 0.44f + Vector3.up * 1.05f },
                               0.035f, 0.02f, Deep, Matrix4x4.identity, 7);
                    }
                    spin.Ring(0.4f, 0.022f, Glow, M.T(0, 0.95f, 0));
                    spin.Ring(0.26f, 0.018f, Main, M.T(0, 0.78f, 0));
                    b.Blob(0.17f, 0.2f, 9, Main, M.T(0, 0.45f, 0)); break;
                case "multi_shooter":
                    Roots(b, 6, 0.42f, 0.05f); Trunk(b, 0.5f, 0.14f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (i - 2) * 0.55f;
                        var top = new Vector3(Mathf.Sin(a) * 0.42f, 0.95f - Mathf.Abs(i - 2) * 0.09f, 0.12f);
                        b.Tube(new[] { new Vector3(0, 0.45f, 0), top * 0.6f + Vector3.up * 0.25f, top },
                               0.045f, 0.035f, Deep, Matrix4x4.identity, 7);
                        b.Lathe(Prof(0.1f, 0f, 0.13f, 0.14f, 0.06f, 0.3f), Main,
                                M.TRS(top, new Vector3(45, (i - 2) * 18f, 0), Vector3.one), 12);
                        Eye(b, top + new Vector3(Mathf.Sin(a) * 0.1f, 0.16f, 0.14f), 0.045f);
                    }
                    break;
                case "spore_reclaimer":
                    Legs(b, 6, 0.4f, 0.3f, Deep);
                    b.Blob(0.3f, 0.22f, 11, Main, M.TRS(new Vector3(0, 0.48f, -0.08f), Vector3.zero, new Vector3(1, 0.9f, 1.25f)));
                    b.Blob(0.2f, 0.3f, 13, Glow, M.T(0, 0.78f, -0.22f));
                    b.Tube(new[] { new Vector3(0, 0.5f, 0.3f), new Vector3(0, 0.42f, 0.52f), new Vector3(0, 0.3f, 0.62f) },
                           0.09f, 0.13f, Deep, Matrix4x4.identity, 10);
                    Eye(b, new Vector3(0.14f, 0.62f, 0.24f), 0.05f);
                    Eye(b, new Vector3(-0.14f, 0.62f, 0.24f), 0.05f); break;

                // ===== 方舟：机械装甲 =====
                case "ark_oil":
                    b.Lathe(Prof(0.42f, 0f, 0.38f, 0.18f, 0.3f, 0.3f), Dark, Matrix4x4.identity, 8);
                    b.Tube(new[] { new Vector3(0, 0.25f, -0.3f), new Vector3(0, 1.0f, -0.1f) }, 0.07f, 0.05f, Main, Matrix4x4.identity, 8);
                    b.Tube(new[] { new Vector3(0, 1.02f, -0.42f), new Vector3(0, 0.92f, 0.38f) }, 0.06f, 0.09f, Main, Matrix4x4.identity, 8);
                    b.Tube(new[] { new Vector3(0, 0.92f, 0.38f), new Vector3(0, 0.3f, 0.38f) }, 0.035f, 0.035f, Glow, Matrix4x4.identity, 8);
                    b.Lathe(Prof(0.16f, 0.18f, 0.18f, 0.55f, 0.1f, 0.62f), Deep, M.T(0.28f, 0, -0.25f), 12); break;
                case "ark_accel":
                    b.Lathe(Prof(0.4f, 0f, 0.34f, 0.25f, 0.22f, 0.5f), Dark, Matrix4x4.identity, 8);
                    spin.Ring(0.34f, 0.05f, Main, M.TRS(new Vector3(0, 0.85f, 0), new Vector3(90, 0, 0), Vector3.one));
                    spin.Ring(0.24f, 0.04f, Glow, M.TRS(new Vector3(0, 0.85f, 0), new Vector3(90, 0, 0), Vector3.one));
                    Eye(b, new Vector3(0, 0.85f, 0), 0.1f); break;
                case "ark_amp":
                    b.Lathe(Prof(0.42f, 0f, 0.36f, 0.2f, 0.2f, 0.35f), Dark, Matrix4x4.identity, 8);
                    for (int i = 0; i < 4; i++)
                        b.Ring(0.3f - i * 0.035f, 0.045f, i % 2 == 0 ? Main : Glow, M.T(0, 0.45f + i * 0.2f, 0), 22, 8);
                    b.Tube(new[] { new Vector3(0, 0.35f, 0), new Vector3(0, 1.35f, 0) }, 0.05f, 0.02f, Dark, Matrix4x4.identity, 8);
                    Eye(b, new Vector3(0, 1.42f, 0), 0.09f); break;
                case "ark_guard":
                    b.Lathe(Prof(0.44f, 0f, 0.4f, 0.22f, 0.28f, 0.4f), Dark, Matrix4x4.identity, 8);
                    ArmorShell(b, 0.36f, 0.55f);
                    spin.Ring(0.44f, 0.03f, Glow, M.TRS(new Vector3(0, 0.62f, 0), new Vector3(18, 0, 0), Vector3.one));
                    Eye(b, new Vector3(0, 0.95f, 0), 0.12f); break;
                case "ark_infantry":
                    Legs(b, 2, 0.24f, 0.42f);
                    b.Lathe(Prof(0.2f, 0.42f, 0.27f, 0.68f, 0.22f, 0.92f, 0.12f, 1.0f), Main, Matrix4x4.identity, 10);
                    ArmorShell(b, 0.26f, 0.78f, Light);
                    Eye(b, new Vector3(0, 0.88f, 0.2f), 0.06f);
                    Barrel(b, new Vector3(0.24f, 0.78f, 0.1f), new Vector3(0.24f, 0.82f, 0.62f), 0.045f);
                    b.Tube(new[] { new Vector3(-0.2f, 0.95f, -0.1f), new Vector3(-0.3f, 1.3f, -0.16f) },
                           0.02f, 0.008f, Dark, Matrix4x4.identity, 6); break;
                case "ark_wall":
                    b.Extrude(new[] { new Vector2(-0.46f, 0f), new Vector2(0.46f, 0f), new Vector2(0.4f, 0.95f),
                                      new Vector2(0.18f, 1.12f), new Vector2(-0.18f, 1.12f), new Vector2(-0.4f, 0.95f) },
                              0.22f, Main, Matrix4x4.identity);
                    for (int i = -1; i <= 1; i++)
                        b.Tube(new[] { new Vector3(i * 0.26f, 0.15f, 0.13f), new Vector3(i * 0.26f, 0.95f, 0.13f) },
                               0.03f, 0.03f, Glow, Matrix4x4.identity, 8);
                    b.Ring(0.16f, 0.03f, Glow, M.TRS(new Vector3(0, 0.62f, 0.14f), Vector3.zero, Vector3.one), 20, 6); break;
                case "ark_sniper":
                    Legs(b, 3, 0.34f, 0.4f);
                    b.Lathe(Prof(0.17f, 0.4f, 0.23f, 0.66f, 0.15f, 0.9f), Main, Matrix4x4.identity, 10);
                    Eye(b, new Vector3(0.1f, 0.84f, 0.14f), 0.05f);
                    Barrel(b, new Vector3(0, 0.8f, 0.1f), new Vector3(0, 0.88f, 0.95f), 0.035f);
                    b.Lathe(Prof(0.05f, 0f, 0.06f, 0.16f, 0.04f, 0.22f), Dark,
                            M.TRS(new Vector3(0, 0.94f, 0.35f), new Vector3(90, 0, 0), Vector3.one), 10); break;
                case "ark_rad":
                    Legs(b, 4, 0.36f, 0.45f);
                    b.Lathe(Prof(0.18f, 0.45f, 0.26f, 0.7f, 0.16f, 0.88f), Main, Matrix4x4.identity, 10);
                    spin.Lathe(Prof(0.42f, 0f, 0.46f, 0.07f, 0.2f, 0.16f, 0.02f, 0.2f), Light, M.T(0, 0.98f, 0), 24);
                    Eye(b, new Vector3(0, 0.78f, 0.2f), 0.07f); break;
                case "ark_shieldman":
                    Legs(b, 2, 0.26f, 0.42f);
                    b.Lathe(Prof(0.2f, 0.42f, 0.27f, 0.7f, 0.18f, 0.95f), Deep, Matrix4x4.identity, 10);
                    b.Extrude(new[] { new Vector2(-0.4f, 0.08f), new Vector2(0.4f, 0.08f), new Vector2(0.44f, 0.75f),
                                      new Vector2(0.3f, 1.18f), new Vector2(-0.3f, 1.18f), new Vector2(-0.44f, 0.75f) },
                              0.1f, Main, M.T(0, 0, 0.3f));
                    b.Ring(0.2f, 0.035f, Glow, M.TRS(new Vector3(0, 0.68f, 0.37f), Vector3.zero, Vector3.one), 22, 6);
                    Eye(b, new Vector3(0, 0.92f, 0.16f), 0.05f); break;
                case "arc_scatterer":
                    Legs(b, 2, 0.24f, 0.42f);
                    b.Lathe(Prof(0.19f, 0.42f, 0.26f, 0.68f, 0.17f, 0.92f), Main, Matrix4x4.identity, 10);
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
                    b.Lathe(Prof(0.4f, 0f, 0.34f, 0.16f, 0.2f, 0.28f), Dark, Matrix4x4.identity, 6);
                    spin.Extrude(new[] { new Vector2(0, 0.42f), new Vector2(0.24f, 0f), new Vector2(0, -0.42f), new Vector2(-0.24f, 0f) },
                                 0.24f, Main, M.T(0, 0.85f, 0));
                    Eye(b, new Vector3(0, 0.85f, 0.14f), 0.08f); break;
                case "protocol_tower":
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI / 2f + 0.78f;
                        var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        b.Tube(new[] { dir * 0.4f, dir * 0.3f + Vector3.up * 0.7f, dir * 0.16f + Vector3.up * 1.15f },
                               0.055f, 0.04f, Deep, Matrix4x4.identity, 8);
                    }
                    spin.Ring(0.3f, 0.04f, Main, M.TRS(new Vector3(0, 0.95f, 0), new Vector3(90, 0, 0), Vector3.one));
                    Eye(b, new Vector3(0, 0.95f, 0), 0.11f); break;
                case "curvature_amp":
                    b.Lathe(Prof(0.42f, 0f, 0.34f, 0.2f, 0.18f, 0.34f), Dark, Matrix4x4.identity, 6);
                    spin.Ring(0.38f, 0.045f, Main, M.TRS(new Vector3(0, 0.8f, 0), new Vector3(65, 0, 20), Vector3.one));
                    spin.Ring(0.28f, 0.035f, Glow, M.TRS(new Vector3(0, 0.8f, 0), new Vector3(115, 0, -20), Vector3.one));
                    Eye(b, new Vector3(0, 0.8f, 0), 0.1f); break;
                case "gravity_controller":
                    b.Lathe(Prof(0.44f, 0f, 0.38f, 0.18f, 0.24f, 0.3f), Dark, Matrix4x4.identity, 6);
                    b.Lathe(Prof(0.42f, 1.05f, 0.3f, 0.78f, 0.13f, 0.55f, 0.2f, 0.42f), Main, Matrix4x4.identity, 20);
                    spin.Ring(0.34f, 0.03f, Glow, M.T(0, 1.0f, 0));
                    Eye(b, new Vector3(0, 0.5f, 0), 0.09f); break;
                case "observer":
                    b.Lathe(Prof(0.3f, 0f, 0.24f, 0.14f, 0.12f, 0.26f), Dark, Matrix4x4.identity, 6);
                    b.Blob(0.24f, 0.06f, 21, Light, M.TRS(new Vector3(0, 0.78f, 0), Vector3.zero, new Vector3(1.15f, 0.85f, 0.9f)));
                    Eye(b, new Vector3(0, 0.78f, 0.18f), 0.11f);
                    spin.Ring(0.36f, 0.025f, Main, M.TRS(new Vector3(0, 0.78f, 0), new Vector3(78, 0, 0), Vector3.one)); break;
                case "gravity_well":
                    b.Lathe(Prof(0.3f, 0f, 0.24f, 0.14f, 0.12f, 0.3f), Dark, Matrix4x4.identity, 6);
                    for (int i = 0; i < 3; i++)
                        spin.Ring(0.16f + i * 0.13f, 0.028f, i == 1 ? Glow : Main,
                                  M.T(0, 0.72f + (i % 2) * 0.07f, 0), 26, 7);
                    Eye(b, new Vector3(0, 0.78f, 0), 0.09f); break;
                case "chrono_anchor":
                    b.Lathe(Prof(0.34f, 0f, 0.28f, 0.14f, 0.14f, 0.26f), Dark, Matrix4x4.identity, 6);
                    b.Lathe(Prof(0.26f, 1.15f, 0.24f, 0.95f, 0.07f, 0.72f, 0.24f, 0.48f, 0.26f, 0.3f),
                            Light, Matrix4x4.identity, 16);
                    spin.Ring(0.34f, 0.03f, Main, M.TRS(new Vector3(0, 0.72f, 0), new Vector3(90, 0, 0), Vector3.one));
                    Eye(b, new Vector3(0, 0.72f, 0), 0.08f); break;
                case "overclock":
                    b.Lathe(Prof(0.32f, 0f, 0.26f, 0.14f, 0.13f, 0.28f), Dark, Matrix4x4.identity, 6);
                    spin.Extrude(new[] { new Vector2(0, 0.5f), new Vector2(0.3f, 0.12f), new Vector2(0.18f, -0.38f),
                                         new Vector2(-0.18f, -0.38f), new Vector2(-0.3f, 0.12f) },
                                 0.3f, Main, M.T(0, 0.85f, 0));
                    Eye(b, new Vector3(0, 0.9f, 0.17f), 0.09f);
                    b.Ring(0.42f, 0.025f, Glow, M.TRS(new Vector3(0, 0.85f, 0), new Vector3(25, 0, 35), Vector3.one)); break;
                case "phase_anchor":
                    b.Extrude(new[] { new Vector2(-0.42f, 0f), new Vector2(-0.3f, 0f), new Vector2(-0.3f, 1.1f), new Vector2(-0.42f, 1.1f) },
                              0.16f, Deep, Matrix4x4.identity);
                    b.Extrude(new[] { new Vector2(0.3f, 0f), new Vector2(0.42f, 0f), new Vector2(0.42f, 1.1f), new Vector2(0.3f, 1.1f) },
                              0.16f, Deep, Matrix4x4.identity);
                    b.Extrude(new[] { new Vector2(-0.42f, 1.02f), new Vector2(0.42f, 1.02f), new Vector2(0.34f, 1.2f), new Vector2(-0.34f, 1.2f) },
                              0.16f, Main, Matrix4x4.identity);
                    b.Lathe(Prof(0.26f, 0.25f, 0.28f, 0.55f, 0.26f, 0.85f), Glow,
                            M.TRS(Vector3.zero, Vector3.zero, new Vector3(1, 1, 0.18f)), 18);
                    break;

                // ===== 混沌建筑 =====
                case "chaos_infinite_energy":
                    b.Lathe(Prof(0.42f, 0f, 0.34f, 0.22f, 0.2f, 0.38f), Dark, Matrix4x4.identity, 8);
                    spin.Ring(0.34f, 0.06f, Main, M.TRS(new Vector3(0, 0.85f, 0), new Vector3(70, 0, 30), Vector3.one));
                    spin.Ring(0.34f, 0.06f, Glow, M.TRS(new Vector3(0, 0.85f, 0), new Vector3(110, 0, -30), Vector3.one));
                    Eye(b, new Vector3(0, 0.85f, 0), 0.11f); break;
                case "chaos_singularity_device":
                    b.Lathe(Prof(0.44f, 0f, 0.36f, 0.2f, 0.22f, 0.36f), Dark, Matrix4x4.identity, 8);
                    b.Blob(0.19f, 0.03f, 31, Dark, M.T(0, 0.82f, 0));
                    spin.Ring(0.42f, 0.035f, Glow, M.TRS(new Vector3(0, 0.82f, 0), new Vector3(14, 0, 8), Vector3.one), 34, 7);
                    spin.Ring(0.3f, 0.028f, Main, M.TRS(new Vector3(0, 0.82f, 0), new Vector3(-10, 0, -14), Vector3.one), 30, 7); break;
                case "chaos_curvature_collector":
                    b.Lathe(Prof(0.4f, 0f, 0.32f, 0.2f, 0.18f, 0.36f), Dark, Matrix4x4.identity, 8);
                    for (int i = 0; i < 3; i++)
                        b.Blade(0.85f, 0.3f, 0.35f, Main,
                                M.TRS(new Vector3(0, 0.4f, 0), new Vector3(32, i * 120f, 0), Vector3.one));
                    Eye(b, new Vector3(0, 0.62f, 0), 0.12f); break;

                // ===== 敌人 =====
                case "crawler":
                    Legs(b, 8, 0.42f, 0.26f, Deep);
                    b.Blob(0.3f, 0.3f, 41, Main, M.TRS(new Vector3(0, 0.34f, 0), Vector3.zero, new Vector3(1, 0.75f, 1.3f)));
                    for (int i = 0; i < 5; i++)
                        b.Tube(new[] { new Vector3(0, 0.5f, 0.28f - i * 0.14f), new Vector3(0, 0.72f, 0.22f - i * 0.14f) },
                               0.035f, 0.005f, Dark, Matrix4x4.identity, 6);
                    Eye(b, new Vector3(0.13f, 0.42f, 0.34f), 0.05f);
                    Eye(b, new Vector3(-0.13f, 0.42f, 0.34f), 0.05f); break;
                case "biter":
                    b.Blob(0.3f, 0.22f, 43, Main, M.T(0, 0.52f, 0));
                    Tentacles(b, 9, 0.55f, 0.52f, Deep);
                    Eye(b, new Vector3(0, 0.58f, 0.26f), 0.1f);
                    for (int i = -1; i <= 1; i++)
                        b.Tube(new[] { new Vector3(i * 0.1f, 0.42f, 0.3f), new Vector3(i * 0.12f, 0.24f, 0.38f) },
                               0.03f, 0.004f, Light, Matrix4x4.identity, 6); break;
                case "gearhost":
                    Legs(b, 4, 0.42f, 0.4f, Dark);
                    spin.Gear(0.42f, 9, 0.18f, Main, M.TRS(new Vector3(0, 0.72f, 0), Vector3.zero, Vector3.one));
                    b.Blob(0.22f, 0.25f, 47, Deep, M.T(0, 0.72f, 0.12f));
                    Eye(b, new Vector3(0, 0.78f, 0.32f), 0.08f);
                    Tentacles(b, 5, 0.5f, 0.5f, Deep); break;
                case "blightlord":
                    Roots(b, 7, 0.5f, 0.08f, Deep);
                    b.Blob(0.38f, 0.32f, 53, Main, M.TRS(new Vector3(0, 0.62f, 0), Vector3.zero, new Vector3(1.05f, 1, 1.1f)));
                    b.Blade(0.6f, 0.4f, -0.3f, Deep, M.TRS(new Vector3(0, 0.95f, 0.2f), new Vector3(-62, 0, 0), Vector3.one));
                    Teeth(b, 0.7f, 0.42f, 0.13f);
                    Eye(b, new Vector3(0.2f, 0.85f, 0.3f), 0.06f);
                    Eye(b, new Vector3(-0.2f, 0.85f, 0.3f), 0.06f); break;
                case "wallbreaker":
                    Legs(b, 4, 0.44f, 0.42f, Dark);
                    b.Lathe(Prof(0.3f, 0.4f, 0.38f, 0.72f, 0.28f, 1.0f), Main, Matrix4x4.identity, 10);
                    ArmorShell(b, 0.36f, 0.85f, Deep);
                    b.Extrude(new[] { new Vector2(-0.3f, 0.45f), new Vector2(0.3f, 0.45f), new Vector2(0.2f, 0.95f), new Vector2(-0.2f, 0.95f) },
                              0.34f, Dark, M.T(0, 0, 0.42f));
                    b.Blade(0.7f, 0.16f, 0.1f, Light, M.TRS(new Vector3(0, 1.0f, -0.1f), new Vector3(-24, 0, 0), Vector3.one));
                    Eye(b, new Vector3(0, 0.92f, 0.3f), 0.06f); break;
                case "silencer":
                    b.Lathe(Prof(0.42f, 0f, 0.34f, 0.4f, 0.24f, 0.85f, 0.2f, 1.15f, 0.05f, 1.3f),
                            Deep, Matrix4x4.identity, 18);
                    b.Blob(0.17f, 0.08f, 59, Light, M.TRS(new Vector3(0, 1.08f, 0.05f), Vector3.zero, new Vector3(0.9f, 1.15f, 0.9f)));
                    spin.Ring(0.3f, 0.025f, Main, M.TRS(new Vector3(0, 1.28f, 0), new Vector3(12, 0, 0), Vector3.one));
                    Tentacles(b, 6, 0.35f, 0.5f, Deep); break;
                case "acid_spitter":
                    Legs(b, 6, 0.4f, 0.3f, Deep);
                    b.Blob(0.32f, 0.28f, 61, Main, M.TRS(new Vector3(0, 0.52f, -0.1f), Vector3.zero, new Vector3(1, 0.95f, 1.2f)));
                    b.Blob(0.18f, 0.2f, 67, Glow, M.T(0, 0.82f, -0.24f));
                    b.Tube(new[] { new Vector3(0, 0.6f, 0.22f), new Vector3(0, 0.72f, 0.48f), new Vector3(0, 0.68f, 0.66f) },
                           0.1f, 0.06f, Deep, Matrix4x4.identity, 10);
                    Eye(b, new Vector3(0.15f, 0.68f, 0.18f), 0.05f);
                    Eye(b, new Vector3(-0.15f, 0.68f, 0.18f), 0.05f); break;
                case "mod_forger":
                    Legs(b, 4, 0.42f, 0.42f, Dark);
                    b.Lathe(Prof(0.32f, 0.4f, 0.4f, 0.75f, 0.3f, 1.02f), Main, Matrix4x4.identity, 10);
                    Eye(b, new Vector3(0, 0.72f, 0.34f), 0.13f);
                    spin.Gear(0.24f, 8, 0.1f, Deep, M.TRS(new Vector3(0.42f, 0.95f, 0), new Vector3(0, 90, 0), Vector3.one));
                    b.Tube(new[] { new Vector3(-0.3f, 0.9f, 0), new Vector3(-0.55f, 0.65f, 0.2f), new Vector3(-0.5f, 0.35f, 0.35f) },
                           0.07f, 0.05f, Dark, Matrix4x4.identity, 8);
                    b.Blob(0.13f, 0.15f, 71, Glow, M.T(-0.5f, 0.3f, 0.38f)); break;
                default:
                    Roots(b, 5, 0.4f, 0.05f);
                    b.Blob(0.3f, 0.2f, (id.GetHashCode() & 63) + 1, Main, M.T(0, 0.6f, 0));
                    Eye(b, new Vector3(0, 0.68f, 0.26f), 0.08f); break;
            }
        }
    }
}
