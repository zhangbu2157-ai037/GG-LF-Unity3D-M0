using UnityEngine;
using UnityEngine.UIElements;
using GeneGearSim;
using GeneGearSim.Canonical;
using GeneGearView;

// 连接本体规则、3D 战场、协议选择和档案。战斗输入统一进入 CampaignRun。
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
    private VisualElement transitionVeil;
    private Label transitionTitle;
    private const float TransitionSeconds = 2.4f;

    private bool CanInteract => screen == UiScreen.Battle && !transitioning && !paused && !deskOpen &&
        watching==null && !board.IsExpanding && run.Active;

    void EarlyWave()
    {
        if (!CanInteract || sim.Phase != SimPhase.Prep) return;
        double before = sim.Energy;
        if (!run.Issue(CampaignRun.Action.EarlyStart)) return;
        dirty = true;
        RefreshLab();
        status.text = run.spatialLab ? LabInstruction() : "提前开波 · 能量 +" + (sim.Energy-before).ToString("0");
        SaveRun(background:true);
    }

    // Pay one-time Mono and mesh creation costs during startup. This isolated preview
    // has its own RNG, no profile, no archive or audio hooks, and never becomes a playable run.
    static void PrepareOpening()
    {
        var preview=CampaignRun.Start("plant",true,42,new Deployment());
        preview.Issue(CampaignRun.Action.Deploy,0,0,card:"sym_amp");
        preview.Issue(CampaignRun.Action.Deploy,0,1,card:"sprout");
        preview.Step();
        var state=new ViewState();
        state.Sync(preview.Sim,.05f);
        ModelFactory3D.PrepareOpening();
        // The first endless boundary JITs the report writer, DEFLATE and checkpoint codec.
        // Warm them with normal orders. Cap this private preview at one simulated minute.
        preview.Issue(CampaignRun.Action.EarlyStart);
        while (preview.Sim.Phase==SimPhase.Wave && preview.ticks<1200) preview.Step();
    }

    private void Start()
    {
        PresentationOptions.Apply();
        PrepareOpening();
        InitArchives();
        NewGame("plant"); // 战斗场景作背景，先建好再切到选择视角
        BuildUi();
        var wallGo = new GameObject("FactionWall3D");
        factionWall = wallGo.AddComponent<FactionWall3D>();
        factionWall.Build(IsFactionUnlocked);
        RefreshProtocolTitle();
        // 开局停在阵营选择界面 X（瞬时就位，无过渡）
        screen = UiScreen.Select;
        Vector3 pos; Quaternion rot;
        FactionWall3D.SelectCameraPose(Camera.main, out pos, out rot);
        if (Camera.main != null)
        {
            Camera.main.transform.position = pos;
            Camera.main.transform.rotation = rot;
        }
        board.gameObject.SetActive(false);
        ApplyBattleUiOpacity(0f);
    }

    // X -> Y：相机缓动到战斗视角，A 区 UI 渐变显示。
    // 点同一阵营且对局未结束 = 继续原对局（不重开）；不同阵营或已结算 = 新开。
    private void EnterBattle(string faction, bool spatialLab = false)
    {
        bool endless = departing<0 && !spatialLab && NextEndless(faction);
        bool resume = battleStarted && !resultSaved && OnExpedition==(departing>=0) && run.spatialLab == spatialLab && faction == currentFaction && currentEndless == endless && sim != null && board != null
                      && (sim.Phase == SimPhase.Prep || sim.Phase == SimPhase.Wave);
        // 新开时不抢相机：过渡起点保留选择视角 X，由 BeginTransition 记录后缓动到 Y
        if (!resume && !NewGame(faction, frameCamera: false, restore: true, endless: endless, spatialLab: spatialLab)) return;
        battleStarted = true;
        screen = UiScreen.Battle;
        Vector3 pos; Quaternion rot;
        board.BattleCameraPose(out pos, out rot);
        hudTimer = 1;
        UpdateHud();
        BeginTransition(pos, rot);
        if (status != null) status.text = OnExpedition ? sim.Plan.Site.Name+"  ·  "+sim.Plan.Site.Objective : spatialLab ? (resume ? "已继续实验    " : loadNotice) + LabInstruction() : resume
            ? "继续【" + GameData.Faction(faction).Name + "】对局"
            : loadNotice + (Application.isMobilePlatform ? "点按部署，划过金色晶体收集能量孢" :
                "悬停查看详情，左键部署，拖框后点地移动，划过晶体收集能量孢");
    }

    // Y -> X：返回阵营选择，相机缓动对准左侧石墙，A 区 UI 渐变隐藏（对局暂停）
    private void EnterSelect()
    {
        if (screen == UiScreen.Select || transitioning) return;
        if (!SaveRun()) return;
        factionWall.SetMixedUnlocked(IsFactionUnlocked("chaos"));
        if (paused) SetPaused(false);
        ClearSelection();
        board.FinishExpansion();
        screen = UiScreen.Select;
        if (settlePanel != null) settlePanel.style.display = DisplayStyle.None;
        Vector3 pos; Quaternion rot;
        FactionWall3D.SelectCameraPose(Camera.main, out pos, out rot);
        BeginTransition(pos, rot);
    }

    private void BeginTransition(Vector3 toPos, Quaternion toRot)
    {
        var cam = Camera.main;
        camFromPos = cam.transform.position;
        camFromRot = cam.transform.rotation;
        camToPos = toPos;
        camToRot = toRot;
        transitionT = 0;
        transitioning = true;
        spreadClock.style.display=DisplayStyle.None;
        board.HoverRow = board.HoverCol = -1;
        transitionTitle.text = BattleTitle;
        transitionTitle.style.color = ProtocolColor(currentFaction);
        transitionVeil.style.display = DisplayStyle.Flex;
        transitionVeil.style.opacity = 0;
        SetTransitionPose(0);
    }

    private static float Ease(float t)
    {
        t = Mathf.Clamp01(t);
        return t*t*t*(t*(6*t-15)+10);
    }

    private void UpdateTransition(float dt)
    {
        if (!transitioning) return;
        // Limit jumps after a long frame (shader warmup, window resize or focus loss).
        transitionT = Mathf.Min(1,transitionT + Mathf.Min(dt,1f/30f)/TransitionSeconds);
        SetTransitionPose(transitionT);
        if (transitionT < 1) return;
        transitioning = false;
        transitionVeil.style.display = DisplayStyle.None;
        blockPointerFrame = Time.frameCount;
    }

    private void SetTransitionPose(float t)
    {
        bool entering = screen == UiScreen.Battle;
        bool second = t >= .5f;
        bool battle = entering == second;
        // The direct camera segment runs through the canyon wall. Cut between two
        // independent dollies only while both views are fully covered.
        float cover = Ease((Mathf.Min(t,1-t)-.19f)/.28f);
        transitionVeil.style.opacity = cover;
        transitionTitle.style.opacity = Ease((Mathf.Min(t,1-t)-.3f)/.16f);
        if (board.gameObject.activeSelf != battle) board.gameObject.SetActive(battle);
        if (factionWall.gameObject.activeSelf == battle) factionWall.gameObject.SetActive(!battle);
        Vector3 pos = second ? camToPos : camFromPos;
        Quaternion rot = second ? camToRot : camFromRot;
        float travel = Ease(Mathf.Min(t,1-t)*1.65f);
        float distance = battle ? -Mathf.Max(sim.Rows,sim.Cols)*.23f : 1.35f;
        Camera.main.transform.SetPositionAndRotation(pos + rot*Vector3.forward*(distance*travel),rot);
        float ui = 1-Ease(Mathf.Min(t,1-t)/.35f);
        ApplyBattleUiOpacity(battle ? ui : 0);
        titleLockup.style.opacity = selectHint.style.opacity = battle ? 0 : ui;
        titleLockup.style.display = battle ? DisplayStyle.None : DisplayStyle.Flex;
        deskEntry.style.opacity = labButton.style.opacity = profileButton.style.opacity = battle ? 0 : ui;
        deskEntry.style.display = labButton.style.display = profileButton.style.display = battle ? DisplayStyle.None : DisplayStyle.Flex;
    }

    private void ApplyBattleUiOpacity(float opacity)
    {
        if (areaA != null)
        {
            areaA.style.opacity = opacity;
            areaA.pickingMode = opacity > 0.05f ? PickingMode.Position : PickingMode.Ignore;
        }
        if (hud != null) hud.style.opacity = opacity;
        if (labStrip != null) labStrip.style.opacity = opacity;
        if (status != null) status.style.opacity = opacity;
    }

    private bool NewGame(string faction, bool frameCamera = true, bool restore = false, bool endless = false, bool spatialLab = false)
    {
        if (!PrepareRun(faction,endless,restore,spatialLab)) return false;
        ResetBoard(frameCamera);
        return true;
    }

    void ResetBoard(bool frameCamera)
    {
        panActive = pinching = false;
        bool spatialLab=run.spatialLab, endless=run.endless;
        mouseFrame = -2;
        CancelTouch();
        ClearSelection();
        selectedCategory = spatialLab ? "regular" : GameData.Categories[0].Id;
        selectedCard = spatialLab ? null : FirstCardInCategory(selectedCategory);
        if (board != null) { board.gameObject.SetActive(false); Destroy(board.gameObject); }
        var go = new GameObject("BoardView3D");
        board = go.AddComponent<BoardView3D>();
        board.Init(sim, frameCamera);
        acc = 0f;
        previewCard=null;
        nextRead=0;
        if (fieldNote!=null) fieldNote.style.display=DisplayStyle.None;
        if (spellHint!=null) spellHint.style.display=DisplayStyle.None;
        hudTimer = 1;
        if (status != null) status.text = OnExpedition ? sim.Plan.Site.Name+"  ·  "+sim.Plan.Site.Objective :
            spatialLab ? LabInstruction() : endless ? "无尽防守 · 已开始新对局" : "首局战役 · 守住六波";
        if (settlePanel != null) settlePanel.style.display = DisplayStyle.None;
        RefreshCards();
    }

    private void Update()
    {
        PollSave();
        UpdateNotice();
        if (watching==null) TickJournal();
        RefreshSpreadClock();
        if (watching!=null) { PlaybackFrame(); return; }
        if (deskOpen) { if (Input.GetKeyDown(KeyCode.Escape)) CloseDesk(); return; }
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
        if (returnToArchive && !transitioning)
        {
            returnToArchive=false;
            OpenArchives();
        }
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
        if (CanInteract && !curveGesture && Input.GetMouseButtonDown(1))
        {
            tool = CampaignRun.Action.Deploy;
            ClearSelection();
            if (selectedCard != null && Workshop.Card(selectedCard)?.Kind == "spell")
            {
                selectedCard = null;
                ApplyCardStyles();
            }
            status.text = "悬停查看详情，左键优先部署或选中，拖框选择可移动友军";
        }
        // 选择界面 X：LOGO 随鼠标靠近变亮，点击已解锁 LOGO 进入对局；过渡期间禁用点击
        if (screen == UiScreen.Select && factionWall != null)
        {
            if (!transitioning) deskEntry.style.display = labButton.style.display = profileButton.style.display = DisplayStyle.Flex;
            factionWall.UpdateGlow(Camera.main, Input.mousePosition, Time.deltaTime);
            UpdateSelectHint();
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
            while (run.Active && acc >= CanonicalSimulation.DefaultStep)
            {
                if (sim.Lab != null && !sim.Lab.NeedsStep) { acc = 0; break; }
                var phase = sim.Phase;
                int rows = sim.Rows, cols = sim.Cols;
                run.Step();
                dirty = true;
                if (phase != sim.Phase && run.spatialLab && run.Active) status.text = LabInstruction();
                if (run.Active && (phase != sim.Phase || run.ticks - lastSaved >= 300)) SaveRun(background:true);
                acc -= (float)CanonicalSimulation.DefaultStep;
                if (rows != sim.Rows || cols != sim.Cols)
                {
                    ClearSelection();
                    acc = 0;
                    break;
                }
            }
        }
        UpdateSpellPreview();
        if (board.gameObject.activeSelf)
            board.Refresh(screen == UiScreen.Battle && !transitioning && !paused ? Time.deltaTime : 0f,acc);
        RefreshInspector();
        UpdateHud();
        if (screen == UiScreen.Battle && (sim.Phase == SimPhase.Won || sim.Phase == SimPhase.Lost) && settlePanel != null
            && settlePanel.style.display == DisplayStyle.None)
        {
            ClearSelection();
            SaveRun(background:true);
            settleText.text = sim.Phase == SimPhase.Won ? $"已守住全部 {sim.ClearedWave} 波" : $"第 {sim.ActiveWaveId} 波失守";
            ResultOptions();
            settlePanel.style.display = DisplayStyle.Flex;
        }
    }

    private string FirstCardInCategory(string category)
    {
        foreach (var slot in sim.Cards)
            if (slot.Def != null && slot.Def.Category == category && sim.IsCardAvailable(slot.DefId)) return slot.DefId;
        return null;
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
        BuildLabStrip(right);

        var spacer = new VisualElement();
        spacer.style.flexGrow = 1;
        right.Add(spacer);
        BuildNotice(spacer);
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
        settlePanel.style.left=Length.Percent(31); settlePanel.style.right=Length.Percent(11);
        settlePanel.style.top=Length.Percent(21); settlePanel.style.minHeight=266;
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
        recap.style.minHeight=60;
        recap.style.whiteSpace=WhiteSpace.Normal;
        settlePanel.Add(recap);
        MenuAction(settlePanel,"逐波复盘",OpenReview);
        again = new Button(() => RestartBattle()) { text = "再来一局 · 无尽" };
        again.style.fontSize = 16; again.style.minHeight = 44;
        again.style.color = Color.white;
        again.style.backgroundColor = new Color(.08f,.33f,.22f);
        settlePanel.Add(again);
        SetupResultButtons(settlePanel);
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
        BuildProtocolTitle(root);
        BuildLabEntry(root);
        BuildOverlay(root);
        BuildMarquee(root);
        BuildReview(root);
        BuildArchives(root);
        BuildDesk(root);
        BuildSpreadClock(root);
        BuildPlayback(root);
        transitionVeil = new VisualElement { name = "CameraDissolve" };
        transitionVeil.style.position = Position.Absolute;
        transitionVeil.style.left = transitionVeil.style.right = 0;
        transitionVeil.style.top = transitionVeil.style.bottom = 0;
        transitionVeil.style.backgroundColor = new Color(.025f,.065f,.075f);
        transitionVeil.style.justifyContent = Justify.Center;
        transitionVeil.style.alignItems = Align.Center;
        transitionVeil.style.display = DisplayStyle.None;
        transitionTitle = TextBlock(transitionVeil,"",32,Mint);
        transitionTitle.style.letterSpacing = 6;
        root.Add(transitionVeil);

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
        {
            if (!u.Alive) continue;
            var pos = u.MoveDuration>0 ? CanonicalSimulation.MoveVisualPoint(u,(sim.Time-u.MoveStartTime)/u.MoveDuration)
                : new MovePoint(u.Row,u.Col);
            double half = (u.Size-1)*.5;
            DrawDot(px,w,h,offCol+pos.Col+half,offRow+pos.Row+half,new Color(0.37f,0.82f,0.48f));
        }
        var images = sim.Images;
        for (int i=0; i<images.Count; i++)
        {
            var image = images[i];
            if (image.Alive) DrawDot(px,w,h,offCol + image.Col,offRow + image.Row,image.Hostile ? GoldInk : Color.cyan);
        }
        foreach (var e in sim.Enemies)
            if (e.Alive) DrawDot(px, w, h, offCol + e.ColF, offRow + e.PosRow, new Color(0.88f, 0.35f, 0.31f));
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
        ApplyCardStyles();
    }

    // Keep the same controls and scroll position as the building roster changes.
    private void ApplyCardStyles()
    {
        if (sim == null) return;
        foreach (var pair in orderButtons)
            pair.Value.EnableInClassList("is-current",pair.Key == tool);
        int visible = 0;
        foreach (var slot in sim.Cards)
        {
            CardButtonRefs refs;
            if (!cardButtons.TryGetValue(slot.DefId, out refs)) continue;
            bool unlocked = sim.IsCardAvailable(slot.DefId);
            refs.Btn.style.display = unlocked ? DisplayStyle.Flex : DisplayStyle.None;
            if (!unlocked)
            {
                if (selectedCard == slot.DefId) selectedCard = null;
                continue;
            }
            visible++;
            var av = sim.GetCardAvailability(slot.DefId);
            bool selected = slot.DefId == selectedCard;
            StyleCard(refs,slot,av,selected && tool == CampaignRun.Action.Deploy);
        }
        deckCount.text = visible.ToString("00") + " 张";
        emptyDeck.style.display = visible == 0 ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private static VisualElement IconElement(Sprite tex, float size)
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
        if (id == null) { selectHint.text = "各协议首局六波，之后无尽  ·  " + (IsFactionUnlocked("chaos") ? "混沌已开放" : "三种协议各守住六波解锁混沌"); return; }
        var def = GameData.Faction(id);
        bool endless = NextEndless(id);
        var save = SaveFor(id,endless);
        selectHint.text = factionWall.HoveredUnlocked
            ? "【" + def.Name + "】" + (save.HasRun ? "继续" + (endless ? "无尽" : "战役") :
                endless ? "无尽防守" : "首局 · 六波") + "    最高守住 " + save.Best + " 波"
            : "【" + def.Name + "】尚未解锁";
    }

    private float hudTimer;
    private SimPhase displayedPhase;
    private void UpdateHud()
    {
        hudTimer += Time.deltaTime;
        if (screen != UiScreen.Battle || hud == null || (hudTimer < 0.25f && displayedPhase == sim.Phase)) return;
        displayedPhase = sim.Phase;
        hudTimer = 0f;
        inventory.text = (run.Modern ? "装配 " : "改造 ") + sim.Warehouse.Count;
        bench.text = "备战 " + sim.Bench.Count;
        RefreshReadouts();
        RefreshMinimap();
        ApplyCardStyles(); // 能量/冷却变化实时置灰/恢复（0.25s 节奏，只改样式）
    }
}
