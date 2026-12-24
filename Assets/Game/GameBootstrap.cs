using UnityEngine;
using UnityEngine.UIElements;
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
    private VisualElement settlePanel;
    private Label settleText;

    private void Start()
    {
        NewGame("plant");
        BuildUi();
    }

    private void NewGame(string faction)
    {
        sim = new CanonicalSimulation(faction, 42u);
        selectedCard = sim.Cards.Count > 0 ? sim.Cards[0].DefId : null;
        if (board != null) Destroy(board.gameObject);
        var go = new GameObject("BoardView3D");
        board = go.AddComponent<BoardView3D>();
        board.Init(sim);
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
        // 战场点击走屏幕像素坐标射线（UI Toolkit 的 e.position 是面板坐标，
        // 与 ScreenPointToRay 不兼容，曾导致无法部署）。避开顶栏与底部卡牌区。
        if (Input.GetMouseButtonDown(0))
        {
            Vector3 mp = Input.mousePosition;
            if (mp.y > Screen.height * 0.14f && mp.y < Screen.height * 0.92f)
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
        if (board != null)
        {
            int hr, hc;
            if (board.PickTile(new Vector2(Input.mousePosition.x, Input.mousePosition.y), out hr, out hc))
            { board.HoverRow = hr; board.HoverCol = hc; }
        }
        if (sim.Phase == SimPhase.Prep || sim.Phase == SimPhase.Wave)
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
        if ((sim.Phase == SimPhase.Won || sim.Phase == SimPhase.Lost) && settlePanel != null
            && settlePanel.style.display == DisplayStyle.None)
        {
            settleText.text = sim.Phase == SimPhase.Won ? "草坪守住了" : "核心失守";
            settlePanel.style.display = DisplayStyle.Flex;
        }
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
        root.style.flexDirection = FlexDirection.Column;
        root.style.fontSize = 14; // 无主题样式时默认字号异常，显式设定

        hud = new Label();
        hud.style.backgroundColor = new Color(0.03f, 0.04f, 0.05f, 0.9f);
        hud.style.color = Color.white;
        hud.style.fontSize = 20;
        hud.style.paddingLeft = 14; hud.style.paddingTop = 8; hud.style.paddingBottom = 8;
        root.Add(hud);

        var spacer = new VisualElement();
        spacer.style.flexGrow = 1;
        spacer.RegisterCallback<PointerMoveEvent>(e =>
        {
            int r, c;
            if (board.PickTile(e.position, out r, out c)) { board.HoverRow = r; board.HoverCol = c; }
        });
        spacer.RegisterCallback<PointerDownEvent>(e =>
        {
            int r, c;
            if (!board.PickTile(e.position, out r, out c)) return;
            if (selectedCard != null && sim.TryDeploy(selectedCard, r, c))
                if (status != null) status.text = "已部署 " + selectedCard + " @ " + r + "," + c;
            else
                if (status != null) status.text = "无法部署：" + sim.LastError;
            RefreshCards();
        });
        root.Add(spacer);

        status = new Label("选卡后点击 3D 地砖部署");
        status.style.fontSize = 14;
        status.style.color = new Color(0.6f, 0.7f, 0.75f);
        status.style.paddingLeft = 14;
        root.Add(status);

        var bottom = new VisualElement();
        bottom.style.flexDirection = FlexDirection.Row;
        bottom.style.backgroundColor = new Color(0.03f, 0.04f, 0.05f, 0.92f);
        bottom.style.height = 92;
        cardRail = new ScrollView(ScrollViewMode.Horizontal);
        cardRail.style.flexGrow = 1;
        bottom.Add(cardRail);

        var startBtn = new Button(() => { sim.StartWave(); if (status != null) status.text = "波次开始"; }) { text = "开始波次" };
        startBtn.style.fontSize = 16; startBtn.style.width = 120; startBtn.style.minHeight = 44;
        bottom.Add(startBtn);
        var restartBtn = new Button(() => NewGame("plant")) { text = "重开" };
        restartBtn.style.fontSize = 16; restartBtn.style.width = 80; restartBtn.style.minHeight = 44;
        bottom.Add(restartBtn);
        root.Add(bottom);

        settlePanel = new VisualElement();
        settlePanel.style.position = Position.Absolute;
        settlePanel.style.left = 400; settlePanel.style.right = 400;
        settlePanel.style.top = 300; settlePanel.style.height = 180;
        settlePanel.style.backgroundColor = new Color(0.07f, 0.09f, 0.11f, 0.97f);
        settlePanel.style.display = DisplayStyle.None;
        settleText = new Label();
        settleText.style.fontSize = 36; settleText.style.color = Color.white;
        settleText.style.unityTextAlign = TextAnchor.MiddleCenter;
        settlePanel.Add(settleText);
        var again = new Button(() => NewGame("plant")) { text = "再来一局" };
        again.style.fontSize = 16; again.style.minHeight = 44;
        settlePanel.Add(again);
        root.Add(settlePanel);

        RefreshCards();
    }

    private void RefreshCards()
    {
        if (cardRail == null || sim == null) return;
        cardRail.Clear();
        foreach (var slot in sim.Cards)
        {
            var def = slot.Def;
            string id = slot.DefId;
            var btn = new Button(() => { selectedCard = id; RefreshCards(); })
            {
                text = (def != null ? def.Name : id) + "\n" + (def != null ? def.Cost.ToString("0") : "?")
                       + (slot.Cooldown > 0 ? " (" + slot.Cooldown.ToString("0") + ")" : "")
            };
            btn.style.fontSize = 14; btn.style.color = Color.white; btn.style.width = 110; btn.style.height = 76; btn.style.minHeight = 44;
            if (id == selectedCard)
                btn.style.backgroundColor = new Color(0.15f, 0.35f, 0.22f);
            cardRail.Add(btn);
        }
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
    }
}
