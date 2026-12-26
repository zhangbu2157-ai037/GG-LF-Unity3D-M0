using UnityEngine;
using UnityEngine.UIElements;
using GeneGearSim;
using GeneGearSim.Canonical;
using Order = GeneGearSim.Canonical.CampaignRun.Action;

public sealed partial class GameBootstrap
{
    CampaignRun run;
    bool currentEndless;
    bool resultSaved;
    string loadNotice;
    bool dirty;
    int lastSaved;
    Button inventory, bench, endlessButton;
    Label recap;
    Order tool;
    int movingId, benchIndex, partIndex;
    string part;
    int benchId;
    const string Prefix = "gglf3d.v1.";
    static string Slot(string id, bool endless) => Prefix + (endless ? "endless" : id);
    string Profile => Slot(currentFaction,currentEndless);
    static bool Cleared(string faction) => PlayerPrefs.GetInt(Slot(faction,false)+".wins",0) > 0;
    static bool IsFactionUnlocked(string faction) => faction != "chaos" ||
        (Cleared("plant") && Cleared("human") && Cleared("third"));

    void PrepareRun(string faction, bool endless, bool restore)
    {
        SaveRun();
        currentFaction = faction;
        currentEndless = endless;
        string key = Profile + ".run";
        run = null;
        loadNotice = "";
        resultSaved = false;
        if (restore && PlayerPrefs.HasKey(key))
        {
            string json = PlayerPrefs.GetString(key);
            try
            {
                var loaded = JsonUtility.FromJson<CampaignRun>(json);
                if (loaded != null && loaded.Restore(faction, endless) && loaded.Active) run = loaded;
            }
            catch (System.Exception ex) { Debug.LogWarning("读取对局失败 " + ex.Message); }
            if (run == null)
            {
                PlayerPrefs.SetString(key+".backup",json);
                loadNotice = "存档无法恢复，已保留副本。";
            }
            else loadNotice = "已恢复上次对局。";
        }
        if (run == null) run = new CampaignRun(faction,endless,42u);
        sim = run.Sim;
        lastSaved = run.ticks;
        dirty = false;
        if (!restore && battleStarted)
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
        tool = Order.Deploy;
        partIndex = benchIndex = -1;
        movingId = 0;
    }

    void SaveRun()
    {
        if (!battleStarted || run == null || !run.Active || !dirty) return;
        PlayerPrefs.SetString(Profile+".run",JsonUtility.ToJson(run));
        PlayerPrefs.Save();
        lastSaved = run.ticks;
        dirty = false;
    }

    void OnApplicationQuit() => SaveRun();
    void OnApplicationPause(bool paused) { if (paused) SaveRun(); }

    void RecordResult()
    {
        if (resultSaved) return;
        resultSaved = true;
        string stat = Profile + (sim.Phase == SimPhase.Won ? ".wins" : ".losses");
        PlayerPrefs.SetInt(stat, PlayerPrefs.GetInt(stat)+1);
        PlayerPrefs.SetInt(Profile+".best", Mathf.Max(sim.ClearedWave, PlayerPrefs.GetInt(Profile+".best")));
        PlayerPrefs.DeleteKey(Profile+".run");
        string report = "副官复盘    击杀 " + sim.StatKills + "    漏防 " + sim.StatLeaks +
            "    剩余能量 " + sim.Energy.ToString("0") + "\n收集能量 " + sim.StatEnergyCollected +
            "    安装改造 " + sim.StatModsInstalled + "    核心 " + sim.Core.ToString("0") + "/" + sim.CoreMax;
        recap.text = report;
        PlayerPrefs.SetString(Profile+".recap",report);
        PlayerPrefs.Save();
        if (IsFactionUnlocked("chaos")) factionWall.UnlockMixed();
    }

