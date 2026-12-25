using System.Collections.Generic;
using UnityEngine;
using GeneGearSim.Canonical;

// 真 3D 战场：地砖盒体（地形变色/高度）、实体模型池、射线拾取、选中高亮。
namespace GeneGearView
{
    public sealed class BoardView3D : MonoBehaviour
    {
        private CanonicalSimulation sim;
        private readonly ViewState view = new ViewState();
        private GameObject[,] tiles;
        private Renderer[,] tileRenderers;
        private readonly Dictionary<int, GameObject> unitModels = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> enemyModels = new Dictionary<int, GameObject>();
        public int HoverRow = -1, HoverCol = -1;
        private GameObject cursor3d;
        private GameObject sceneRoot;   // 场景装饰根（扩张时整体重建）
        private int builtRows = -1, builtCols = -1; // 当前 tiles/装饰对应的棋盘尺寸
        private readonly Dictionary<EntityId, GameObject> hpBars = new Dictionary<EntityId, GameObject>();
        private Material cursorMat;

        // frameCamera=false 时不瞬移相机（阵营选择 X->Y 过渡期间相机由过渡驱动，
        // 否则 FrameCamera 会覆盖过渡起点造成瞬跳）
        public void Init(CanonicalSimulation simulation, bool frameCamera = true)
        {
            sim = simulation;
            BuildEnvironment(frameCamera);
            BuildTiles();
            BuildCursor();
        }

