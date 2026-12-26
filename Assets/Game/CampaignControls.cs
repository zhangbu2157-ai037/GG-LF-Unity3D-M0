using UnityEngine;
using UnityEngine.UIElements;
using TouchPhase = UnityEngine.TouchPhase;
using GeneGearSim;
using GeneGearSim.Canonical;
using Order = GeneGearSim.Canonical.CampaignRun.Action;

public sealed partial class GameBootstrap
{
    CampaignRun run;
    bool currentEndless;
    bool resultSaved;
    CampaignSave pendingSave;
    bool pendingSettlement;
    string loadNotice;
    bool dirty;
    int lastSaved;
    Button inventory, bench, endlessButton;
    readonly System.Collections.Generic.Dictionary<Order,Button> orderButtons =
        new System.Collections.Generic.Dictionary<Order,Button>();
    Label recap;
    Order tool;
    int movingId, benchIndex, partIndex;
    string part;
    int benchId;
    CampaignSave CurrentSave => SaveFor(currentFaction,currentEndless);
    bool Cleared(string faction) => SaveFor(faction,false).Wins > 0;
    bool IsFactionUnlocked(string faction) => faction != "chaos" ||
        (Cleared("plant") && Cleared("human") && Cleared("third"));

    bool PrepareRun(string faction, bool endless, bool restore)
    {
        if (!FinishSave()) return false;
        var save = SaveFor(faction,endless);
        CampaignRun next = null;
        loadNotice = "";
        if (restore && !save.TryResume(out next,out loadNotice))
        {
            ShowArchiveError(save.Error);
            return false;
        }
        if (next == null) next = new CampaignRun(faction,endless,42u);
        // The board behind the title screen is never a player save.
        if (!restore && battleStarted)
        {
            if (!run.Active && !RecordResult()) return false;
            if (!save.Restart(next))
            {
                if (paused) pauseCaption.text = save.Error;
                else recap.text = save.Error;
                return false;
            }
        }
        currentFaction = faction;
        currentEndless = endless;
        resultSaved = false;
        run = next;
        sim = run.Sim;
        lastSaved = run.ticks;
        dirty = false;
        tool = Order.Deploy;
        partIndex = benchIndex = -1;
        movingId = 0;
        return true;
    }

    // Poll without blocking during ordinary frames. Manual operations always flush.
    void PollSave()
    {
        if (pendingSave != null && !pendingSave.Writing) FinishSave();
    }

    bool FinishSave()
    {
        if (pendingSave == null) return true;
        var save = pendingSave;
        pendingSave = null;
        bool settlement = pendingSettlement;
        pendingSettlement = false;
        if (!save.Flush())
        {
            dirty = true;
            if (settlement) recap.text = save.Error;
            if (status != null) status.text = save.Error;
            if (paused) pauseCaption.text = save.Error;
            return false;
        }
        if (settlement) ResultCommitted(save.Recap);
        return true;
    }

    bool SaveRun(bool background = false)
    {
        if (!battleStarted || run == null) return true;
        FinishSave(); // Failed background writes leave dirty set so we retry the latest state.
        if (!run.Active) return RecordResult(background);
        if (!dirty && CurrentSave.HasRun) return true;
        lastSaved = run.ticks;
        if (!CurrentSave.Save(run,background))
        {
            dirty = true;
            if (status != null) status.text = CurrentSave.Error;
            if (paused) pauseCaption.text = CurrentSave.Error;
            return false;
        }
        if (background) pendingSave = CurrentSave;
        dirty = false;
        return true;
    }

    void OnApplicationQuit() => SaveRun();
    void OnApplicationPause(bool value) { if (value) SaveRun(); }
    void OnApplicationFocus(bool focused) { if (!focused && (dirty || pendingSave != null)) SaveRun(); }

    bool RecordResult(bool background = false)
    {
        if (resultSaved) return true;
        string report = "副官复盘    击杀 " + sim.StatKills + "    漏防 " + sim.StatLeaks +
            "    剩余能量 " + sim.Energy.ToString("0") + "\n收集能量 " + sim.StatEnergyCollected +
            "    安装改造 " + sim.StatModsInstalled + "    核心 " + sim.Core.ToString("0") + "/" + sim.CoreMax;
        if (!CurrentSave.Settle(run,report,background))
        {
            recap.text = CurrentSave.Error;
            return false;
        }
        if (background)
        {
            pendingSave = CurrentSave;
            pendingSettlement = true;
            recap.text = report+"\n正在保存战报…";
        }
        else ResultCommitted(report);
        return true;
    }

    void ResultCommitted(string report)
    {
        resultSaved = true;
        dirty = false;
        recap.text = report;
        factionWall.SetMixedUnlocked(IsFactionUnlocked("chaos"));
    }

