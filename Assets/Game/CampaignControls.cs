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
    Button inventory, bench;
    readonly System.Collections.Generic.Dictionary<Order,Button> orderButtons =
        new System.Collections.Generic.Dictionary<Order,Button>();
    Label recap;
    Order tool;
    int movingId, benchIndex, partIndex;
    string part;
    int benchId;
    CampaignSave CurrentSave => OnExpedition ? Journal : SaveFor(currentFaction,currentEndless,run.spatialLab);
    bool IsFactionUnlocked(string faction) => faction != "chaos" || Unlocked(Defender(profileId)) || (journalProfile==profileId && ledger?.Mixed==true);

    bool PrepareRun(string faction, bool endless, bool restore, bool spatialLab)
    {
        if (!FinishSave()) return false;
        bool field=departing>=0;
        var save = field ? Journal : SaveFor(faction,endless,spatialLab);
        if (!spatialLab && !SyncJournal() && field) { ShowArchiveError(Journal.Error); return false; }
        CampaignRun next = null;
        loadNotice = "";
        if (restore && !save.TryResume(out next,out loadNotice))
        {
            ShowArchiveError(save.Error);
            return false;
        }
        if (next == null)
        {
            if (field)
            {
                var mission=ledger.Prepare(departing,chosenTool);
                if (mission==null) return false;
                next=CampaignRun.Start("chaos",false,(uint)(42+mission.serial),mission);
                if (!PersistJournal(next)) { ShowArchiveError(Journal.Error); return false; }
            }
            else next = spatialLab ? new CampaignRun(faction,false,42u,true) :
                CampaignRun.Start(faction,endless,42u,ledger?.Prepare() ?? new Deployment());
            if (restore && !field && !save.Save(next))
            {
                ShowArchiveError(save.Error);
                return false;
            }
        }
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
        AttachRun(next);
        return true;
    }

    void AttachRun(CampaignRun next)
    {
        currentFaction = next.faction;
        currentEndless = next.endless;
        resultSaved = watching!=null;
        if (sim?.Lab != null) sim.Lab.Presented -= LabChanged;
        run = next;
        sim = run.Sim;
        if (sim.Lab != null) sim.Lab.Presented += LabChanged;
        lastSaved = run.ticks;
        dirty = false;
        tool = Order.Deploy;
        partIndex = benchIndex = -1;
        movingId = 0;
    }

    void LabChanged(SpatialEvent cue) => hudTimer = 1;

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
        if (currentEndless) SyncJournal();
        if (settlement) ResultCommitted(save.Recap);
        else if (currentEndless && factionWall != null) factionWall.SetMixedUnlocked(IsFactionUnlocked("chaos"));
        return true;
    }

    bool SaveRun(bool background = false)
    {
        if (watching!=null || !battleStarted || run == null || resultSaved) return true;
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
        else if (currentEndless) SyncJournal();
        dirty = false;
        return true;
    }

    void OnApplicationQuit() { SaveRun(); FlushJournal(); }
    void OnApplicationPause(bool value) { if (value) { SaveRun(); FlushJournal(); } }
    void OnApplicationFocus(bool focused) { if (!focused) { if (dirty || pendingSave!=null) SaveRun(); FlushJournal(); } }

    bool RecordResult(bool background = false)
    {
        if (resultSaved) return true;
        if (OnExpedition) return AwaitExtraction();
        string report = ResearchLedger.Assistant+"    击杀 " + sim.StatKills + "    漏防 " + sim.StatLeaks +
            "    剩余能量 " + sim.Energy.ToString("0") + "\n收集能量 " + sim.StatEnergyCollected +
            "    安装改造 " + sim.StatModsInstalled + "    核心 " + sim.Core.ToString("0") + "/" + sim.CoreMax;
        if (run.spatialLab) report = LabRecap();
        else if (run.Modern)
        {
            report+="    过载 "+sim.StatOverloads+"    继承 "+sim.StatInherited;
            if (Tips && sim.Reports.Count>0) report+="\n"+Adjutant.Debrief(sim.Reports,run.endless);
        }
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
        if (!run.spatialLab && !OnExpedition) SyncJournal();
        factionWall.SetMixedUnlocked(IsFactionUnlocked("chaos"));
    }

    void AddControls(VisualElement area)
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
            if (run.Modern) { OpenDesk(true); return; }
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
        Option(Order.Curvature,"检视", () => {
            tool = Order.Curvature;
            movingId = 0;
            status.text = run.spatialLab ? "点击装置、单位或镜像，查看质量与关联状态。" : "点击友军查看属性，重复点击曲率增幅器调节消耗";
        });

    }

    Label spellHint;
    string previewCard;
    int previewRow, previewCol;
    float previewRefresh;

    void UpdateSpellPreview()
    {
        int row = board.HoverRow, col = board.HoverCol;
        var def = CanInteract && !dragging && squad.Count == 0 && tool == Order.Deploy && row >= 0 && col >= 0 && selectedCard != null
            ? Workshop.Card(selectedCard) : null;
        bool anchor=def?.Ability=="obs_phase" && sim.Modern;
        bool narrow=def?.Ability=="ark_sniper" && sim.NarrowFront;
        // A live sniper includes its equipment, effective range and mirror parity.
        // Selecting a spell or a deployment cell still takes priority over inspection.
        if (CanInteract && !dragging && squad.Count==0 && sim.FieldRevision>=2 && sim.NarrowFront &&
            selectedUnit!=null && selectedUnit.Alive && selectedUnit.Ability=="ark_sniper" &&
            (def==null || def.Kind!="spell" && !anchor && (!narrow ||
                selectedUnit.Row==row && selectedUnit.Col==col)))
        {
            var image=inspectedImage ? sim.ImageOf(selectedUnit.Id) : null;
            string key=inspectedImage ? "cone_image" : "cone_body";
            if (previewCard==key && previewRow==selectedUnit.Row && previewCol==selectedUnit.Col && Time.unscaledTime<previewRefresh) return;
            previewCard=key;
            previewRow=selectedUnit.Row;
            previewCol=selectedUnit.Col;
            previewRefresh=Time.unscaledTime+.1f;
            board.MirrorPreview(-1,-1);
            board.SetSpellPreview(inspectedImage && image==null ? null : sim.SniperPreview(selectedUnit,image));
            spellHint.style.display=DisplayStyle.None;
            return;
        }
        if (def == null || def.Kind != "spell" && !anchor && !narrow)
        {
            if (previewCard == null) return;
            previewCard = null;
            board.MirrorPreview(-1,-1);
            spellHint.style.display = DisplayStyle.None;
            board.SetSpellPreview(null);
            return;
        }
        if (previewCard == def.Id && previewRow == row && previewCol == col && Time.unscaledTime < previewRefresh) return;
        previewCard = def.Id;
        previewRow = row;
        previewCol = col;
        previewRefresh = Time.unscaledTime + .1f;
        var cells = anchor ? null : narrow ? sim.SniperPreview(row,col) : sim.SpellArea(def,row,col);
        board.SetSpellPreview(cells);
        int edge=board.MirrorPreview(anchor || def.Id==Workshop.Mirror ? row : -1,col,!anchor);
        var av = sim.GetCardAvailability(def.Id);
        string caption = anchor || def.Id==Workshop.Mirror ? def.Name+"   "+EdgeNames[Mathf.Max(0,edge)]+
            (anchor ? "   ·   选中后可在右栏调向" : "   ·   装配 / 空间调度旋转") : $"{def.Name}  ·  {cells.Count} 格";
        if (def.Ability == "ark_barrage" || def.Ability == "obs_emp" || def.Ability == "sym_strike")
        {
            int hits=0, gray=0;
            foreach (var enemy in sim.Enemies)
                if (sim.AffectsEnemy(enemy,cells))
                {
                    hits++;
                    if (enemy.Gray) gray++;
                }
            if (def.Ability=="sym_strike" && sim.CurrentField && sim.Outside)
                caption+=$"  ·  基础威力   普通 {hits-gray}×{sim.SolarStrikePower(false):0}   灰腐 {gray}×{sim.SolarStrikePower(true):0}";
            else caption+=$"  ·  当前覆盖 {hits} 个敌人";
        }
        if (narrow) caption+="  ·  斜角射界  +10 稳定";
        var verdict=sim.CanPlay(def.Id,row,col);
        bool unpowered=verdict.Ok && anchor && !board.HasMirrorPreview;
        if (unpowered) caption=def.Name+"  ·  建成后供能不足，镜面暂不开启";
        spellHint.text=caption+(verdict.Ok ? $"  ·  能量 {av.Cost:0}" : "  ·  "+verdict.Reason);
        spellHint.style.color=unpowered ? GoldInk : verdict.Ok ? Mint : Coral;
        spellHint.style.display = DisplayStyle.Flex;
    }

    bool CollectAlong(Vector2 from, Vector2 to, bool touch)
    {
        int before = sim.StatEnergyCollected;
        // Collect removes the mote. Re-query to handle overlaps and fast sweeps in one frame.
        while (sim.Motes.Count > 0)
        {
            int id = board.PickMote(from,to,touch || GeneGearView.PresentationOptions.LargeTouch);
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
        // UI Toolkit owns the gesture through release, even outside the inspector
        // or if the amplifier dies while the pointer is still down.
        if (curveGesture)
        {
            curveGesture = Input.touchCount > 0 || Input.GetMouseButton(0);
            mouseFrame = -2;
            CancelTouch();
            CancelDrag();
            return;
        }
        if (NavigateBoard()) return;
        if (Input.touchCount > 0)
        {
            CancelDrag();
            // Unity also emulates mouse events for touches. Only the primary finger owns a tap.
            var t = Input.GetTouch(0);
            BattleTouch(t.fingerId,t.position,t.phase,Input.touchCount > 1);
            return;
        }
        CancelTouch();
        if (Application.isMobilePlatform || !Input.mousePresent || !Application.isFocused)
        {
            CancelDrag();
            return;
        }
        BattleMouse(Input.mousePosition,Input.GetMouseButtonDown(0),Input.GetMouseButton(0),Input.GetMouseButtonUp(0));
    }

    bool BoardPoint(Vector2 p) => p.x >= 0 && p.x < Screen.width && p.y >= 0 &&
        p.y < Screen.height && OnBattleField(p);

    void CancelTouch()
    {
        finger = -1;
        touchFrame = -2;
        tapPending = false;
    }

    void BattleTouch(int id, Vector2 point, TouchPhase phase, bool multi)
    {
        if (!CanInteract || multi || phase == TouchPhase.Canceled || !BoardPoint(point))
        {
            CancelTouch();
            return;
        }
        if (phase == TouchPhase.Began)
        {
            // Drop a transient mouse hover, but keep the pinned unit for a second tap.
            // BoardClick resolves deployment, inspection and movement on release.
            if (!pinned) HideInspector();
            finger = id;
            previousPoint = touchStart = point;
            tapPending = true;
        }
        else if (finger != id || touchFrame != Time.frameCount-1)
        {
            CancelTouch();
            return;
        }
        float slop = Mathf.Max(10f,Screen.height*.015f);
        if ((point-touchStart).sqrMagnitude > slop*slop) tapPending = false;
        if (CollectAlong(previousPoint,point,true)) tapPending = false;
        previousPoint = point;
        touchFrame = Time.frameCount;
        if (phase == TouchPhase.Ended)
        {
            if (tapPending) BoardClick(point);
            CancelTouch();
        }
        else if (tapPending) HoverTile(point);
    }

    void HoverTile(Vector2 point)
    {
        if (!board.PickTile(point,out int r,out int c)) return;
        board.HoverRow = r;
        board.HoverCol = c;
    }

    bool TryDirectMove(Vector2 point,int row,int col)
    {
        if (!pinned || inspectedImage || selectedUnit==null || selectedUnit.Def.MoveSpeed<=0) return false;
        // Keep the existing pin until an empty-ground order succeeds. Occupied cells and
        // silhouettes above another tile belong to inspection, including hostile projections.
        if (board.PickEntity(point,out _,out _)) return false;
        if (!run.Issue(Order.Move,row,col,selectedUnit.Id)) return false;
        dirty=true; status.text="已下达移动指令"; ClearSelection();
        return true;
    }

    void BoardClick(Vector2 point)
    {
        if (!board.PickTile(point,out int row,out int col))
        {
            if (tool == Order.Deploy && squad.Count == 0) PinAt(point);
            return;
        }
        if (squad.Count > 0)
        {
            int moved = run.MoveSquad(squad,row,col);
            status.text = moved > 0 ? $"已下达移动指令    {moved} / {squad.Count}" : "没有可移动的单位或可用落点";
            dirty |= moved > 0;
            ClearSelection();
            return;
        }
        if (tool == Order.Deploy && selectedCard == null)
        {
            if (TryDirectMove(point,row,col)) return;
            if (OnExpedition && sim.Remains(row,col)!=null && sim.UnitAtCell(row,col)==null)
            { OpenDesk(true,2); return; }
            PinAt(point);
            return;
        }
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
            PinAt(point);
            if (u == null) { status.text = "请选择友军"; return; }
            if (u.Ability == "obs_curvature" && movingId == u.Id)
            {
                int next = (int)u.CurveDrain + 1;
                if (next > CurveLimit(u.Def)) next = 0;
                if (SetCurve(u,next) && SelectedAmplifier) RefreshCurvature();
            }
            movingId = u.Id;
            status.text = u.Def.Name+"    耐久 "+BattleManual.HealthText(u.Hp)+"/"+BattleManual.HealthText(u.MaxHp)+
                "    稳定性 "+u.Stability+"    "+BattleManual.Activity(sim,u)+
                (u.Ability == "obs_curvature" ? "    拖动右侧滑杆调节 · 再点 +1，满后归零" : "");
            return;
        }
        if (run.Issue(tool,row,col,tool == Order.Move ? movingId : benchId,tool == Order.Equip ? part : selectedCard))
        {
            if (tool == Order.Deploy) HideInspector();
            dirty = true;
            status.text = tool == Order.Deploy ? "已使用【"+Workshop.Card(selectedCard).Name+"】" :
                tool == Order.Equip ? "已安装【"+GameData.Mod(part).Name+"】" :
                tool == Order.Recall ? "已召回" : tool == Order.Move ? "已下达移动指令" : "已重新部署";
            if (tool==Order.Redeploy && sim.CurrentField && sim.UnitAtCell(row,col) is CanonicalUnit returned &&
                returned.Ability=="obs_node" && returned.Channel==0 && !returned.HasSideGates)
                status.text="观测节点已重新部署，当前未编号。可在空间调度页配对。";
            tool = Order.Deploy;
        }
        else if (tool != Order.Deploy || (!TryDirectMove(point,row,col) && !PinAt(point)))
            status.text = "操作失败 · " + (string.IsNullOrEmpty(sim.LastError) ? "请选择有效目标" : sim.LastError);
        ApplyCardStyles();
    }
}