    void AddControls(VisualElement area, VisualElement root)
    {
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        area.Add(row);
        Button Option(string name, System.Action click)
        {
            var btn = new Button(() => {
                if (!CanInteract) return;
                ClearSelection();
                tool = Order.Deploy;
                click();
            }) { text = name, focusable = false };
            btn.style.fontSize = 14;
            btn.style.flexGrow = 1;
            btn.style.minHeight = 36;
            btn.style.color = Color.white;
            btn.style.backgroundColor = new Color(.09f,.19f,.18f);
            row.Add(btn);
            return btn;
        }
        inventory = Option("改造", () => {
            if (sim.Warehouse.Count == 0) { status.text = "仓库为空，清波后可获得改造零件"; return; }
            partIndex = (partIndex+1)%sim.Warehouse.Count;
            part = sim.Warehouse[partIndex];
            var mod = GameData.Mod(part);
            tool = Order.Equip;
            status.text = "【"+mod.Name+" · "+mod.Slot+" 槽】点击单位安装，再按改造切换零件";
        });
        Option("召回", () => { tool = Order.Recall; status.text = "点击友军，召回到备战席"; });
        bench = Option("备战", () => {
            if (sim.Bench.Count == 0) { status.text = "备战席为空"; return; }
            benchIndex = (benchIndex+1)%sim.Bench.Count;
            var u = sim.Bench[benchIndex];
            benchId = u.Id;
            tool = Order.Redeploy;
            status.text = "【"+u.Def.Name+"】点击地砖重新部署，再按备战切换单位";
        });
        Option("移动", () => { tool = Order.Move; movingId = 0; status.text = "点击友军，再选择目的地"; });
        Option("检视", () => { tool = Order.Curvature; movingId = 0; status.text = "点击友军查看属性，重复点击曲率增幅器调节消耗"; });
        endlessButton = new Button(() => {
            if (screen == UiScreen.Select && !transitioning && Cleared("chaos")) EnterBattle("chaos",true);
        }) { text = "无尽防守" };
        endlessButton.style.position = Position.Absolute;
        endlessButton.style.right = 28; endlessButton.style.bottom = 36;
        endlessButton.style.color = Color.white; endlessButton.style.fontSize = 20;
        endlessButton.style.backgroundColor = new Color(.08f,.28f,.24f);
        endlessButton.style.width = 160; endlessButton.style.height = 50;
        endlessButton.style.display = DisplayStyle.None;
        root.Add(endlessButton);
    }

    void BoardClick(Vector2 point)
    {
        int mote = board.PickMote(point);
        if (mote >= 0)
        {
            int before = sim.StatEnergyCollected;
            if (run.Issue(Order.Collect,id:mote))
            {
                status.text = "能量孢  +"+(sim.StatEnergyCollected-before);
                dirty = true;
            }
            return;
        }
        if (tool == Order.Deploy && (selectedCard == null || GameData.Card(selectedCard)?.Kind != "spell"))
        {
            if (InspectAt(point)) return;
            if (HasSelection) { ClearSelection(); return; }
            if (selectedCard == null) return;
        }
        if (!board.PickTile(point,out int row,out int col)) return;
        var u = sim.UnitAtCell(row,col);
        if (tool == Order.Move && movingId == 0)
        {
            if (u != null) movingId = u.Id;
            status.text = u == null ? "请先选中友军" : "为【"+u.Def.Name+"】选择目的地";
            return;
        }
        if (tool == Order.Recall && sim.Bench.Count >= sim.BenchCap)
        {
            status.text = "备战席已满，请先重新部署一个单位";
            return;
        }
        if (tool == Order.Curvature)
        {
            InspectAt(point);
            if (u == null) { status.text = "请选择友军"; return; }
            if (u.Ability == "obs_curvature" && movingId == u.Id)
            {
                int next = (int)u.CurveDrain + 1;
                if (next > (u.Def.MaxDrain > 0 ? u.Def.MaxDrain : 16)) next = 0;
                dirty |= run.Issue(Order.Curvature,col:next,id:u.Id);
            }
            movingId = u.Id;
            status.text = u.Def.Name+"    耐久 "+u.Hp.ToString("0")+"/"+u.MaxHp.ToString("0")+
                "    稳定性 "+u.Stability+"    攻击 "+u.Damage.ToString("0")+
                (u.Ability == "obs_curvature" ? "    曲率消耗 "+u.CurveDrain+"/秒 · 再点 +1，满后归零" : "");
            return;
        }
        if (run.Issue(tool,row,col,tool == Order.Move ? movingId : benchId,tool == Order.Equip ? part : selectedCard))
        {
            dirty = true;
            status.text = tool == Order.Deploy ? "已使用【"+GameData.Card(selectedCard).Name+"】" :
                tool == Order.Equip ? "已安装【"+GameData.Mod(part).Name+"】" :
                tool == Order.Recall ? "已召回" : tool == Order.Move ? "已下达移动指令" : "已重新部署";
            tool = Order.Deploy;
        }
        else status.text = "操作失败 · " + (string.IsNullOrEmpty(sim.LastError) ? "请选择有效目标" : sim.LastError);
        ApplyCardStyles();
    }
}
