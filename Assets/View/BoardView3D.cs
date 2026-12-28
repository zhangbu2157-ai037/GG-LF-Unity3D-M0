using System.Collections.Generic;
using UnityEngine;
using GeneGearSim.Canonical;

// 真 3D 战场：地砖盒体、实体骨架与蒙皮、射线拾取、选中高亮。
namespace GeneGearView
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public sealed partial class BoardView3D : MonoBehaviour
    {
        private CanonicalSimulation sim;
        private readonly ViewState view = new ViewState();
        private GameObject[,] tiles;
        private Renderer[,] tileRenderers;
        private readonly Dictionary<int, ModelRig3D> unitModels = new Dictionary<int, ModelRig3D>();
        private readonly Dictionary<int, ModelRig3D> enemyModels = new Dictionary<int, ModelRig3D>();
        private readonly List<ModelRig3D> retiring = new List<ModelRig3D>();
        private readonly List<int> removed = new List<int>();
        public int HoverRow = -1, HoverCol = -1;
        private GameObject cursor3d;
        private GameObject sceneRoot;   // 扩图时平移岸壁，保留原有水面和植被
        private int builtRows = -1, builtCols = -1; // 当前 tiles/装饰对应的棋盘尺寸
        private readonly Dictionary<ModelRig3D, TextMesh> labels = new Dictionary<ModelRig3D, TextMesh>();
        private HealthBars3D health;
        private static Mesh flagstone;
        private readonly SceneDetail3D landscape = new SceneDetail3D();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void BeginSession() => flagstone = null;
        private byte[,] tileStyles;
        private readonly Material[] tileMaterials = new Material[32];
        private bool[,] preview;
        bool crowded;
        int poseFrame;
        readonly HashSet<Vector2Int> shadowCells = new HashSet<Vector2Int>();

        public int MirrorPreview(int r,int c,bool fragment=true) =>
            effects==null ? -1 : sim.PreviewMirror(effects.PreviewPath,r,c,fragment);
        public bool HasMirrorPreview => effects!=null && effects.PreviewPath.Count>0;
        public void SetSpellPreview(List<int[]> cells)
        {
            System.Array.Clear(preview,0,preview.Length);
            if (cells == null || builtRows != sim.Rows || builtCols != sim.Cols) return;
            foreach (var cell in cells) preview[cell[0],cell[1]] = true;
        }
        private Material cursorMat;
        private BattleEffects3D effects;
        public int PickMote(Vector2 point) => PickMote(point,point,false);
        public int PickMote(Vector2 from, Vector2 to, bool touch) =>
            sim.Motes.Count == 0 ? -1 : effects.PickMote(Camera.main,from,to,touch);

        public void SelectSquad(Rect bounds, List<int> ids)
        {
            ids.Clear();
            effects.Squad = ids;
            var camera = Camera.main;
            if (!camera || IsExpanding) return;
            foreach (var u in sim.Units)
            {
                if (!u.Alive || u.Def.MoveSpeed <= 0 || !unitModels.TryGetValue(u.Id,out var model)) continue;
                var center = camera.WorldToScreenPoint(model.transform.TransformPoint(model.PickBounds.center));
                var foot = camera.WorldToScreenPoint(model.transform.position);
                if (center.z > 0 && (bounds.Contains(center) || bounds.Contains(foot))) ids.Add(u.Id);
            }
        }

        public void SetSelection(int id, bool enemy = false, bool pinned = false)
        {
            effects.SelectedId = id;
            effects.SelectedEnemy = enemy;
            effects.Pinned = pinned;
        }

        public bool PickEntity(Vector2 point, out int id, out bool enemy) =>
            PickEntity(point,out id,out enemy,out _);

        public bool PickEntity(Vector2 point, out int id, out bool enemy, out bool projection)
        {
            id = -1;
            enemy = false;
            projection = false;
            var camera = Camera.main;
            if (!camera || IsExpanding) return false;
            var ray = camera.ScreenPointToRay(point);
            float depth = float.PositiveInfinity;
            // Use the model's local mesh bounds, not the padded skin culling box.
            PickNearest(unitModels,ray,ref depth,ref id);
            enemy = PickNearest(enemyModels,ray,ref depth,ref id);
            if (imageModels!=null && PickNearest(imageModels,ray,ref depth,ref id))
            {
                var image = sim.ImageOf(id);
                if (image == null) return false;
                enemy = image.Hostile;
                projection = true;
            }
            if (id >= 0) return true;
            if (!PickTile(point,out int row,out int col)) return false;
            var u = sim.UnitAtCell(row,col);
            if (u != null) { id = u.Id; return true; }
            foreach (var foe in sim.Enemies)
                if (foe.Alive && foe.Row == row && System.Math.Abs(foe.ColF-col) <= .5)
                { id = foe.Id; enemy = true; return true; }
            if (imageModels!=null)
                foreach (var image in sim.Images)
                    if (image.Alive && image.Lane == row && System.Math.Abs(image.Col-col) <= .5)
                    { id = image.SourceId; enemy = image.Hostile; projection = true; return true; }
            return false;
        }

        static bool PickNearest(Dictionary<int,ModelRig3D> models, Ray ray, ref float depth, ref int id)
        {
            bool found = false;
            foreach (var pair in models)
            {
                var rig = pair.Value;
                // Include the mirrored X axis in both the ray origin and direction. Bounds
                // return a distance along a normalized local ray. Compare in world units.
                var inverse=rig.transform.worldToLocalMatrix;
                var direction=inverse.MultiplyVector(ray.direction);
                float units=direction.magnitude;
                if (units<1e-6f) continue;
                var local=new Ray(inverse.MultiplyPoint3x4(ray.origin),direction/units);
                if (!rig.PickBounds.IntersectRay(local,out float hit)) continue;
                float distance = hit / units;
                if (distance >= depth) continue;
                depth = distance;
                id = pair.Key;
                found = true;
            }
            return found;
        }

        // frameCamera=false 时不瞬移相机（阵营选择 X->Y 过渡期间相机由过渡驱动，
        // 否则 FrameCamera 会覆盖过渡起点造成瞬跳）
        public void Init(CanonicalSimulation simulation, bool frameCamera = true)
        {
            sim = simulation;
            FitView(true);
            BuildEnvironment(frameCamera);
            InitAudio();
            BuildTiles();
            BuildCursor();
            effects = new BattleEffects3D(transform,sim,unitModels,enemyModels);
            if (sim.Lab != null || sim.Modern && sim.Slot(Workshop.Mirror)!=null) InitSpatialModels();
            health = new HealthBars3D(transform);
            RefreshTiles();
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
            RenderSettings.fogDensity = 0.028f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientIntensity = 1.0f;

            var lightGo = new GameObject("Sun");
            lightGo.transform.SetParent(transform); // 挂棋盘根，重开随 board 销毁，不累积方向光
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.82f, 0.92f, 0.84f); // 峡谷顶部透下的冷绿光
            PresentationOptions.Illuminate(DisplayBrightness.Read(),light,null);
            lightGo.transform.rotation = Quaternion.Euler(62f, -28f, 0f); // 近垂直入峡谷
            lightGo.transform.position = new Vector3(0f, 30f, 0f); // 方向光位置不影响光照，避免 Gizmo 图标落在棋盘上

            BuildSceneDetail();
        }

        // 战斗场景 Y 的相机位姿（阵营选择 X 与 Y 仅相差此视角变换）
        public void BattleCameraPose(out Vector3 pos, out Quaternion rot)
        {
            float span = Mathf.Max(sim.Rows, sim.Cols);
            var camera = Camera.main;
            float aspect = camera ? camera.aspect : 16f/9;
            // At narrow aspect ratios leave the near-left tile clear of the deployment deck.
            float narrow = Mathf.InverseLerp(1.77f,1.33f,aspect);
            // The bottom row of the final 15 x 15 board is widest in perspective.
            // Give the leftmost unit room for its outline as well as the cell center.
            var focus = Vector3.left * (span*(.078f+.035f*narrow));
            var offset = new Vector3(0f, span * 1.15f, -span * 0.95f);
            pos = focus + offset * Mathf.Max(1f,1.68f/Mathf.Max(.5f,aspect));
            if (sim.Lab != null)
            {
                // The gate plates extend beyond the 5 x 9 board. At ultrawide
                // ratios keep the 16:9 vertical framing between the two HUD strips.
                focus = new Vector3(-.54f-.22f*narrow,0,.5f);
                pos = focus + offset * (1.57f/Mathf.Clamp(aspect,.5f,16f/9f));
            }
            rot = Quaternion.LookRotation(-offset);
        }

        public void ResizeBattleFrame()
        {
            if (IsExpanding) BattleCameraPose(out endCamera,out endRotation);
            else FrameCamera();
        }

        private void FrameCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 pos; Quaternion rot;
            BattleCameraPose(out pos, out rot);
            ApplyView(ref pos,rot);
            cam.transform.position = pos;
            cam.transform.rotation = rot;
        }

        private void BuildSceneDetail()
        {
            sceneRoot = new GameObject("SceneDetail");
            sceneRoot.transform.SetParent(transform);
            landscape.Build(sceneRoot.transform, sim.Rows, sim.Cols);
            MapStone(sceneRoot.transform.Find("PlatformBase"));
            MapStone(sceneRoot.transform.Find("PlatformSkirt"));
        }

        // 扩图保留原地砖、平台、装饰与模型，仅创建新增区域。
        private void RebuildForSize()
        {
            BeginExpansion(builtRows,builtCols);
            BuildTiles();
            HoverRow = HoverCol = -1;
        }

        private void BuildTiles()
        {
            if (!flagstone) flagstone = MeshBuilder.Flagstone();
            var old = tiles;
            var previous = tileRenderers;
            int dr = (sim.Rows-builtRows)/2, dc = (sim.Cols-builtCols)/2;
            builtRows = sim.Rows; builtCols = sim.Cols;
            tiles = new GameObject[sim.Rows, sim.Cols];
            tileRenderers = new Renderer[sim.Rows, sim.Cols];
            tileStyles = new byte[sim.Rows,sim.Cols];
            preview = new bool[sim.Rows,sim.Cols];
            for (int r = 0; r < sim.Rows; r++)
                for (int c = 0; c < sim.Cols; c++)
                {
                    if (old != null && r >= dr && c >= dc &&
                        r-dr < old.GetLength(0) && c-dc < old.GetLength(1))
                    {
                        var kept = old[r-dr,c-dc];
                        tiles[r,c] = kept;
                        tileRenderers[r,c] = previous[r-dr,c-dc];
                        kept.name = "Tile_" + r + "_" + c;
                        var existing = kept.GetComponent<TileMarker>();
                        existing.Row = r;
                        existing.Col = c;
                        continue;
                    }
                    var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tile.name = "Tile_" + r + "_" + c;
                    tile.transform.SetParent(transform);
                    tile.GetComponent<MeshFilter>().sharedMesh = flagstone;
                    int turn = ((r*13+c*7+r*c*5) ^ ((r+c*3)>>1)) & 3;
                    tile.transform.localRotation = Quaternion.Euler(0,turn*90,0);
                    var pos = ViewState.CellToWorld(r, c, sim.Rows, sim.Cols);
                    tile.transform.position = new Vector3(pos.x, -0.08f, pos.z);
                    tile.transform.localScale = new Vector3(0.96f, 0.16f, 0.96f);
                    var marker = tile.AddComponent<TileMarker>();
                    marker.Row = r; marker.Col = c;
                    tileRenderers[r, c] = tile.GetComponent<Renderer>();
                    tileRenderers[r, c].receiveShadows = true;

                    tiles[r, c] = tile;
                    if (old != null) tile.SetActive(false);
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
            float bob = 0.06f + Mathf.Sin(sceneTime * 4f) * 0.025f;
            cursor3d.transform.position = new Vector3(pos.x, bob, pos.z);
            float pulse = 1f + Mathf.Sin(sceneTime * 4f) * 0.04f;
            cursor3d.transform.localScale = new Vector3(pulse, 1f, pulse);
        }

        public void Refresh(float dt, float substep = 0)
        {
            if (sim == null) return;
            if (sim.Rows != builtRows || sim.Cols != builtCols) RebuildForSize();
            sceneTime += dt;
            if (IsExpanding && dt > 0) AdvanceExpansion(dt);
            view.Sync(sim, dt);
            int threshold=PresentationOptions.Tier==0 ? 80 : PresentationOptions.Tier==1 ? 180 : 360;
            crowded=view.Enemies.Count>=(crowded ? threshold*3/4 : threshold);
            if(dt>0) poseFrame++;
            for (int i = retiring.Count - 1; i >= 0; i--)
            {
                var rig = retiring[i];
                var pose = rig.Current;
                pose.Death = Mathf.Min(1f, pose.Death + dt / .38f);
                rig.Sample(pose);
                if (pose.Death < 1f) continue;
                retiring.RemoveAt(i);
                Destroy(rig.gameObject);
            }
            health.Begin(Camera.main);
            if (sim.Lab != null && sim.Lab.FieldReady) effects.BeginMassLabels(Camera.main);
            SyncModels(view.Units, unitModels, false);
            shadowCells.Clear();
            effects.PlaceDetonations();
            SyncModels(view.Enemies, enemyModels, true);
            if (imageModels!=null) SyncSpatialModels();
            health.Flush();
            RefreshTiles();
            RefreshCursor();
            effects.Draw(dt,substep);
            landscape.Animate(sceneTime);
        }

        TextMesh AddStatus(ModelRig3D model)
        {
            var go = new GameObject("Status");
            go.transform.SetParent(transform,false);
            var label = go.AddComponent<TextMesh>();
            label.fontSize = 48;
            label.characterSize = .026f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = Color.white;
            NoShadow(go);
            labels.Add(model,label);
            return label;
        }

        // Quality can change without the mesh switching between high and low detail.
        // Only merge shadows of overlapping ordinary enemies. Selection keeps its own
        // silhouette, and no change here affects visible geometry or picking.
        bool EnemyShadow(EntityViewState s,bool low)
        {
            if (!low) return true;
            if (PresentationOptions.Tier<2) return false;
            if (s.Mass>=3 || s.Marked || s.Variant!=Strain.Base) return true;
            var p=s.SmoothPos;
            return shadowCells.Add(new Vector2Int(Mathf.RoundToInt(p.x*3),Mathf.RoundToInt(p.z*3)));
        }

        private void SyncModels(Dictionary<int, EntityViewState> states,
                                Dictionary<int, ModelRig3D> models, bool isEnemy)
        {
            removed.Clear();
            foreach (var kv in models) if (!states.ContainsKey(kv.Key)) removed.Add(kv.Key);
            foreach (var id in removed)
            {
                var departing = models[id];
                if (labels.TryGetValue(departing, out var label))
                {
                    labels.Remove(departing);
                    Destroy(label.gameObject);
                }
                models.Remove(id);
                bool recalled = false;
                if (!isEnemy)
                    foreach (var u in sim.Bench) if (u.Id == id) { recalled = true; break; }
                if (recalled) Destroy(departing.gameObject);
                else retiring.Add(departing);
            }

            int switches=24;
            int stride=PresentationOptions.Tier==0 ? 4 : PresentationOptions.Tier==1 ? 3 : 2;
            foreach (var kv in states)
            {
                var s = kv.Value;
                bool focus=effects.SelectedId==s.Id && effects.SelectedEnemy==isEnemy;
                bool low=crowded && isEnemy && !focus && s.HeadCount==0;
                if (!models.TryGetValue(kv.Key, out var model))
                {
                    model = ModelFactory3D.BuildRig(s.DefId, s.Faction, isEnemy, s.HeadCount,s.Variant);
                    model.transform.SetParent(transform, false);
                    model.transform.localScale = Vector3.one * s.Scale;
                    models[kv.Key] = model;
                    if (low) model.Detail(s.DefId,s.Variant,true);
                    else AddStatus(model);
                }
                else if (model.Reduced!=low && (focus || switches-- > 0))
                    model.Detail(s.DefId,s.Variant,low);
                if (isEnemy) model.CastShadow(EnemyShadow(s,low));
                model.transform.SetPositionAndRotation(s.SmoothPos, Quaternion.Euler(0f, s.FacingYaw, 0f));
                if (s.HeadCount>0) model.SyncHeads(s);
                // Preserve full-rate motion for selection, attacks, flinches and new arrivals.
                // Position, picking, HP and the simulation always update at their original rates.
                var pose=s.Animation;
                if (!low || (s.Id+poseFrame)%stride==0 || pose.Spawn<1 || model.Current.Spawn<1 ||
                    pose.AttackAge<.25f || pose.HitAge<.16f || Mathf.Abs(pose.Stun-model.Current.Stun)>.01f)
                    model.Sample(pose);
                var head = s.SmoothPos + model.LabelOffset*s.Scale;
                if (sim.Lab != null && sim.Lab.FieldReady)
                    head = effects.ReserveStatus(s.Id,isEnemy,head);
                if (!low || s.HpFrac<.999f || s.ShieldFrac>0 || s.Marked || s.Stunned)
                {
                    health.Add(head,s,s.ShowHand || s.Mass>=3 || focus && s.Mass>0);
                }
                if (!low && effects.SelectedId < 0 && HoverRow >= 0 && HoverCol >= 0 &&
                    (ViewState.CellToWorld(HoverRow,HoverCol,sim.Rows,sim.Cols)-s.TargetPos).sqrMagnitude < .45f)
                {
                    if (!labels.TryGetValue(model,out var text)) text=AddStatus(model);
                    s.ShowingLabel = true;
                    string state = s.StatusText;
                    string caption = s.DisplayName+" "+BattleManual.HealthText(s.Hp,true)+"/"+BattleManual.HealthText(s.MaxHp,true)
                                   + (state.Length > 0 ? "\n"+state : "");
                    if (text.text != caption) text.text = caption;
                    float offset = s.ShieldFrac > 0 ? .29f : .22f;
                    text.transform.SetPositionAndRotation(head + health.Rotation * (Vector3.up*offset),health.Rotation);
                }
                else if (s.ShowingLabel)
                {
                    labels[model].text = "";
                    s.ShowingLabel = false;
                }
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

        private void OnDestroy()
        {
            StopAudio();
            if (imageFriend) Destroy(imageFriend);
            if (imageFoe) Destroy(imageFoe);
            effects?.Dispose();
            health?.Dispose();
            if (cursorMat != null) Destroy(cursorMat);
            foreach (var mat in tileMaterials) if (mat != null) Destroy(mat);
        }

        // Shared material per terrain/hover combination. Never mutate one tile's neighbours.
        private Material TileMaterial(int style, Color color, Color emission)
        {
            if (tileMaterials[style] != null) return tileMaterials[style];
            var mat = SceneDetail3D.StoneMaterial();
            mat.color = color * 1.18f;
            mat.SetColor("_EmissionColor", emission);
            tileMaterials[style] = mat;
            return mat;
        }

        private void RefreshTiles()
        {
            for (int r = 0; r < sim.Rows; r++)
                for (int c = 0; c < sim.Cols; c++)
                {
                    var cell = sim.Cells[r, c];
                    bool hover = r == HoverRow && c == HoverCol;
                    int style = cell.Prion ? 1 : cell.Terrain == WebTerrain.Root ? 2 :
                        cell.Terrain == WebTerrain.Space ? 3 : 4 + ((r+c)&1);
                    if (hover) style += 8;
                    if (preview[r,c]) style += 16;
                    if (!IsExpanding && tileStyles[r,c] == style) continue;
                    Color color; Color emission = Color.black;
                    float height = 0.16f;
                    if (cell.Prion) { color = new Color(0.55f, 0.22f, 0.20f); emission = new Color(0.12f, 0.02f, 0.02f); height = 0.10f; }
                    else if (cell.Terrain == WebTerrain.Root) { color = new Color(0.30f, 0.54f, 0.32f); emission = new Color(0.01f, 0.05f, 0.015f); height = 0.22f; } // 深绿叠加，不荧光
                    else if (cell.Terrain == WebTerrain.Space) { color = new Color(0.44f, 0.36f, 0.64f); emission = new Color(0.04f, 0.02f, 0.10f); height = 0.20f; }
                    else color = (r + c) % 2 == 0 ? new Color(0.64f, 0.66f, 0.62f) : new Color(0.56f, 0.59f, 0.55f); // 暗湿石面
                    if (preview[r,c])
                    {
                        color = Color.Lerp(color,new Color(.2f,.97f,.88f),.64f);
                        emission += new Color(.015f,.19f,.16f);
                    }
                    if (hover) color = Color.Lerp(color, Color.white, .22f);
                    if (tileStyles[r,c] != style)
                    {
                        tileRenderers[r,c].sharedMaterial = TileMaterial(style,color,emission);
                        tileStyles[r,c] = (byte)style;
                    }
                    var t = tiles[r, c].transform;
                    float amount = TileProgress(r,c);
                    if (amount <= 0f) continue;
                    if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                    float width = .96f * Mathf.Lerp(.32f,1f,amount);
                    t.localScale = new Vector3(width, height * amount, width);
                    float top = -.14f * (1f-amount);
                    t.position = new Vector3(t.position.x, top - height * amount * .5f, t.position.z);
                }
        }

        public bool PickTile(Vector2 screenPos, out int row, out int col)
        {
            row = col = -1;
            if (IsExpanding) return false;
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