    void AddControls(VisualElement area, VisualElement root)
    {
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        area.Add(row);
        Button Option(Order action, string name, System.Action click)
        {
            var btn = new Button(() => {
                if (!CanInteract) return;
                ClearSelection();
                tool = Order.Deploy;
                click();
                ApplyCardStyles();
            }) { text = name, focusable = false };
            btn.AddToClassList("order-tool");
            orderButtons[action] = btn;
            row.Add(btn);
            return btn;
        }
        inventory = Option(Order.Equip,"改造", () => {
            if (sim.Warehouse.Count == 0) { status.text = "仓库为空，清波后可获得改造零件"; return; }
            partIndex = (partIndex+1)%sim.Warehouse.Count;
            part = sim.Warehouse[partIndex];
            var mod = GameData.Mod(part);
            tool = Order.Equip;
            status.text = "【"+mod.Name+" · "+mod.Slot+" 槽】点击单位安装，再按改造切换零件";
        });
        Option(Order.Recall,"召回", () => { tool = Order.Recall; status.text = "点击友军，召回到备战席"; });
        bench = Option(Order.Redeploy,"备战", () => {
            if (sim.Bench.Count == 0) { status.text = "备战席为空"; return; }
            benchIndex = (benchIndex+1)%sim.Bench.Count;
            var u = sim.Bench[benchIndex];
            benchId = u.Id;
            tool = Order.Redeploy;
            status.text = "【"+u.Def.Name+"】点击地砖重新部署，再按备战切换单位";
        });
        Option(Order.Move,"移动", () => { tool = Order.Move; movingId = 0; status.text = "点击友军，再选择目的地"; });
        Option(Order.Curvature,"检视", () => { tool = Order.Curvature; movingId = 0; status.text = "点击友军查看属性，重复点击曲率增幅器调节消耗"; });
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

    Label spellHint;
    string previewCard;
    int previewRow, previewCol;
    float previewRefresh;

    void UpdateSpellPreview()
    {
        int row = board.HoverRow, col = board.HoverCol;
        var def = CanInteract && tool == Order.Deploy && row >= 0 && col >= 0 && selectedCard != null
            ? GameData.Card(selectedCard) : null;
        if (def == null || def.Kind != "spell")
        {
            if (previewCard == null) return;
            previewCard = null;
            spellHint.style.display = DisplayStyle.None;
            board.SetSpellPreview(null);
            return;
        }
        if (previewCard == def.Id && previewRow == row && previewCol == col && Time.unscaledTime < previewRefresh) return;
        previewCard = def.Id;
        previewRow = row;
        previewCol = col;
        previewRefresh = Time.unscaledTime + .1f;
        var cells = sim.SpellArea(def,row,col);
        board.SetSpellPreview(cells);
        var av = sim.GetCardAvailability(def.Id);
        string caption = $"{def.Name}  ·  {cells.Count} 格";
        if (def.Ability == "ark_barrage" || def.Ability == "obs_emp" || def.Ability == "sym_strike")
        {
            int hits = 0;
            foreach (var enemy in sim.Enemies)
                if (CanonicalSimulation.SpellHits(enemy,cells)) hits++;
            caption += $"  ·  当前覆盖 {hits} 个敌人";
        }
        spellHint.text = caption + (av.Available ? $"  ·  能量 {av.Cost:0}" : "  ·  "+av.Reason);
        spellHint.style.color = av.Available ? Mint : Coral;
        spellHint.style.display = DisplayStyle.Flex;
    }

    bool CollectAlong(Vector2 from, Vector2 to, bool touch)
    {
        int before = sim.StatEnergyCollected;
        // Collect removes the mote. Re-query to handle overlaps and fast sweeps in one frame.
        while (sim.Motes.Count > 0)
        {
            int id = board.PickMote(from,to,touch);
            if (id < 0 || !run.Issue(Order.Collect,id:id)) break;
        }
        if (sim.StatEnergyCollected == before) return false;
        status.text = "能量孢  +"+(sim.StatEnergyCollected-before);
        dirty = true;
        return true;
    }

    int mouseFrame = -2, touchFrame = -2, finger = -1;
    Vector2 previousPoint, touchStart;
    bool tapPending;

    void UpdateBattlePointer()
    {
        board.HoverRow = board.HoverCol = -1;
        if (Input.touchCount > 0)
        {
            // Unity also emulates mouse events for touches. Only the primary finger owns a tap.
            var t = Input.GetTouch(0);
            BattleTouch(t.fingerId,t.position,t.phase,Input.touchCount > 1);
            return;
        }
        finger = -1;
        if (Application.isMobilePlatform || !Input.mousePresent || !Application.isFocused) return;
        BattleMouse(Input.mousePosition,Input.GetMouseButtonDown(0));
    }

    bool BoardPoint(Vector2 p) => p.x >= 0 && p.x < Screen.width && p.y >= 0 &&
        p.y < Screen.height && OnBattleField(p);

    void BattleMouse(Vector2 point, bool pressed)
    {
        if (!BoardPoint(point)) return;
        Vector2 from = mouseFrame == Time.frameCount-1 ? previousPoint : point;
        mouseFrame = Time.frameCount;
        previousPoint = point;
        if (!CollectAlong(from,point,false) && pressed) BoardClick(point);
        HoverTile(point);
    }

    void BattleTouch(int id, Vector2 point, TouchPhase phase, bool multi)
    {
        if (phase == TouchPhase.Canceled || !BoardPoint(point))
        {
            finger = -1;
            return;
        }
        if (phase == TouchPhase.Began)
        {
            finger = id;
            previousPoint = touchStart = point;
            tapPending = true;
        }
        else if (finger != id || touchFrame != Time.frameCount-1) return;
        float slop = Mathf.Max(10f,Screen.height*.015f);
        if (multi || (point-touchStart).sqrMagnitude > slop*slop) tapPending = false;
        if (CollectAlong(previousPoint,point,true)) tapPending = false;
        previousPoint = point;
        touchFrame = Time.frameCount;
        if (phase == TouchPhase.Ended)
        {
            if (tapPending) BoardClick(point);
            finger = -1;
        }
        else if (tapPending) HoverTile(point);
    }

    void HoverTile(Vector2 point)
    {
        if (!board.PickTile(point,out int r,out int c)) return;
        board.HoverRow = r;
        board.HoverCol = c;
    }

    void BoardClick(Vector2 point)
    {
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
