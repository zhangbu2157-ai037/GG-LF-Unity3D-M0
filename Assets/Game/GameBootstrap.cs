using UnityEngine;
using UnityEngine.UIElements;
using GeneGearSim;
using GeneGearSim.Canonical;
using GeneGearView;

// GG-LF-Unity3D-M0 最小验证入口：Canonical 模拟 + 真 3D 表现 + 最小 UI Toolkit。
// 验证目标：3D 地砖/模型/射线部署/姿态切换闭环，移动端可支持（指针事件统一）。
public sealed partial class GameBootstrap : MonoBehaviour
{
    private CanonicalSimulation sim;
    private BoardView3D board;
    private float acc;
    private string selectedCard;
    private VisualElement hud;
    private Label status;
    private ScrollView cardRail;
    private string selectedCategory = "build";
    private readonly System.Collections.Generic.Dictionary<string, Button> categoryButtons =
        new System.Collections.Generic.Dictionary<string, Button>();
    private Image minimapImage;
    // D 区卡牌按键引用：只更新样式/文字，不重建列表（防闪烁/滚动重置）
    private sealed class CardButtonRefs
    {
        public Button Btn;
        public VisualElement Icon, Cooldown;
        public Label Title, Detail, Cost;
        public Color Accent;
    }
    private readonly System.Collections.Generic.Dictionary<string, CardButtonRefs> cardButtons =
        new System.Collections.Generic.Dictionary<string, CardButtonRefs>();
    private Texture2D minimapTex;
    private Color32[] minimapPixels;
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

    private bool CanInteract => screen == UiScreen.Battle && !transitioning && !paused && !board.IsExpanding && run.Active;

    void EarlyWave()
    {
        if (!CanInteract || sim.Phase != SimPhase.Prep) return;
        double before = sim.Energy;
        if (!run.Issue(CampaignRun.Action.EarlyStart)) return;
        dirty = true;
        status.text = "提前开波 · 能量 +" + (sim.Energy-before).ToString("0");
        SaveRun(background:true);
    }