        private void BuildEnvironment(bool frameCamera = true)
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
            }
            if (frameCamera) FrameCamera();
            cam.fieldOfView = 42f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.08f, 0.07f); // 阴湿峡谷深色背景
            // 阴湿峡谷氛围：雾 + 顶部透光
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.18f, 0.26f, 0.21f);
            RenderSettings.fogDensity = 0.028f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.32f, 0.26f);
            RenderSettings.ambientEquatorColor = new Color(0.14f, 0.19f, 0.15f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.08f, 0.05f);
            RenderSettings.ambientIntensity = 1.0f;

            var lightGo = new GameObject("Sun");
            lightGo.transform.SetParent(transform); // 挂棋盘根，重开随 board 销毁，不累积方向光
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.88f;
            light.color = new Color(0.82f, 0.92f, 0.84f); // 峡谷顶部透下的冷绿光
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(62f, -28f, 0f); // 近垂直入峡谷
            lightGo.transform.position = new Vector3(0f, 30f, 0f); // 方向光位置不影响光照，避免 Gizmo 图标落在棋盘上

            BuildSceneDetail();
        }

        // 战斗场景 Y 的相机位姿（阵营选择 X 与 Y 仅相差此视角变换）
        public void BattleCameraPose(out Vector3 pos, out Quaternion rot)
        {
            float span = Mathf.Max(sim.Rows, sim.Cols);
            pos = new Vector3(0f, span * 1.15f, -span * 0.95f);
            rot = Quaternion.LookRotation(Vector3.zero - pos);
        }

        private void FrameCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 pos; Quaternion rot;
            BattleCameraPose(out pos, out rot);
            cam.transform.position = pos;
            cam.transform.rotation = rot;
        }

        private void BuildSceneDetail()
        {
            sceneRoot = new GameObject("SceneDetail");
            sceneRoot.transform.SetParent(transform);
            SceneDetail3D.Build(sceneRoot.transform, sim.Rows, sim.Cols);
        }

        // 棋盘扩张（7x7 -> 9x9 -> 11x11）时重建 tiles/材质/场景装饰/相机取景。
        // 实体世界坐标以棋盘中心为原点，扩张偏移与居中抵消，模型/血条/光标不受影响。
        private void RebuildForSize()
        {
            if (tiles != null)
                for (int r = 0; r < tiles.GetLength(0); r++)
                    for (int c = 0; c < tiles.GetLength(1); c++)
                    {
                        if (tileRenderers[r, c] != null && tileRenderers[r, c].sharedMaterial != null)
                            Destroy(tileRenderers[r, c].sharedMaterial);
                        if (tiles[r, c] != null) Destroy(tiles[r, c]);
                    }
            if (sceneRoot != null) Destroy(sceneRoot);
            BuildTiles();
            BuildSceneDetail();
            FrameCamera();
            if (HoverRow >= sim.Rows || HoverCol >= sim.Cols) { HoverRow = -1; HoverCol = -1; }
        }

        private void BuildTiles()
        {
            builtRows = sim.Rows; builtCols = sim.Cols;
            tiles = new GameObject[sim.Rows, sim.Cols];
            tileRenderers = new Renderer[sim.Rows, sim.Cols];
            for (int r = 0; r < sim.Rows; r++)
                for (int c = 0; c < sim.Cols; c++)
                {
                    var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tile.name = "Tile_" + r + "_" + c;
                    tile.transform.SetParent(transform);
                    var pos = ViewState.CellToWorld(r, c, sim.Rows, sim.Cols);
                    tile.transform.position = new Vector3(pos.x, -0.08f, pos.z);
                    tile.transform.localScale = new Vector3(0.96f, 0.16f, 0.96f);
                    var marker = tile.AddComponent<TileMarker>();
                    marker.Row = r; marker.Col = c;
                    tileRenderers[r, c] = tile.GetComponent<Renderer>();
                    tileRenderers[r, c].receiveShadows = true;
                    tileRenderers[r, c].sharedMaterial = SceneDetail3D.StoneMaterial();
                    tiles[r, c] = tile;
                }
        }

        // 浮动 3D 光标：贴在悬停地砖顶面上的发光边框，轻微上下浮动+呼吸缩放
        private void BuildCursor()
        {
            cursor3d = new GameObject("Cursor3D");
            cursor3d.transform.SetParent(transform);
            cursorMat = new Material(Shader.Find("Unlit/Color"));
            cursorMat.color = new Color(0.37f, 0.82f, 0.48f); // 共生绿
            float t = 0.07f, s = 0.52f;
            var edges = new[]
            {
                new Vector3(0f, 0f, s), new Vector3(0f, 0f, -s),
                new Vector3(s, 0f, 0f), new Vector3(-s, 0f, 0f)
            };
            for (int i = 0; i < 4; i++)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.transform.SetParent(cursor3d.transform);
                bar.transform.localPosition = edges[i];
                bar.transform.localScale = i < 2
                    ? new Vector3(1.1f, 0.03f, t)
                    : new Vector3(t, 0.03f, 1.1f);
                Destroy(bar.GetComponent<Collider>());
                bar.GetComponent<Renderer>().sharedMaterial = cursorMat;
                NoShadow(bar);
            }
            // 中心小菱形标记
            var dot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            dot.transform.SetParent(cursor3d.transform);
            dot.transform.localScale = new Vector3(0.14f, 0.03f, 0.14f);
            dot.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            Destroy(dot.GetComponent<Collider>());
            dot.GetComponent<Renderer>().sharedMaterial = cursorMat;
            NoShadow(dot);
            cursor3d.SetActive(false);
        }

        private void RefreshCursor()
        {
            bool show = HoverRow >= 0 && HoverCol >= 0
                        && HoverRow < sim.Rows && HoverCol < sim.Cols;
            cursor3d.SetActive(show);
            if (!show) return;
            var pos = ViewState.CellToWorld(HoverRow, HoverCol, sim.Rows, sim.Cols);
            float bob = 0.06f + Mathf.Sin(Time.time * 4f) * 0.025f;
            cursor3d.transform.position = new Vector3(pos.x, bob, pos.z);
            float pulse = 1f + Mathf.Sin(Time.time * 4f) * 0.04f;
            cursor3d.transform.localScale = new Vector3(pulse, 1f, pulse);
        }

        public void Refresh(float dt)
        {
            if (sim == null) return;
            if (sim.Rows != builtRows || sim.Cols != builtCols) RebuildForSize();
            view.Sync(sim, dt);
            SyncModels(view.Units, unitModels, false);
            SyncModels(view.Enemies, enemyModels, true);
            RefreshTiles();
            RefreshCursor();
            SceneDetail3D.Animate(Time.time);
        }

        private void SyncModels(Dictionary<int, EntityViewState> states,
                                Dictionary<int, GameObject> models, bool isEnemy)
        {
            var dead = new List<int>();
            foreach (var kv in models) if (!states.ContainsKey(kv.Key)) dead.Add(kv.Key);
            foreach (var id in dead)
            {
                GameObject barGo;
                if (hpBars.TryGetValue(models[id].GetEntityId(), out barGo)) Destroy(barGo);
                Destroy(models[id]); models.Remove(id);
            }

            foreach (var kv in states)
            {
                GameObject model;
                if (!models.TryGetValue(kv.Key, out model))
                {
                    model = ModelFactory3D.Build(kv.Value.DefId, kv.Value.Faction, isEnemy);
                    model.transform.SetParent(transform);
                    models[kv.Key] = model;
                }
                model.transform.position = kv.Value.SmoothPos;
                UpdateHpBar(model, kv.Value, isEnemy);
                model.transform.rotation = Quaternion.Euler(0f, kv.Value.FacingYaw, 0f);
                ModelFactory3D.ApplyPose(model, kv.Value.Pose, Time.time + kv.Key);
            }
        }

        // 标签类半透明贴图：不投射/不接收阴影，避免异常黑影
        private static void NoShadow(GameObject go)
        {
            var r = go.GetComponent<Renderer>();
            if (r == null) return;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // 实体头顶血条 + 状态变量文字（占位模型阶段的信息展示）
        private void UpdateHpBar(GameObject model, EntityViewState s, bool isEnemy)
        {
            GameObject barGo;
            Transform bar = hpBars.TryGetValue(model.GetEntityId(), out barGo) ? barGo.transform : null;
            if (bar == null)
            {
                var root = new GameObject("HpBar");
                root.transform.SetParent(transform); // 不挂模型，避免姿态倾斜把标签甩偏
                root.transform.localPosition = model.transform.position + Vector3.up * 1.55f;
                var bg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bg.name = "Bg"; bg.transform.SetParent(root.transform);
                bg.transform.localPosition = Vector3.zero; // SetParent 默认保留世界坐标，必须显式归零
                bg.transform.localScale = new Vector3(0.84f, 0.1f, 0.02f);
                Destroy(bg.GetComponent<Collider>());
                var bgMat = new Material(Shader.Find("Unlit/Color"));
                bgMat.color = new Color(0.08f, 0.09f, 0.1f);
                bg.GetComponent<Renderer>().sharedMaterial = bgMat;
                NoShadow(bg);
                var fg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fg.name = "Fg"; fg.transform.SetParent(root.transform);
                fg.transform.localPosition = new Vector3(0f, 0f, -0.015f);
                Destroy(fg.GetComponent<Collider>());
                NoShadow(fg);
                var textGo = new GameObject("Status");
                textGo.transform.SetParent(root.transform);
                textGo.transform.localPosition = new Vector3(0f, 0.22f, 0f);
                var tm = textGo.AddComponent<TextMesh>();
                tm.fontSize = 48; tm.characterSize = 0.045f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.color = Color.white;
                NoShadow(textGo);
                bar = root.transform;
                hpBars[model.GetEntityId()] = root;
            }
            bar.position = model.transform.position + Vector3.up * 1.55f;
            var fgT = bar.Find("Fg");
            float frac = Mathf.Clamp01(s.HpFrac);
            fgT.localScale = new Vector3(0.8f * frac, 0.07f, 0.02f);
            fgT.localPosition = new Vector3(-0.4f * (1f - frac), 0f, -0.015f);
            var fgMat = fgT.GetComponent<Renderer>().sharedMaterial;
            if (fgMat == null || fgMat.name != "HpFg")
            {
                fgMat = new Material(Shader.Find("Unlit/Color")) { name = "HpFg" };
                fgT.GetComponent<Renderer>().sharedMaterial = fgMat;
            }
            fgMat.color = isEnemy ? new Color(0.88f, 0.35f, 0.31f)
                        : frac > 0.5f ? new Color(0.37f, 0.82f, 0.48f)
                        : frac > 0.25f ? new Color(0.96f, 0.77f, 0.26f)
                        : new Color(0.88f, 0.35f, 0.31f);
            var tm2 = bar.Find("Status").GetComponent<TextMesh>();
            tm2.text = s.DisplayName + " " + s.Hp.ToString("0") + "/" + s.MaxHp.ToString("0")
                     + (s.StatusText.Length > 0 ? "\n" + s.StatusText : "");
            // 血条始终朝向相机（模型本身有朝向，抵消之）
            var cam = Camera.main;
            if (cam != null)
                bar.rotation = Quaternion.LookRotation(bar.position - cam.transform.position);
        }

        private void RefreshTiles()
        {
            for (int r = 0; r < sim.Rows; r++)
                for (int c = 0; c < sim.Cols; c++)
                {
                    var cell = sim.Cells[r, c];
                    Color color; Color emission = Color.black;
                    float height = 0.16f;
                    if (cell.Prion) { color = new Color(0.55f, 0.22f, 0.20f); emission = new Color(0.12f, 0.02f, 0.02f); height = 0.10f; }
                    else if (cell.Terrain == WebTerrain.Root) { color = new Color(0.30f, 0.54f, 0.32f); emission = new Color(0.01f, 0.05f, 0.015f); height = 0.22f; } // 深绿叠加，不荧光
                    else if (cell.Terrain == WebTerrain.Space) { color = new Color(0.44f, 0.36f, 0.64f); emission = new Color(0.04f, 0.02f, 0.10f); height = 0.20f; }
                    else color = (r + c) % 2 == 0 ? new Color(0.64f, 0.66f, 0.62f) : new Color(0.56f, 0.59f, 0.55f); // 暗湿石面
                    if (r == HoverRow && c == HoverCol) color = Color.Lerp(color, Color.white, 0.22f);
                    var mat = tileRenderers[r, c].sharedMaterial; // 每砖独立石纹材质实例
                    mat.color = color;
                    mat.SetColor("_EmissionColor", emission);
                    if (emission != Color.black) mat.EnableKeyword("_EMISSION");
                    else mat.DisableKeyword("_EMISSION");
                    var t = tiles[r, c].transform;
                    t.localScale = new Vector3(0.96f, height, 0.96f);
                    t.position = new Vector3(t.position.x, -height * 0.5f, t.position.z);
                }
        }

        public bool PickTile(Vector2 screenPos, out int row, out int col)
        {
            row = col = -1;
            var cam = Camera.main;
            if (cam == null) return false;
            Ray ray = cam.ScreenPointToRay(screenPos);
            RaycastHit hit;
            if (!Physics.Raycast(ray, out hit, 100f)) return false;
            var marker = hit.collider.GetComponent<TileMarker>();
            if (marker == null) return false;
            row = marker.Row; col = marker.Col;
            return true;
        }
    }

    public sealed class TileMarker : MonoBehaviour
    {
        public int Row, Col;
    }
}
