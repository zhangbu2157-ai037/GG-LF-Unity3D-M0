using UnityEngine;
using UnityEngine.UIElements;
using GeneGearSim;
using GeneGearSim.Canonical;
using GeneGearView;

// GG-LF-Unity3D-M0 最小验证入口：Canonical 模拟 + 真 3D 表现 + 最小 UI Toolkit。
// 验证目标：3D 地砖/模型/射线部署/姿态切换闭环，移动端可支持（指针事件统一）。
public sealed class GameBootstrap : MonoBehaviour
{
    private CanonicalSimulation sim;
    private BoardView3D board;
    private float acc;
    private string selectedCard;
    private Label hud;
    private Label status;
    private ScrollView cardRail;
    private string selectedCategory = "build";
    private readonly System.Collections.Generic.Dictionary<string, Button> categoryButtons =
        new System.Collections.Generic.Dictionary<string, Button>();
    private Image minimapImage;
    // D 区卡牌按键引用：只更新样式/文字，不重建列表（防闪烁/滚动重置）
    private sealed class CardButtonRefs { public Button Btn; public VisualElement Icon; public Label Label; }
    private readonly System.Collections.Generic.Dictionary<string, CardButtonRefs> cardButtons =
        new System.Collections.Generic.Dictionary<string, CardButtonRefs>();
    private Texture2D minimapTex;
    private VisualElement settlePanel;
    private Label settleText;
    private VisualElement areaA;
    private Label selectHint;

    // ===== 阵营选择界面 X / 战斗场景 Y：同场景仅视角变换 =====
    private enum UiScreen { Select, Battle }
    private UiScreen screen = UiScreen.Select;
    private string currentFaction = "plant";
    private bool battleStarted; // 开局背景对局不算已开始，首次点选同阵营仍新开
    private FactionWall3D factionWall;
    private bool transitioning;
    private float transitionT;
    private Vector3 camFromPos, camToPos;
    private Quaternion camFromRot, camToRot;
    private float battleUiFrom, battleUiTo; // 战斗 UI（A 区/HUD/状态栏）不透明度渐变
    private const float TransitionSeconds = 1.2f;

    // 解锁状态占位：共生/方舟/观测默认解锁，混沌锁定。
    // TODO: 接实验室进度存档（TitleProgress/CanonicalSaveSystem 移植后替换此处）。
    private static bool IsFactionUnlocked(string factionId)
    {
        return factionId != "chaos";
    }

    private void Start()
    {
        NewGame("plant"); // 战斗场景作背景，先建好再切到选择视角
        BuildUi();
        var wallGo = new GameObject("FactionWall3D");
        factionWall = wallGo.AddComponent<FactionWall3D>();
        factionWall.Build(IsFactionUnlocked);
        // 开局停在阵营选择界面 X（瞬时就位，无过渡）
        screen = UiScreen.Select;
        Vector3 pos; Quaternion rot;
        FactionWall3D.SelectCameraPose(Camera.main, out pos, out rot);
        if (Camera.main != null)
        {
            Camera.main.transform.position = pos;
            Camera.main.transform.rotation = rot;
        }
        ApplyBattleUiOpacity(0f);
    }

    // X -> Y：相机缓动到战斗视角，A 区 UI 渐变显示。
    // 点同一阵营且对局未结束 = 继续原对局（不重开）；不同阵营或已结算 = 新开。
    private void EnterBattle(string faction)
    {
        bool resume = battleStarted && faction == currentFaction && sim != null && board != null
                      && (sim.Phase == SimPhase.Prep || sim.Phase == SimPhase.Wave);
        currentFaction = faction;
        // 新开时不抢相机：过渡起点保留选择视角 X，由 BeginTransition 记录后缓动到 Y
        if (!resume) NewGame(faction, frameCamera: false);
        battleStarted = true;
        screen = UiScreen.Battle;
        Vector3 pos; Quaternion rot;
        board.BattleCameraPose(out pos, out rot);
        BeginTransition(pos, rot, 1f);
        if (status != null) status.text = resume
            ? "继续【" + GameData.Faction(faction).Name + "】对局"
            : "已选择【" + GameData.Faction(faction).Name + "】，选卡后点击 3D 地砖部署";
    }