    private void Start()
    {
        InitArchives();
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
    private void EnterBattle(string faction, bool endless = false)
    {
        bool resume = battleStarted && faction == currentFaction && currentEndless == endless && sim != null && board != null
                      && (sim.Phase == SimPhase.Prep || sim.Phase == SimPhase.Wave);
        // 新开时不抢相机：过渡起点保留选择视角 X，由 BeginTransition 记录后缓动到 Y
        if (!resume && !NewGame(faction, frameCamera: false, restore: true, endless: endless)) return;
        battleStarted = true;
        screen = UiScreen.Battle;
        endlessButton.style.display = DisplayStyle.None;
        profileButton.style.display = DisplayStyle.None;
        Vector3 pos; Quaternion rot;
        board.BattleCameraPose(out pos, out rot);
        BeginTransition(pos, rot, 1f);
        if (status != null) status.text = resume
            ? "继续【" + GameData.Faction(faction).Name + "】对局"
            : loadNotice + "选卡后点击地砖部署，鼠标或手指划过金色光球即可收集能量孢";
    }

    // Y -> X：返回阵营选择，相机缓动对准左侧石墙，A 区 UI 渐变隐藏（对局暂停）
    private void EnterSelect()
    {
        if (screen == UiScreen.Select || transitioning) return;
        if (!SaveRun()) return;
        if (paused) SetPaused(false);
        ClearSelection();
        board.FinishExpansion();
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
        // 选择相机到石墙的视线穿过峡谷，离开墙面后再显示战场。
        if (board != null && board.gameObject.activeSelf != (opacity > .35f))
            board.gameObject.SetActive(opacity > .35f);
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

    private bool NewGame(string faction, bool frameCamera = true, bool restore = false, bool endless = false)
    {
        if (!PrepareRun(faction,endless,restore)) return false;
        mouseFrame = touchFrame = -2;
        finger = -1;
        ClearSelection();
        selectedCategory = GameData.Categories[0].Id;
        selectedCard = FirstCardInCategory(selectedCategory);
        if (board != null) { board.gameObject.SetActive(false); Destroy(board.gameObject); }
        var go = new GameObject("BoardView3D");
        board = go.AddComponent<BoardView3D>();
        board.Init(sim, frameCamera);
        acc = 0f;
        if (settlePanel != null) settlePanel.style.display = DisplayStyle.None;
        RefreshCards();
        return true;
    }

    private void Update()
    {
        PollSave();
        if (sim == null || board == null) return;
        if (Input.GetKeyDown(KeyCode.F1))
        {
            // 诊断：转储场景全部渲染对象（名称/世界坐标/缩放/材质色），定位异常白条
            var sb = new System.Text.StringBuilder();
            foreach (var r in FindObjectsByType<Renderer>())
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
        if (archiveOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (reviewLayer.style.display == DisplayStyle.Flex) CloseReview();
                else CloseArchives();
            }
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape) && screen == UiScreen.Battle && !transitioning)
        {
            if (reviewLayer.style.display == DisplayStyle.Flex) CloseReview();
            else if (run.Active) SetPaused(!paused);
            else EnterSelect();
            return;
        }
        if (paused) return;
        if (CanInteract && Input.GetKeyDown(KeyCode.Space)) EarlyWave();
        if (CanInteract && Input.GetMouseButtonDown(1))
        {
            tool = CampaignRun.Action.Deploy;
            ClearSelection();
            if (selectedCard != null && GameData.Card(selectedCard)?.Kind == "spell")
            {
                selectedCard = null;
                ApplyCardStyles();
            }
            status.text = "左键选择实体，选卡后点击地砖部署";
        }
        // 选择界面 X：LOGO 随鼠标靠近变亮，点击已解锁 LOGO 进入对局；过渡期间禁用点击
        if (screen == UiScreen.Select && factionWall != null)
        {
            profileButton.style.display = transitioning ? DisplayStyle.None : DisplayStyle.Flex;
            factionWall.UpdateGlow(Camera.main, Input.mousePosition, Time.deltaTime);
            UpdateSelectHint();
            endlessButton.style.display = !transitioning && Cleared("chaos") ? DisplayStyle.Flex : DisplayStyle.None;
            if (!transitioning && blockPointerFrame != Time.frameCount && Input.GetMouseButtonDown(0) && !OverMenuButton())
            {
                bool unlocked;
                string picked = factionWall.Pick(Camera.main, Input.mousePosition, out unlocked);
                if (picked != null && unlocked) EnterBattle(picked);
                else if (picked != null && selectHint != null)
                    selectHint.text = "【" + GameData.Faction(picked).Name + "】尚未解锁";
            }
        }
        if (CanInteract) UpdateBattlePointer();
        // 扩图动画占用表现时间，备战倒计时与模拟步数保持不变。
        if (CanInteract)
        {
            acc += Time.deltaTime;
            while (acc >= CanonicalSimulation.DefaultStep)
            {
                var phase = sim.Phase;
                int rows = sim.Rows, cols = sim.Cols;
                run.Step();
                dirty = true;
                if (run.Active && (phase != sim.Phase || run.ticks - lastSaved >= 300)) SaveRun(background:true);
                acc -= (float)CanonicalSimulation.DefaultStep;
                if (rows != sim.Rows || cols != sim.Cols)
                {
                    acc = 0;
                    break;
                }
            }
        }
        UpdateSpellPreview();
        if (board.gameObject.activeSelf)
            board.Refresh(screen == UiScreen.Battle && !transitioning ? Time.deltaTime : 0f);
        RefreshInspector();
        UpdateHud();
        if (screen == UiScreen.Battle && (sim.Phase == SimPhase.Won || sim.Phase == SimPhase.Lost) && settlePanel != null
            && settlePanel.style.display == DisplayStyle.None)
        {
            ClearSelection();
            SaveRun(background:true);
            settleText.text = sim.Phase == SimPhase.Won ? $"已守住全部 {sim.ClearedWave} 波" : $"第 {sim.ActiveWaveId} 波失守";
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
        // 必须指定运行时主题：无主题时默认字体度量失效，文字会巨大化/拉伸重叠
        var theme = Resources.Load<ThemeStyleSheet>("UI/RuntimeTheme");
        if (theme != null) panel.themeStyleSheet = theme;
        doc.panelSettings = panel;
        var root = doc.rootVisualElement;
        // This runtime panel has no ICU asset. Keep CJK glyph metrics stable across player builds.
        root.style.unityTextGenerator = TextGeneratorType.Standard;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        var chinese = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei" },16);
        if (chinese != null) root.style.unityFontDefinition = FontDefinition.FromFont(chinese);
#endif
        root.style.flexDirection = FlexDirection.Row;
        root.style.height = Length.Percent(100);
        root.RegisterCallback<GeometryChangedEvent>(_ => {
            if (board == null || Camera.main == null) return;
            if (screen == UiScreen.Battle)
            {
                if (transitioning) board.BattleCameraPose(out camToPos,out camToRot);
                else board.ResizeBattleFrame();
            }
            else if (transitioning) FactionWall3D.SelectCameraPose(Camera.main,out camToPos,out camToRot);
            else
            {
                FactionWall3D.SelectCameraPose(Camera.main,out var pos,out var rot);
                Camera.main.transform.SetPositionAndRotation(pos,rot);
            }
        });
        root.style.fontSize = 14; // 无主题样式时默认字号异常，显式设定

        var style = Resources.Load<StyleSheet>("UI/Battle");
        if (style != null) root.styleSheets.Add(style);
        BuildDeck(root);

        // ===== 右侧：顶栏 HUD + 战场 + 底部信息栏（贴屏幕底边） =====
        var right = new VisualElement();
        right.style.flexGrow = 1;
        right.style.height = Length.Percent(100);
        right.style.flexDirection = FlexDirection.Column;
        root.Add(right);

        right.style.minWidth = 0;
        BuildReadouts(right);

        var spacer = new VisualElement();
        spacer.style.flexGrow = 1;
        right.Add(spacer);
        spellHint = TextBlock(spacer,"",17,Mint,8);
        spellHint.style.alignSelf = Align.Center;
        spellHint.style.backgroundColor = Ink;
        spellHint.style.paddingTop = spellHint.style.paddingBottom = 8;
        spellHint.style.paddingLeft = spellHint.style.paddingRight = 16;
        spellHint.style.display = DisplayStyle.None;

        // 底部信息栏：spacer 撑满后贴右区底边，即屏幕底边，不悬空
        status = new Label("选卡后点击 3D 地砖部署");
        status.AddToClassList("order-strip");
        status.pickingMode = PickingMode.Ignore; // 不挡战场射线点击
        right.Add(status);

        settlePanel = new VisualElement();
        settlePanel.style.position = Position.Absolute;
        settlePanel.style.left = Length.Percent(40); settlePanel.style.right = Length.Percent(20);
        settlePanel.style.top = Length.Percent(30); settlePanel.style.minHeight = 266;
        settlePanel.style.backgroundColor = Ink;
        settlePanel.AddToClassList("result-panel");
        settlePanel.style.display = DisplayStyle.None;
        settleText = new Label();
        settleText.style.fontSize = 36; settleText.style.color = Color.white;
        settleText.style.unityTextAlign = TextAnchor.MiddleCenter;
        settlePanel.Add(settleText);
        recap = new Label();
        recap.style.fontSize = 16;
        recap.style.color = new Color(.8f,.96f,.9f);
        recap.style.unityTextAlign = TextAnchor.MiddleCenter;
        recap.style.minHeight = 60;
        settlePanel.Add(recap);
        MenuAction(settlePanel,"逐波复盘",OpenReview);
        var again = new Button(() => NewGame(currentFaction,endless:currentEndless)) { text = "再来一局" };
        again.style.fontSize = 16; again.style.minHeight = 44;
        again.style.color = Color.white;
        again.style.backgroundColor = new Color(.08f,.33f,.22f);
        settlePanel.Add(again);
        var backToSelect = new Button(() => EnterSelect()) { text = "返回协议选择" };
        backToSelect.style.fontSize = 16; backToSelect.style.minHeight = 44;
        backToSelect.style.color = Color.white;
        backToSelect.style.backgroundColor = new Color(.095f,.165f,.19f);
        settlePanel.Add(backToSelect);
        root.Add(settlePanel);

        // 选择界面 X 底部提示（与 A 区 UI 反相渐变）
        selectHint = new Label("选择协议");
        selectHint.AddToClassList("selection-hint");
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
        BuildOverlay(root);
        BuildReview(root);
        BuildArchives(root);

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
        var boundary = new Color(.13f,.25f,.28f);   // 岩壁边界
        var boundaryAlt = new Color(.09f,.17f,.21f);
        var unopened = new Color(.045f,.09f,.112f);   // 未开启/未探索
        Color32 gridLine = new Color(.028f,.062f,.08f);
        if (minimapPixels == null || minimapPixels.Length != w*h) minimapPixels = new Color32[w*h];
        var px = minimapPixels;
        // Resolve terrain once per cell, then reuse each scanline for the entire tile.
        for (int mr=0; mr<MinimapCells; mr++)
        {
            int row = mr-offRow;
            int bottom = (MinimapCells-1-mr)*cellPx*w;
            for (int x=0; x<w; x++) px[bottom+x] = gridLine;
            for (int mc=0; mc<MinimapCells; mc++)
            {
                int col = mc-offCol;
                Color32 color;
                if (mc == 0 || mr == 0 || mc == MinimapCells-1 || mr == MinimapCells-1)
                    color = ((mc+mr)&1) == 0 ? boundary : boundaryAlt;
                else if (row < 0 || col < 0 || row >= sim.Rows || col >= sim.Cols)
                    color = unopened;
                else
                {
                    var cell = sim.Cells[row,col];
                    color = cell.Prion ? new Color(.45f,.16f,.18f)
                        : cell.Terrain == WebTerrain.Root ? new Color(.13f,.38f,.22f)
                        : cell.Terrain == WebTerrain.Space ? new Color(.25f,.18f,.45f)
                        : new Color(.12f,.215f,.23f);
                }
                int first = bottom+w+mc*cellPx;
                px[first] = gridLine;
                for (int x=1; x<cellPx; x++) px[first+x] = color;
            }
            for (int y=2; y<cellPx; y++)
                System.Array.Copy(px,bottom+w,px,bottom+y*w,w);
        }
        foreach (var u in sim.Units)
            if (u.Alive) DrawDot(px, w, h, offCol + u.Col, offRow + u.Row, new Color(0.37f, 0.82f, 0.48f));
        foreach (var e in sim.Enemies)
            if (e.Alive) DrawDot(px, w, h, offCol + e.ColF, offRow + e.Row, new Color(0.88f, 0.35f, 0.31f));
        int crop = (MinimapCells - Mathf.Max(sim.Rows,sim.Cols) - 2)/2 * cellPx;
        minimapImage.sourceRect = new Rect(crop,crop,w-2*crop,h-2*crop);
        minimapTex.SetPixels32(px);
        minimapTex.Apply();
    }

    // col/row 为 17x17 小地图坐标（已含居中偏移）
    private void DrawDot(Color32[] px, int w, int h, double col, double row, Color color)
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
        cardRail.scrollOffset = Vector2.zero;
        cardRail.Clear();
        cardButtons.Clear();
        RefreshProtocol();
        foreach (var slot in sim.Cards)
        {
            if (slot.Def == null || slot.Def.Category != selectedCategory) continue;
            var def = slot.Def;
            string id = slot.DefId;
            var btn = new Button(() =>
            {
                if (!CanInteract) return;
                tool = CampaignRun.Action.Deploy;
                ClearSelection();
                selectedCard = id;
                var av = sim.GetCardAvailability(id);
                if (status != null)
                    status.text = av.Available
                        ? "已选【" + def.Name + "】费用 " + av.Cost.ToString("0") + "，点击 3D 地砖部署"
                        : "【" + def.Name + "】暂不可用：" + av.Reason;
                ApplyCardStyles();
            });
            cardButtons[id] = BuildCard(btn,def);
            cardRail.Add(btn);
        }
        deckCount.text = cardButtons.Count.ToString("00") + " 张";
        ApplyCardStyles();
    }

    // 卡牌灰色状态：前置未满足/费用不足/冷却/唯一限制/阶段限制时置灰。
    // 仍可点击选中查看原因。只改样式与文字，不重建列表。
    private void ApplyCardStyles()
    {
        if (sim == null) return;
        foreach (var pair in orderButtons)
            pair.Value.EnableInClassList("is-current",pair.Key == tool);
        foreach (var slot in sim.Cards)
        {
            CardButtonRefs refs;
            if (!cardButtons.TryGetValue(slot.DefId, out refs)) continue;
            var av = sim.GetCardAvailability(slot.DefId);
            bool selected = slot.DefId == selectedCard;
            StyleCard(refs,slot,av,selected && tool == CampaignRun.Action.Deploy);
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
        if (id == null) { selectHint.text = "选择协议  ·  " + (IsFactionUnlocked("chaos") ? "混合战役已开放" : "通关三种协议解锁混合战役"); return; }
        var def = GameData.Faction(id);
        selectHint.text = factionWall.HoveredUnlocked
            ? "【" + def.Name + "】" + (SaveFor(id,false).HasRun ? "继续对局" : id=="chaos" ? "混合十波" : def.Tagline)
                + "    通关 " + SaveFor(id,false).Wins + " 次"
            : "【" + def.Name + "】尚未解锁";
    }

    private float hudTimer;
    private void UpdateHud()
    {
        hudTimer += Time.deltaTime;
        if (screen != UiScreen.Battle || hudTimer < 0.25f || hud == null) return;
        hudTimer = 0f;
        inventory.text = "改造 " + sim.Warehouse.Count;
        bench.text = "备战 " + sim.Bench.Count;
        RefreshReadouts();
        RefreshMinimap();
        ApplyCardStyles(); // 能量/冷却变化实时置灰/恢复（0.25s 节奏，只改样式）
    }
}