    // Y -> X：返回阵营选择，相机缓动对准左侧石墙，A 区 UI 渐变隐藏（对局暂停）
    private void EnterSelect()
    {
        if (screen == UiScreen.Select || transitioning) return;
        screen = UiScreen.Select;
        if (settlePanel != null) settlePanel.style.display = DisplayStyle.None;
        Vector3 pos; Quaternion rot;
        FactionWall3D.SelectCameraPose(Camera.main, out pos, out rot);
        BeginTransition(pos, rot, 0f);
    }

    private void BeginTransition(Vector3 toPos, Quaternion toRot, float battleUiTarget)
    {
        var cam = Camera.main;
        if (cam == null) { ApplyBattleUiOpacity(battleUiTarget); return; }
        camFromPos = cam.transform.position;
        camFromRot = cam.transform.rotation;
        camToPos = toPos;
        camToRot = toRot;
        battleUiFrom = areaA != null ? areaA.style.opacity.value : 1f;
        battleUiTo = battleUiTarget;
        transitionT = 0f;
        transitioning = true;
        if (board != null) { board.HoverRow = -1; board.HoverCol = -1; }
    }

    private void UpdateTransition(float dt)
    {
        if (!transitioning) return;
        transitionT += dt / TransitionSeconds;
        float t = Mathf.Clamp01(transitionT);
        float e = t * t * (3f - 2f * t); // smoothstep 缓动
        var cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = Vector3.Lerp(camFromPos, camToPos, e);
            cam.transform.rotation = Quaternion.Slerp(camFromRot, camToRot, e);
        }
        ApplyBattleUiOpacity(Mathf.Lerp(battleUiFrom, battleUiTo, e));
        if (t >= 1f) transitioning = false;
    }

    private void ApplyBattleUiOpacity(float opacity)
    {
        if (areaA != null)
        {
            areaA.style.opacity = opacity;
            areaA.pickingMode = opacity > 0.05f ? PickingMode.Position : PickingMode.Ignore;
        }
        if (hud != null) hud.style.opacity = opacity;
        if (status != null) status.style.opacity = opacity;
        if (selectHint != null)
        {
            selectHint.style.opacity = 1f - opacity;
            selectHint.pickingMode = PickingMode.Ignore;
        }
    }

    private void NewGame(string faction, bool frameCamera = true)
    {
        currentFaction = faction;
        sim = new CanonicalSimulation(faction, 42u);
        selectedCategory = GameData.Categories[0].Id;
        selectedCard = FirstCardInCategory(selectedCategory);
        if (board != null) Destroy(board.gameObject);
        var go = new GameObject("BoardView3D");
        board = go.AddComponent<BoardView3D>();
        board.Init(sim, frameCamera);
        acc = 0f;
        if (settlePanel != null) settlePanel.style.display = DisplayStyle.None;
        RefreshCards();
    }

    private void Update()
    {
        if (sim == null || board == null) return;
        if (Input.GetKeyDown(KeyCode.F1))
        {
            // 诊断：转储场景全部渲染对象（名称/世界坐标/缩放/材质色），定位异常白条
            var sb = new System.Text.StringBuilder();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.gameObject.name.StartsWith("Tile_")) continue;
                var m = r.sharedMaterial;
                sb.AppendLine(r.gameObject.name + " parent=" + (r.transform.parent != null ? r.transform.parent.name : "-") + " pos=" + r.transform.position.ToString("F2")
                    + " scale=" + r.transform.lossyScale.ToString("F2")
                    + " mat=" + (m != null ? m.name + " " + m.color.ToString() : "null"));
            }
            Debug.Log(sb.ToString());
            if (status != null) status.text = "已转储渲染对象到 Console（F1）";
        }
        UpdateTransition(Time.deltaTime);
        if (Input.GetKeyDown(KeyCode.Escape)) EnterSelect();
        // 选择界面 X：LOGO 随鼠标靠近变亮，点击已解锁 LOGO 进入对局；过渡期间禁用点击
        if (screen == UiScreen.Select && factionWall != null)
        {
            factionWall.UpdateGlow(Camera.main, Input.mousePosition, Time.deltaTime);
            UpdateSelectHint();
            if (!transitioning && Input.GetMouseButtonDown(0))
            {
                bool unlocked;
                string picked = factionWall.Pick(Camera.main, Input.mousePosition, out unlocked);
                if (picked != null && unlocked) EnterBattle(picked);
                else if (picked != null && selectHint != null)
                    selectHint.text = "【" + GameData.Faction(picked).Name + "】尚未解锁";
            }
        }
        // 战场点击走屏幕像素坐标射线（UI Toolkit 的 e.position 是面板坐标，
        // 与 ScreenPointToRay 不兼容，曾导致无法部署）。避开顶栏与底部卡牌区。
        // 选择界面/视角过渡期间禁用部署。
        if (screen == UiScreen.Battle && !transitioning && Input.GetMouseButtonDown(0))
        {
            Vector3 mp = Input.mousePosition;
            // mousePosition 原点在左下：顶栏在 mp.y 高端，守卫挡顶部 HUD 而非底部
            if (mp.x > Screen.width * 0.2f && mp.y < Screen.height * 0.92f) // 避开左侧 A 区与顶栏
            {
                int r, c;
                if (board.PickTile(new Vector2(mp.x, mp.y), out r, out c))
                {
                    if (selectedCard != null && sim.TryDeploy(selectedCard, r, c))
                        if (status != null) status.text = "已部署 " + selectedCard + " @ " + r + "," + c;
                    else
                        if (status != null) status.text = "无法部署：" + sim.LastError;
                    RefreshCards();
                }
            }
        }
        if (board != null && screen == UiScreen.Battle && !transitioning)
        {
            int hr, hc;
            Vector3 hmp = Input.mousePosition;
            // 悬停与点击同一守卫：A 区/顶栏上不亮战场光标
            if (hmp.x > Screen.width * 0.2f && hmp.y < Screen.height * 0.92f
                && board.PickTile(new Vector2(hmp.x, hmp.y), out hr, out hc))
            { board.HoverRow = hr; board.HoverCol = hc; }
            else { board.HoverRow = -1; board.HoverCol = -1; } // 移出棋盘清除悬停高亮/光标
        }
        // 选择界面/过渡期间暂停模拟推进（返回选择不丢对局）
        if (screen == UiScreen.Battle && !transitioning
            && (sim.Phase == SimPhase.Prep || sim.Phase == SimPhase.Wave))
        {
            acc += Time.deltaTime;
            while (acc >= CanonicalSimulation.DefaultStep)
            {
                sim.Step();
                acc -= (float)CanonicalSimulation.DefaultStep;
            }
        }
        board.Refresh(Time.deltaTime);
        UpdateHud();
        if (screen == UiScreen.Battle && (sim.Phase == SimPhase.Won || sim.Phase == SimPhase.Lost) && settlePanel != null
            && settlePanel.style.display == DisplayStyle.None)
        {
            settleText.text = sim.Phase == SimPhase.Won ? "草坪守住了" : "核心失守";
            settlePanel.style.display = DisplayStyle.Flex;
        }
    }

    private string FirstCardInCategory(string category)
    {
        foreach (var slot in sim.Cards)
            if (slot.Def != null && slot.Def.Category == category) return slot.DefId;
        return sim.Cards.Count > 0 ? sim.Cards[0].DefId : null;
    }

    private void BuildUi()
    {
        var docGo = new GameObject("UIDocument");
        var doc = docGo.AddComponent<UIDocument>();
        var panel = ScriptableObject.CreateInstance<PanelSettings>();
        panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panel.referenceResolution = new Vector2Int(1600, 900);
        panel.match = 0.5f;
        doc.panelSettings = panel;
        var root = doc.rootVisualElement;
        root.style.flexDirection = FlexDirection.Row;
        root.style.height = Length.Percent(100);
        root.style.fontSize = 14; // 无主题样式时默认字号异常，显式设定

        // ===== A 区：最左侧 1/5 宽度，卡牌专用，纵向 B/C/D =====
        areaA = new VisualElement();
        areaA.style.width = Length.Percent(20);
        areaA.style.height = Length.Percent(100);
        areaA.style.flexDirection = FlexDirection.Column;
        areaA.style.backgroundColor = new Color(0.03f, 0.04f, 0.05f, 0.94f);
        root.Add(areaA);

        // B 区：宽高比恒定 1:1 小地图，17x17 最大布局（每格 16px）
        var areaB = new VisualElement();
        areaB.style.aspectRatio = 1f;
        areaB.style.flexShrink = 0;
        minimapTex = new Texture2D(MinimapCells * 16, MinimapCells * 16, TextureFormat.RGBA32, false);
        minimapImage = new Image { image = minimapTex, scaleMode = ScaleMode.StretchToFill };
        minimapImage.style.flexGrow = 1;
        areaB.Add(minimapImage);
        areaA.Add(areaB);

        // C 区：宽高比约 3:1，工具 + 四种卡牌分类按钮
        var areaC = new VisualElement();
        areaC.style.aspectRatio = 3f;
        areaC.style.flexShrink = 0;
        areaC.style.flexDirection = FlexDirection.Column;
        var catRow = new VisualElement();
        catRow.style.flexDirection = FlexDirection.Row;
        catRow.style.flexGrow = 1;
        foreach (var cat in GameData.Categories)
        {
            string catId = cat.Id;
            var btn = new Button(() =>
            {
                selectedCategory = catId;
                selectedCard = FirstCardInCategory(catId);
                RefreshCards();
            });
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            btn.style.justifyContent = Justify.Center;
            btn.Add(IconElement(ArtMap.CategoryIcon(catId), 22));
            var catLabel = new Label(cat.Name);
            catLabel.style.fontSize = 15; catLabel.style.color = Color.white;
            catLabel.style.marginLeft = 4;
            btn.Add(catLabel);
            btn.style.flexGrow = 1; btn.style.minHeight = 44;
            categoryButtons[catId] = btn;
            catRow.Add(btn);
        }
        areaC.Add(catRow);
        var toolRow = new VisualElement();
        toolRow.style.flexDirection = FlexDirection.Row;
        var startBtn = new Button(() => { sim.StartWave(); if (status != null) status.text = "波次开始"; }) { text = "开始波次" };
        startBtn.style.fontSize = 15; startBtn.style.color = Color.white;
        startBtn.style.flexGrow = 1; startBtn.style.minHeight = 44;
        toolRow.Add(startBtn);
        var restartBtn = new Button(() => NewGame(currentFaction)) { text = "重开" };
        restartBtn.style.fontSize = 15; restartBtn.style.color = Color.white;
        restartBtn.style.flexGrow = 1; restartBtn.style.minHeight = 44;
        toolRow.Add(restartBtn);
        var protocolBtn = new Button(() => EnterSelect()) { text = "协议" };
        protocolBtn.style.fontSize = 15; protocolBtn.style.color = Color.white;
        protocolBtn.style.flexGrow = 1; protocolBtn.style.minHeight = 44;
        toolRow.Add(protocolBtn);
        areaC.Add(toolRow);
        areaA.Add(areaC);

        // D 区：单个分类下的具体卡牌列表，纵向滚动
        cardRail = new ScrollView(ScrollViewMode.Vertical);
        cardRail.style.flexGrow = 1;
        areaA.Add(cardRail);

        // ===== 右侧：顶栏 HUD + 战场 + 底部信息栏（贴屏幕底边） =====
        var right = new VisualElement();
        right.style.flexGrow = 1;
        right.style.height = Length.Percent(100);
        right.style.flexDirection = FlexDirection.Column;
        root.Add(right);

        hud = new Label();
        hud.style.backgroundColor = new Color(0.03f, 0.04f, 0.05f, 0.9f);
        hud.style.color = Color.white;
        hud.style.fontSize = 20;
        hud.style.paddingLeft = 14; hud.style.paddingTop = 8; hud.style.paddingBottom = 8;
        right.Add(hud);

        var spacer = new VisualElement();
        spacer.style.flexGrow = 1;
        right.Add(spacer);

        // 底部信息栏：spacer 撑满后贴右区底边，即屏幕底边，不悬空
        status = new Label("选卡后点击 3D 地砖部署");
        status.style.fontSize = 14;
        status.style.color = new Color(0.6f, 0.7f, 0.75f);
        status.style.backgroundColor = new Color(0.03f, 0.04f, 0.05f, 0.85f);
        status.style.paddingLeft = 14; status.style.paddingTop = 6; status.style.paddingBottom = 6;
        status.style.flexShrink = 0;
        status.style.marginLeft = 0; status.style.marginRight = 0;
        status.style.marginTop = 0; status.style.marginBottom = 0;
        status.pickingMode = PickingMode.Ignore; // 不挡战场射线点击
        right.Add(status);

        settlePanel = new VisualElement();
        settlePanel.style.position = Position.Absolute;
        settlePanel.style.left = Length.Percent(40); settlePanel.style.right = Length.Percent(20);
        settlePanel.style.top = Length.Percent(35); settlePanel.style.height = 180;
        settlePanel.style.backgroundColor = new Color(0.07f, 0.09f, 0.11f, 0.97f);
        settlePanel.style.display = DisplayStyle.None;
        settleText = new Label();
        settleText.style.fontSize = 36; settleText.style.color = Color.white;
        settleText.style.unityTextAlign = TextAnchor.MiddleCenter;
        settlePanel.Add(settleText);
        var again = new Button(() => NewGame(currentFaction)) { text = "再来一局" };
        again.style.fontSize = 16; again.style.minHeight = 44;
        settlePanel.Add(again);
        var backToSelect = new Button(() => EnterSelect()) { text = "返回协议选择" };
        backToSelect.style.fontSize = 16; backToSelect.style.minHeight = 44;
        settlePanel.Add(backToSelect);
        root.Add(settlePanel);

        // 选择界面 X 底部提示（与 A 区 UI 反相渐变）
        selectHint = new Label("选择协议");
        selectHint.style.position = Position.Absolute;
        selectHint.style.left = Length.Percent(20); selectHint.style.right = Length.Percent(20);
        selectHint.style.bottom = 36;
        selectHint.style.fontSize = 22;
        selectHint.style.color = Color.white;
        selectHint.style.unityTextAlign = TextAnchor.MiddleCenter;
        selectHint.style.backgroundColor = new Color(0.03f, 0.04f, 0.05f, 0.72f);
        selectHint.style.paddingTop = 10; selectHint.style.paddingBottom = 10;
        selectHint.pickingMode = PickingMode.Ignore;
        root.Add(selectHint);

        RefreshCards();
        RefreshMinimap();
    }

    // B 区小地图：17x17 最大布局。最外一圈为地图边界（岩壁占位，观感用），
    // 可用格子（sim.Rows x Cols，扩张 7/9/11/15）居中，边界与可用区之间为未开启暗色。
    private const int MinimapCells = 17;

    private void RefreshMinimap()
    {
        if (minimapTex == null || sim == null || sim.Cells == null) return;
        int w = minimapTex.width, h = minimapTex.height;
        int cellPx = w / MinimapCells;
        int offCol = (MinimapCells - sim.Cols) / 2;
        int offRow = (MinimapCells - sim.Rows) / 2;
        var boundary = new Color(0.24f, 0.26f, 0.23f);   // 岩壁边界
        var boundaryAlt = new Color(0.20f, 0.22f, 0.19f);
        var unopened = new Color(0.05f, 0.07f, 0.06f);   // 未开启/未探索
        var gridLine = new Color(0.03f, 0.04f, 0.04f);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int mc = x / cellPx;                    // 小地图列 0..16
                int mr = (h - 1 - y) / cellPx;          // 小地图行 0..16（下为 0，与战场一致）
                Color color;
                if (mc == 0 || mr == 0 || mc == MinimapCells - 1 || mr == MinimapCells - 1)
                    color = ((mc + mr) & 1) == 0 ? boundary : boundaryAlt; // 棋盘格岩纹
                else
                {
                    int col = mc - offCol, row = mr - offRow;
                    if (col < 0 || row < 0 || col >= sim.Cols || row >= sim.Rows)
                        color = unopened;
                    else
                    {
                        var cell = sim.Cells[row, col];
                        color = cell.Prion ? new Color(0.45f, 0.16f, 0.18f)
                            : cell.Terrain == WebTerrain.Root ? new Color(0.13f, 0.38f, 0.22f)
                            : cell.Terrain == WebTerrain.Space ? new Color(0.25f, 0.18f, 0.45f)
                            : new Color(0.16f, 0.20f, 0.18f);
                    }
                }
                // 格线：每格左/下边缘 1px 暗线，增强 17x17 布局可读性
                if (x % cellPx == 0 || y % cellPx == 0) color = gridLine;
                px[y * w + x] = color;
            }
        foreach (var u in sim.Units)
            if (u.Alive) DrawDot(px, w, h, offCol + u.Col, offRow + u.Row, new Color(0.37f, 0.82f, 0.48f));
        foreach (var e in sim.Enemies)
            if (e.Alive) DrawDot(px, w, h, offCol + e.ColF, offRow + e.Row, new Color(0.88f, 0.35f, 0.31f));
        minimapTex.SetPixels(px);
        minimapTex.Apply();
    }

    // col/row 为 17x17 小地图坐标（已含居中偏移）
    private void DrawDot(Color[] px, int w, int h, double col, double row, Color color)
    {
        int cx = (int)((col + 0.5) / MinimapCells * w);
        int cy = h - 1 - (int)((row + 0.5) / MinimapCells * h);
        for (int dy = -4; dy <= 4; dy++)
            for (int dx = -4; dx <= 4; dx++)
            {
                int x = cx + dx, y = cy + dy;
                if (x >= 0 && x < w && y >= 0 && y < h && dx * dx + dy * dy <= 16)
                    px[y * w + x] = color;
            }
    }

    private void RefreshCards()
    {
        if (cardRail == null || sim == null) return;
        cardRail.Clear();
        cardButtons.Clear();
        foreach (var kv in categoryButtons)
            kv.Value.style.backgroundColor = kv.Key == selectedCategory
                ? new Color(0.15f, 0.35f, 0.22f) : new Color(0.10f, 0.13f, 0.16f);
        foreach (var slot in sim.Cards)
        {
            if (slot.Def == null || slot.Def.Category != selectedCategory) continue;
            var def = slot.Def;
            string id = slot.DefId;
            var btn = new Button(() =>
            {
                selectedCard = id;
                var av = sim.GetCardAvailability(id);
                if (status != null)
                    status.text = av.Available
                        ? "已选【" + def.Name + "】费用 " + av.Cost.ToString("0") + "，点击 3D 地砖部署"
                        : "【" + def.Name + "】暂不可用：" + av.Reason;
                ApplyCardStyles();
            });
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            var icon = IconElement(ArtMap.CardIcon(id), 48);
            btn.Add(icon);
            var label = new Label();
            label.style.fontSize = 14;
            label.style.marginLeft = 8;
            btn.Add(label);
            btn.style.height = 64; btn.style.minHeight = 44;
            cardRail.Add(btn);
            cardButtons[id] = new CardButtonRefs { Btn = btn, Icon = icon, Label = label };
        }
        ApplyCardStyles();
    }

    // 卡牌灰色状态：前置未满足/费用不足/冷却/唯一限制/阶段限制时置灰。
    // 仍可点击选中查看原因。只改样式与文字，不重建列表。
    private void ApplyCardStyles()
    {
        if (sim == null) return;
        foreach (var slot in sim.Cards)
        {
            CardButtonRefs refs;
            if (!cardButtons.TryGetValue(slot.DefId, out refs)) continue;
            var def = slot.Def;
            var av = sim.GetCardAvailability(slot.DefId);
            bool selected = slot.DefId == selectedCard;
            refs.Label.text = (def != null ? def.Name : slot.DefId) + "\n"
                + av.Cost.ToString("0")
                + (slot.Cooldown > 0 ? " (" + slot.Cooldown.ToString("0.0") + "s)" : "")
                + (!av.Available && slot.Cooldown <= 0 ? " · " + av.Reason : "");
            if (av.Available)
            {
                refs.Btn.style.backgroundColor = selected
                    ? new Color(0.15f, 0.35f, 0.22f) : new Color(0.10f, 0.13f, 0.16f);
                refs.Btn.style.borderTopColor = refs.Btn.style.borderBottomColor =
                    refs.Btn.style.borderLeftColor = refs.Btn.style.borderRightColor =
                    selected ? new Color(0.37f, 0.82f, 0.48f) : new Color(0.10f, 0.13f, 0.16f);
                refs.Icon.style.opacity = 1f;
                refs.Icon.style.unityBackgroundImageTintColor = Color.white;
                refs.Label.style.color = Color.white;
            }
            else
            {
                // 置灰：暗灰背景 + 图标半透明降饱和 + 灰字；选中时保留绿边区分
                refs.Btn.style.backgroundColor = selected
                    ? new Color(0.16f, 0.20f, 0.17f) : new Color(0.08f, 0.09f, 0.10f);
                refs.Btn.style.borderTopColor = refs.Btn.style.borderBottomColor =
                    refs.Btn.style.borderLeftColor = refs.Btn.style.borderRightColor =
                    selected ? new Color(0.37f, 0.82f, 0.48f) : new Color(0.08f, 0.09f, 0.10f);
                refs.Icon.style.opacity = 0.35f;
                refs.Icon.style.unityBackgroundImageTintColor = new Color(0.55f, 0.55f, 0.55f);
                refs.Label.style.color = new Color(0.55f, 0.58f, 0.60f);
            }
            float bw = selected ? 2f : 0f;
            refs.Btn.style.borderTopWidth = refs.Btn.style.borderBottomWidth =
                refs.Btn.style.borderLeftWidth = refs.Btn.style.borderRightWidth = bw;
        }
    }

    private static VisualElement IconElement(Texture2D tex, float size)
    {
        var el = new VisualElement();
        el.style.width = size; el.style.height = size;
        el.style.flexShrink = 0;
        if (tex != null)
        {
            el.style.backgroundImage = new StyleBackground(tex);
            el.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        }
        return el;
    }

    private void UpdateSelectHint()
    {
        if (selectHint == null || factionWall == null) return;
        string id = factionWall.HoveredFaction;
        if (id == null) { selectHint.text = "选择协议"; return; }
        var def = GameData.Faction(id);
        selectHint.text = factionWall.HoveredUnlocked
            ? "【" + def.Name + "】" + def.Tagline
            : "【" + def.Name + "】尚未解锁";
    }

    private float hudTimer;
    private void UpdateHud()
    {
        hudTimer += Time.deltaTime;
        if (hudTimer < 0.25f || hud == null) return;
        hudTimer = 0f;
        hud.text = "基因齿轮 3D M0   波次 " + sim.ActiveWaveId + "/" + sim.TotalWaves
            + "   能量 " + sim.Energy.ToString("0") + "   核心 " + sim.Core.ToString("0")
            + "   击杀 " + sim.StatKills + "   阶段 " + sim.Phase;
        RefreshMinimap();
        ApplyCardStyles(); // 能量/冷却变化实时置灰/恢复（0.25s 节奏，只改样式）
    }
}
