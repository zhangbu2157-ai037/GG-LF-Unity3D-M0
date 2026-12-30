using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;
using GeneGearSim;
using GeneGearSim.Canonical;

public sealed partial class GameBootstrap
{
    bool paused;
    int blockPointerFrame = -1;
    VisualElement pauseLayer, inspector, healthFill;
    Label pauseCaption, badge, entityTitle, healthLabel, attributes, effectsText, abilityText;
    ScrollView details;
    CanonicalUnit selectedUnit;
    CanonicalEnemy selectedEnemy;
    bool pinned, inspectedImage;
    Label inspectorHint;
    VisualElement curvePanel, curveFill;
    SliderInt curveSlider;
    Label curveEnergy, curveReduction, curveCapacity, curveNotice;
    bool curveGesture;
    float nextInspectorUpdate;
    static readonly Color Mint = new Color(.47f,.95f,.74f);
    static readonly Color Coral = new Color(1f,.57f,.42f);
    static readonly Color Muted = new Color(.71f,.79f,.81f);
    static readonly Color Ink = new Color(.035f,.075f,.094f,.97f);
    bool HasSelection => selectedUnit != null || selectedEnemy != null;

    static Label TextBlock(VisualElement parent, string text, int size, Color color, float gap = 0)
    {
        var label = new Label(text);
        label.style.fontSize = size;
        label.style.color = color;
        label.style.whiteSpace = WhiteSpace.Normal;
        label.style.marginTop = gap;
        label.style.flexShrink = 0;
        label.pickingMode = PickingMode.Ignore;
        parent.Add(label);
        return label;
    }

    static Button MenuAction(VisualElement parent,string title,System.Action action,bool primary = false)
    {
        var btn = new Button(action) { text = title, focusable = false };
        btn.style.height = 48;
        btn.style.marginTop = 10;
        btn.style.fontSize = 18;
        btn.style.unityTextAlign = TextAnchor.MiddleCenter;
        btn.style.backgroundColor = primary ? Mint : new Color(.095f,.165f,.19f);
        btn.style.color = primary ? Ink : Color.white;
        btn.RegisterCallback<PointerEnterEvent>(_ => btn.style.opacity = .8f);
        btn.RegisterCallback<PointerLeaveEvent>(_ => btn.style.opacity = 1);
        parent.Add(btn);
        return btn;
    }

    void BuildOverlay(VisualElement root)
    {
        inspector = new VisualElement { name = "EntityInspector" };
        inspector.style.position = Position.Absolute;
        inspector.style.right = 10;
        inspector.style.top = 64;
        inspector.style.bottom = 54;
        inspector.style.width = Length.Percent(19);
        inspector.style.minWidth = 224;
        inspector.style.backgroundColor = Ink;
        inspector.style.paddingLeft = inspector.style.paddingRight = 16;
        inspector.style.paddingTop = inspector.style.paddingBottom = 16;
        inspector.style.borderTopWidth = 3;
        inspector.style.display = DisplayStyle.None;
        root.Add(inspector);
        badge = TextBlock(inspector,"",14,Mint);
        badge.style.marginRight = 44;
        entityTitle = TextBlock(inspector,"",25,Color.white,8);
        var close = MenuAction(inspector,"×",() => {
            blockPointerFrame = Time.frameCount;
            ClearSelection();
        });
        close.style.position = Position.Absolute;
        close.style.right = 10;
        close.style.top = 0;
        close.style.width = close.style.height = 32;
        healthLabel = TextBlock(inspector,"",16,Color.white,12);
        var track = new VisualElement();
        track.style.height = 7;
        track.style.marginTop = 6;
        track.style.flexShrink = 0;
        track.style.backgroundColor = new Color(.16f,.22f,.25f);
        healthFill = new VisualElement();
        healthFill.style.height = Length.Percent(100);
        track.Add(healthFill);
        inspector.Add(track);
        BuildCurvatureControl();
        BuildFacingControl();
        details = new ScrollView(ScrollViewMode.Vertical);
        details.style.flexGrow = 1;
        details.style.flexShrink = 1;
        details.style.minHeight = 0;
        details.style.marginTop = 10;
        details.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        inspector.Add(details);
        TextBlock(details,"战斗属性",15,Mint,6);
        attributes = TextBlock(details,"",16,Color.white,6);
        TextBlock(details,"状态与改造",15,Mint,16);
        effectsText = TextBlock(details,"",15,Muted,6);
        TextBlock(details,"能力说明",15,Mint,16);
        abilityText = TextBlock(details,"",15,Muted,6);
        inspectorHint = TextBlock(inspector,"",13,Muted,10);

        pauseLayer = new VisualElement { name = "PauseMenu" };
        pauseLayer.style.position = Position.Absolute;
        pauseLayer.style.left = pauseLayer.style.top = pauseLayer.style.bottom = pauseLayer.style.right = 0;
        pauseLayer.style.justifyContent = Justify.Center;
        pauseLayer.style.alignItems = Align.Center;
        pauseLayer.style.backgroundColor = new Color(.01f,.025f,.035f,.73f);
        pauseLayer.style.display = DisplayStyle.None;
        root.Add(pauseLayer);
        var panel = new VisualElement();
        panel.AddToClassList("pause-panel");
        panel.style.width = 402;
        panel.style.maxWidth = Length.Percent(90);
        panel.style.backgroundColor = Ink;
        panel.style.borderTopWidth = 3;
        panel.style.borderTopColor = Mint;
        panel.style.paddingLeft = panel.style.paddingRight = 32;
        panel.style.paddingTop = panel.style.paddingBottom = 26;
        pauseLayer.Add(panel);
        TextBlock(panel,"游戏暂停",30,Color.white).style.unityTextAlign = TextAnchor.MiddleCenter;
        pauseCaption = TextBlock(panel,"",16,Muted,8);
        pauseCaption.style.unityTextAlign = TextAnchor.MiddleCenter;
        MenuAction(panel,"继续游戏    ESC",() => SetPaused(false),true).style.marginTop = 22;
        pauseReview = MenuAction(panel,"逐波复盘",OpenReview);
        MenuAction(panel,"立即保存",() => {
            if (paused && SaveRun()) pauseCaption.text = $"已保存至档案 {profileId:00}  ·  第 {sim.ActiveWaveId} 波";
        });
        pauseRestart=MenuAction(panel,"重新开始",() => {
            if (OnExpedition) { OpenDesk(true,2); return; }
            if (!paused || !RestartBattle()) return;
            SetPaused(false);
            if (!run.spatialLab) status.text = "新对局已开始";
        });
        MenuAction(panel,"保存并返回主菜单",() => {
            if (!paused) return;
            EnterSelect();
        });
        restartHint = TextBlock(panel,"",14,Muted,16);
        restartHint.style.unityTextAlign = TextAnchor.MiddleCenter;
    }

    void BuildCurvatureControl()
    {
        // Keep the control outside the scrolling attributes so a touch drag stays on the track.
        curvePanel = new VisualElement { name = "CurvatureControl" };
        curvePanel.style.display = DisplayStyle.None;
        inspector.Add(curvePanel);
        Label Readout(string caption, string key, Color color)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.alignItems = Align.Center;
            curvePanel.Add(row);
            TextBlock(row,caption,15,Muted);
            var label = TextBlock(row,"",17,color);
            label.name = key;
            return label;
        }
        curveEnergy = Readout("曲率能耗","InspectorCurveEnergy",GoldInk);
        int limit = CurveLimit(GameData.Card("curvature_amp"));
        curveSlider = new SliderInt(0,limit) { name = "InspectorCurvature" };
        curvePanel.Add(curveSlider);
        var track = curveSlider.Q(className:"unity-base-slider__tracker");
        if (track != null)
        {
            curveFill = new VisualElement { name = "CurveFill", pickingMode = PickingMode.Ignore };
            track.Add(curveFill);
        }
        var scale = new VisualElement { name = "CurveScale", pickingMode = PickingMode.Ignore };
        curvePanel.Add(scale);
        for (int i=0; i<=4; i++) TextBlock(scale,(i*limit/4).ToString(),13,Muted);
        curveReduction = Readout("卡牌冷却缩减","InspectorCurveReduction",Mint);
        curveCapacity = Readout("剩余门容量","InspectorCurveCapacity",PortalInk);
        curveNotice = TextBlock(curvePanel,"",13,GoldInk,4);
        curveSlider.RegisterCallback<PointerDownEvent>(evt => {
            if (evt.isPrimary && evt.button==0) curveGesture=true;
        },TrickleDown.TrickleDown);
        curveSlider.RegisterValueChangedCallback(evt => {
            if (!SelectedAmplifier) return;
            if (CanInteract) SetCurve(selectedUnit,evt.newValue);
            RefreshCurvature();
        });
    }

    bool SelectedAmplifier => pinned && !inspectedImage && selectedUnit != null &&
        selectedUnit.Alive && selectedUnit.Ability == "obs_curvature";

    static int CurveLimit(CardDef def) => (int)(def.MaxDrain > 0 ? def.MaxDrain : 16);

    bool SetCurve(CanonicalUnit unit, int value)
    {
        if (!run.Issue(CampaignRun.Action.Curvature,col:value,id:unit.Id)) return false;
        dirty = true;
        return true;
    }

    void RefreshCurvature()
    {
        // Read back the command result, including power loss and any gates closed by the new limit.
        int setting = (int)selectedUnit.CurveDrain;
        if (curveSlider.value != setting) curveSlider.SetValueWithoutNotify(setting);
        if (curveFill != null) curveFill.style.width = Length.Percent(100f*setting/curveSlider.highValue);
        bool infinite = sim.InfiniteEnergyActive;
        bool powered = selectedUnit.EnergyActive && !infinite;
        curveEnergy.text = (powered ? setting : 0)+" / 秒";
        curveReduction.text = Number(100*sim.CurvatureReduction)+"%";
        curveCapacity.text = sim.Modern ? Mathf.Max(0,sim.GateCapacity-sim.OpenGates)+" / "+sim.GateCapacity+" 扇" : "未启用";
        string notice = !powered ? (infinite ? "无尽能源" : "断电")+" · 设定 "+setting+" / 秒" :
            sim.Modern && sim.SupplyStage < 2 ? "供能不足，门网受限" : "";
        curveNotice.text = notice;
        curveNotice.style.display = notice.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
    }

    void SetPaused(bool value)
    {
        if (value) ClearSelection();
        paused = value;
        if (value) UpdateSpellPreview();
        blockPointerFrame = Time.frameCount;
        pauseLayer.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
        CloseReview();
        if (!value) return;
        pauseRestart.text=OnExpedition ? "撤离与回收" : "重新开始";
        restartHint.text = OnExpedition ? "中途撤离只保留部分收获。返回菜单可保存整个节点。" : run.spatialLab ? "重新开始将从第一波重置实验装置" : "重新开始将结束本局并进入无尽模式";
        pauseReview.SetEnabled(sim.Reports.Count > 0);
        pauseReview.text = sim.Reports.Count > 0 ? "逐波复盘" : "首波结束后可复盘";
        pauseCaption.text = $"档案 {profileId:00}  ·  "+BattleTitle+"   ·   第 "+sim.ActiveWaveId+" 波  ·  "+
            (board.IsExpanding ? "地图扩张" : sim.Phase == SimPhase.Prep ? "备战" : "战斗");
        SaveRun();
    }

    bool OnBattleField(Vector2 point)
    {
        if (blockPointerFrame == Time.frameCount || areaA.panel == null) return false;
        var p = RuntimePanelUtils.ScreenToPanel(areaA.panel,new Vector2(point.x,Screen.height-point.y));
        return !areaA.worldBound.Contains(p) && !hud.worldBound.Contains(p) && !status.worldBound.Contains(p)
            && (!run.spatialLab || !labStrip.worldBound.Contains(p))
            && (!HasSelection || !inspector.worldBound.Contains(p));
    }

    void ClearSelection()
    {
        CancelDrag();
        squad.Clear();
        HideInspector();
    }

    void HideInspector()
    {
        pinned = inspectedImage = false;
        SelectOpening();
        if (curvePanel != null) curvePanel.style.display = DisplayStyle.None;
        if (facingPanel != null) facingPanel.style.display = DisplayStyle.None;
        selectedUnit = null;
        selectedEnemy = null;
        if (inspector != null) inspector.style.display = DisplayStyle.None;
        if (board != null) board.SetSelection(-1);
    }

    bool PinAt(Vector2 point)
    {
        if (!InspectAt(point))
        {
            HideInspector();
            return false;
        }
        pinned = true;
        if (!inspectedImage && HasFacingControl(selectedUnit))
        {
            facingPanel.style.display = DisplayStyle.Flex;
            RefreshFacing(selectedUnit);
        }
        if (SelectedAmplifier)
        {
            curvePanel.style.display = DisplayStyle.Flex;
            RefreshCurvature();
            nextInspectorUpdate = 0;
        }
        inspectorHint.text = "已选中    ·    右键取消";
        inspectorHint.style.color = GoldInk;
        board.SetSelection(selectedUnit?.Id ?? selectedEnemy.Id,selectedEnemy != null,true);
        return true;
    }

    bool InspectAt(Vector2 point)
    {
        if (!board.PickEntity(point,out int id,out bool enemy,out bool image)) return false;
        if (inspectedImage == image && (enemy ? selectedEnemy?.Id == id : selectedUnit?.Id == id)) return true;
        HideInspector();
        inspectedImage = image;
        if (enemy) selectedEnemy = sim.Enemies.Find(e => e.Id == id && e.Alive);
        else selectedUnit = sim.Units.Find(u => u.Id == id && u.Alive);
        if (!HasSelection) return false;
        inspectorHint.text = !image && selectedUnit?.Ability=="obs_curvature" ? "左键选中后可拖动调节曲率" :
            !image && selectedUnit?.Ability=="obs_node" && HasFacingControl(selectedUnit) ? "左键选中后可设置传送门" :
            !image && HasFacingControl(selectedUnit) ? "左键选中后可调节朝向" : "左键选中    ·    部署优先";
        inspectorHint.style.color = Muted;
        board.SetSelection(id,enemy);
        inspector.style.display = DisplayStyle.Flex;
        inspector.style.borderTopColor = healthFill.style.backgroundColor = badge.style.color = enemy ? Coral : Mint;
        details.scrollOffset = Vector2.zero;
        if (enemy)
        {
            var d = selectedEnemy.Def;
            badge.text = (selectedEnemy.Elite || d.Elite ? "精英敌人" : "敌方") + "  ·  "+d.Role;
            entityTitle.text = sim.Modern ? selectedEnemy.DisplayName : d.Name;
            var variant=selectedEnemy.Profile?.At(selectedEnemy.Variant,sim);
            abilityText.text = selectedEnemy.Gray ? BattleManual.HostileRule(selectedEnemy) : variant!=null ? Threat.Axes[(int)selectedEnemy.Variant]+"    "+variant.Benefit+"\n代价    "+variant.Cost+"\n应对    "+variant.Counter : sim.Modern && selectedEnemy.Profile!=null ? BattleManual.Prototype(selectedEnemy.TypeId,sim.FieldRevision<3) : string.IsNullOrEmpty(d.Detail) ? d.Desc : d.Detail;
        }
        else
        {
            var d = selectedUnit.Def;
            badge.text = GameData.Faction(d.Faction).Name+"  ·  "+(d.Category == "build" ? "建筑" : "友军");
            entityTitle.text = d.Name;
            abilityText.text = d.Role+"\n"+(sim.Modern ? BattleManual.Rule(d,sim.FirstField,sim.CurrentField) : string.IsNullOrEmpty(d.Detail) ? d.Desc : d.Detail);
        }
        if (unitDesk!=null) unitDesk.style.display=sim.Modern && !enemy && !image ? DisplayStyle.Flex : DisplayStyle.None;
        if (image) DescribeProjection();
        else if (sim.Lab != null) DescribeLabEntity();
        nextInspectorUpdate = 0;
        RefreshInspector();
        return true;
    }

    static string Number(double n) => n.ToString("0.##");
    static string ModName(string id) => string.IsNullOrEmpty(id) ? "空" : Workshop.Name(id);
    static string ModList(List<string> items) => items.Count == 0 ? "无" : string.Join("、",items.ConvertAll(ModName));
    static void Timer(StringBuilder text,string label,double remaining)
    {
        if (remaining > 0) text.Append("\n").Append(label).Append("  ").Append(remaining.ToString("0.0")).Append(" 秒");
    }

    void RefreshInspector()
    {
        if (!HasSelection) return;
        var u = selectedUnit;
        var e = selectedEnemy;
        if (u != null ? !u.Alive || !sim.Units.Contains(u) : !e.Alive || !sim.Enemies.Contains(e))
        {
            HideInspector();
            return;
        }
        if (Time.unscaledTime < nextInspectorUpdate) return;
        nextInspectorUpdate = Time.unscaledTime + .12f;
        var projection = sim.ImageOf(u?.Id ?? e.Id);
        if (inspectedImage && projection == null) { HideInspector(); return; }
        double hp = inspectedImage ? projection.Health : u != null ? u.Hp : e.Hp;
        double max = inspectedImage ? projection.Maximum : u != null ? u.MaxHp : e.MaxHp;
        healthLabel.text = (inspectedImage ? u != null ? "完整度    " : "共享生命    " : "生命    ")+
            BattleManual.HealthText(hp)+" / "+BattleManual.HealthText(max);
        healthFill.style.width = Length.Percent(Mathf.Clamp01((float)(hp/System.Math.Max(1,max)))*100);
        var info = new StringBuilder();
        var state = new StringBuilder();
        if (inspectedImage)
        {
            var face=projection.Surface;
            info.Append($"投影    第 {projection.Lane+1} 行  第 {Number(projection.Col+1)} 列\n");
            info.Append($"镜像层    {projection.Depth}    ·    "+(face.Diagonal ? "斜向" : face.R0==face.R1 ? "水平" : "竖直")+"镜面\n");
            if (sim.FieldRevision>=2)
                info.Append("本体"+Workshop.HandName(projection.SourceHand)+"    →    投影"+Workshop.HandName(projection.Hand)+"\n");
            if (!string.IsNullOrEmpty(projection.TemporaryPart))
                info.Append("临时锻造    "+ModName(projection.TemporaryPart)+"\n");
            info.Append("来源    ");
        }
        if (u != null)
        {
            var d = u.Def;
            var cell = sim.Cells[u.Row,u.Col];
            string ground = cell.Prion ? "灰腐" : cell.Terrain == WebTerrain.Root ? "根系" :
                cell.Terrain == WebTerrain.Space ? "空间" : "草坪";
            info.Append($"第 {u.Row+1} 行  ·  第 {u.Col+1} 列  ·  {ground}");
            info.Append($"\n占地  {u.Size} × {u.Size}   ·   等级  {u.Level}");
            info.Append($"\n护盾    {BattleManual.HealthText(u.ShieldHp)} / {BattleManual.HealthText(u.ShieldMax)}");
            if (u.Shield>0 || u.Parts.Contains("quarantine"))
            {
                info.Append("\n隔离装甲\n防吞食 ").Append((int)u.Shield).Append(" 次");
                if (sim.Modern) info.Append("  ·  防翻转 ").Append(u.FlipGuard ? 1 : 0).Append(" 次");
            }
            string action=BattleManual.Activity(sim,u,inspectedImage);
            if (action.Length>0) info.Append("\n").Append(action);
            if (u.Range>0) info.Append(u.Ability=="ark_rad" || u.Ability=="ark_shieldman" || u.Ability=="obs_space" ? "   ·   半径 " : "   ·   射程 ").Append(Number(u.Range)).Append(" 格");
            if (sim.FieldRevision>=2 && sim.NarrowFront && u.Ability=="ark_sniper")
            {
                int hand=inspectedImage ? projection.Hand : u.Hand;
                info.Append("\n射界    "+(hand==-1 ? "左旋 · 向上偏" : hand==1 ? "右旋 · 向下偏" : "中性 · 对称"));
            }
            double delay=sim.ActionInterval(u,inspectedImage);
            if (delay>0)
            {
                info.Append("\n行动间隔    "+Number(delay)+" 秒");
                if (!inspectedImage && u.Ability=="sym_weaver")
                    info.Append("\n每个敌人独立计时");
                else info.Append("\n行动冷却    "+Number(inspectedImage ? projection.CooldownAt(sim.Time) : System.Math.Max(0,u.Cooldown))+" 秒");
            }
            if (!inspectedImage && sim.ReadVines(u.Row,u.Col,out int tiles,out int weavers,out double reserve,out double capacity))
            {
                info.Append($"\n藤网    {tiles} 格  ·  {weavers} 名编织者");
                if (weavers>0) info.Append($"\n生命源泉    {Number(reserve)} / {Number(capacity)}");
                info.Append($"\n藤蔓恢复    {Number(cell.VineRegen)} / 秒");
            }
            info.Append("\n部署费用    "+Number(sim.EffectiveCost(d)));
            if (d.EnergyPerSecond != 0) info.Append("\n基础能量收支    "+Number(d.EnergyPerSecond)+" / 秒");
            if (SelectedAmplifier) RefreshCurvature();
            else if (u.Ability == "obs_curvature") info.Append("\n曲率设定    "+Number(u.CurveDrain)+" / 秒");
            if (pinned && !inspectedImage && HasFacingControl(u)) RefreshFacing(u);
            if (u.Ability=="obs_node")
            {
                int count=0;
                foreach (var other in sim.Units) if (sim.NodeLink(u,other)) count++;
                info.Append($"\n伤害光束    {count} 条");
                if (sim.Modern)
                {
                    int gates=0;
                    foreach(var p in sim.Ports) if (p.Node==u)
                    {
                        info.Append("\n"+EdgeNames[(int)p.Edge]+"    "+FlowLabel(p.Flow)+"    "+
                            (p.Number==0 ? "未编号" : p.Number+" 号门"));
                        if (p.Number>0) info.Append("\n"+RouteStatus(p));
                        if (p.Online) gates++;
                        Timer(info,"调度冷却",sim.SecondsUntil(p.RetuneAt));
                    }
                    if (!u.EnergyActive) info.Append("\n节点未供电");
                    if (gates>0) info.Append("\n门耗能    "+(2*gates)+" / 秒");
                }
            }
            state.Append("稳定性  "+Number(u.Stability)+"   ·   "+(u.EnergyActive ? "供能正常" : "供能不足"));
            if (sim.Modern) state.Append((inspectedImage ? "\n本体    " : "\n")+u.Configuration+"\n"+ModList(u.Parts));
            else state.Append("\nG 槽    "+ModName(u.ModG)+"\nM 槽    "+ModName(u.ModM));
            if (sim.Modern && u.Overloaded)
            {
                double burn=sim.OverloadBurnRate(u);
                state.Append(burn>0 ?
                    $"\n过载    每秒烧灼 {Number(burn)}\n仅计烧灼    {sim.OverloadBurnSeconds(u):0.0} 秒至 10%" :
                    "\n过载    已到烧灼下限");
            }
            if (u.GrayMarkUntil>sim.Time) state.Append($"\n逆向标记   受伤 +30%   {u.GrayMarkUntil-sim.Time:0.0} 秒");
            if (sim.Outside) state.Append($"\n灰腐  {u.Exposure:0.0}%  ·  "+(u.Fused ? u.Lock==2 ? "双锁融合" : "单锁融合" : u.Advancing ? "主动推进" : "未融合"));
            if (sim.Outside && !u.Fused && u.Hand!=0)
            {
                int match=sim.Plan.Immunity(u.CardId,u.Hand);
                state.Append(match==2 ? "\n双锁匹配" : match==0 ? "\n无匹配抗体  ·  转化将失控" : "\n单锁匹配");
                if (sim.Cells[u.Row,u.Col].Prion)
                {
                    double rate=sim.EnvironmentalExposure(u);
                    state.Append(rate<=0 ? "\n环境同化    隔离暂停" :
                        $"\n环境同化    +{rate:0.###} / 秒"+(sim.CurrentField && sim.Cells[u.Row,u.Col].Terrain==WebTerrain.Root ? "    根系减半" : ""));
                }
            }
            if (u.Jobs.Count>0) state.Append($"\n制备 {Workshop.Name(u.Jobs[0].Product)}  {u.Jobs[0].Remaining:0.0} 秒");
            if (d.Faction == "plant" || u.IsGene) state.Append("\n共生等级    "+u.SynergyLevel);
            if (sim.Modern && !inspectedImage)
                foreach (string partKey in u.Parts)
                    if (Workshop.IsTag(partKey)) state.Append("\n").Append(Workshop.Name(partKey)).Append("    ")
                        .Append(Workshop.Effect(partKey,sim.CurrentField,d));
            if (sim.CurrentField && !inspectedImage)
            {
                if (sim.HasRootCover(u)) state.Append("\n根须保护    常规受伤 −10%");
                if (u.Parts.Contains("root_lock")) state.Append("\n根须锚定    保护相邻友军");
                if (u.SymbiosisUntil>sim.Time) Timer(state,"临时共生 +1",u.SymbiosisUntil-sim.Time);
                if (u.Parts.Contains("chlorophyll")) Timer(state,"叶绿脉冲",u.NextPulse-sim.Time);
                if (u.Parts.Contains("servo")) state.Append("\n伺服校准    弹丸半径 0.48 格");
            }
            if (u.HeadCount > 0)
            {
                state.Append("    射手头数    "+u.HeadCount);
                if (u.Fused && u.Lock==2) state.Append("\n双锁齿环    扩散腐蚀，击杀净化");
            }
            if (d.Faction == "third") state.Append("\n观测态    "+(!u.ObsHigh && !u.ObsScatter && !u.ObsSpace ? "静默" : "")+
                (u.ObsSpace ? "空间 " : "")+(u.ObsHigh ? "高能 " : "")+(u.ObsScatter ? "散射" : ""));
            if (u.ImmuneReality) state.Append("\n现实免疫");
            if (sim.Modern && !inspectedImage)
                foreach(var parasite in sim.Enemies)
                    if (parasite.Alive && parasite.Captive==u.Id)
                    {
                        state.Append($"\n寄生腐藤    {System.Math.Max(0,parasite.Grip-sim.Time):0.0} 秒");
                        if (parasite.HostMass>0) state.Append($"  ·  合计质量 {parasite.Mass}");
                        if (parasite.GateShot!=0) state.Append("\u3000跨门");
                    }
            if (u.MoveDuration > 0) state.Append("\n移动中");
            Timer(state,"紧急保护",u.RefugeUntil-sim.Time);
            Timer(state,"查封",u.DormantUntil-sim.Time);
            Timer(state,"再次通行",sim.SecondsUntil(u.NextTransit));
            if (sim.CurrentField)
            {
                if (u.Ability=="ark_wall") state.Append("\n隔离墙    脚下受保护");
                Timer(state,"地块封锁",sim.SecondsUntil(cell.PrionBlockUntil));
            }
            Timer(state,"压制",u.SuppressTimer);
            Timer(state,"虚化",u.PhaseTimer);
            Timer(state,"急速",u.HasteTimer);
            Timer(state,"电磁激活",u.EmpActivationTimer);
        }
        else
        {
            var d = e.Def;
            bool feeding=!inspectedImage && e.Captive!=0;
            info.Append($"第 {e.Row+1} 行  ·  列坐标 {Number(e.ColF+1)}");
            double power=inspectedImage ? sim.EchoPower(projection) : e.Gray ? e.Damage :
                CanonicalSimulation.ContactPower(e)*CanonicalSimulation.BlockedPower(e)*e.Power;
            if (inspectedImage)
            {
                info.Append("\n投影威力  "+Number(power));
                if (e.TypeId=="capacitor" && sim.PredictBlast(e,out var target) && target.Reflected)
                {
                    info.Append("\n投影自爆  "+Number(CanonicalSimulation.MirrorBlastPower(e)));
                    if (e.ArmAt>0) Timer(info,"引爆倒计时",e.ArmAt-sim.Time);
                }
            }
            else if (e.Gray)
            {
                info.Append("\n灰腐等级  "+e.GrayLevel+(e.GrayHigh ? "   ·   高能" : ""));
                if (e.GrayCount>0) info.Append("   ·   "+e.GrayCount+" 头");
                info.Append($"\n接触威力  {Number(power)}   ·   能力范围 {Number(e.GrayRange)} 格");
            }
            else
            {
                if (e.TypeId=="capacitor")
                {
                    info.Append($"\n自爆  {Number(CanonicalSimulation.BlastPower(e))}   ·   半径 {CanonicalSimulation.BlastRadius(e)} 格");
                    if (e.Has(Strain.Economy))
                        info.Append("\n对产能设施  "+Number(CanonicalSimulation.BlastPower(e,true)));
                    if (sim.PredictBlast(e,out var hit))
                    {
                        if (e.ArmAt>0) Timer(info,"引爆倒计时",e.ArmAt-sim.Time);
                        else if (hit.Channel>0)
                            info.Append($"\n{hit.Channel} 号门    出口引爆\n预计落点    {hit.Row+1} 行 {Number(hit.Col+1)} 列");
                        else info.Append("\n接近守军    原地蓄压");
                        if (hit.Reflected)
                            info.Append($"\n投影自爆  {Number(CanonicalSimulation.MirrorBlastPower(e))}  ·  紫色虚线\n镜像落点    {hit.MirrorRow+1} 行 {Number(hit.MirrorCol+1)} 列");
                    }
                    else if (e.Has(Strain.Space) && sim.FieldRevision>=3) info.Append("\n正对通电入口时可穿门引爆");
                }
                else if (feeding)
                {
                    info.Append("\n吸血威力    "+Number(sim.DrainPower(e)));
                    info.Append("\n吸血间隔    "+Number(e.Interval)+" 秒");
                    info.Append("\n下次吸血    "+Number(System.Math.Max(0,e.SkillAt-sim.Time))+" 秒");
                }
                else info.Append("\n接触威力  "+Number(power));
                if (d.Range>0)
                {
                    double range=sim.Modern && e.Reach>0 ? e.Reach : d.Range;
                    info.Append($"\n远攻  {Number(CanonicalSimulation.ShotPower(e))}   ·   射程 {Number(range)} 格");
                    info.Append("\n远攻间隔    "+Number(sim.ShotDelay(e))+" 秒");
                    if (sim.Modern && sim.ReadAcidAim(e,out int ar,out int ac,out bool diverted,out int gate))
                        info.Append($"\n预计落点  {ar+1} 行 {ac+1} 列"+(gate!=0 ? "  ·  穿门" : diverted ? "  ·  引力偏移" : ""));
                    info.Append($"\n酸液  {Number(CanonicalSimulation.AcidRate(e))} / 秒   ·   持续 {Number(CanonicalSimulation.AcidLifetime(e))} 秒");
                }
            }
            if (!inspectedImage && !feeding) info.Append("\n行进速度    "+Number(sim.WalkSpeed(e))+" 格/秒");
            if (!inspectedImage && e.VineAttackTimer>0) info.Append($"\n下次藤网攻击    {e.VineAttackTimer:0.00} 秒");
            if (!feeding && (inspectedImage || e.TypeId!="capacitor"))
            {
                info.Append(inspectedImage || e.Gray ? "\n行动间隔    " : "\n近战间隔    ");
                info.Append(Number(inspectedImage || e.Gray ? e.Interval : sim.ContactDelay(e))+" 秒");
                info.Append("\n行动冷却    "+Number(inspectedImage ? projection.CooldownAt(sim.Time) : System.Math.Max(0,e.AttackCooldown))+" 秒");
            }
            if (!inspectedImage) info.Append("\n核心伤害    "+Number(e.CoreDmg));
            if (e.Regen > 0) info.Append("\n回复    "+Number(e.Regen)+" / 秒");
            state.Append("携带    "+ModList(e.Inherited)+"\n其中锻造    "+ModList(e.ForgedMods));
            if (e.Inherited.Count>0)
            {
                var drops=sim.PreviewPartDrops(e);
                state.Append("\n击杀可入库    "+ModList(drops));
                if (drops.Count<e.Inherited.Count-e.ForgedMods.Count &&
                    sim.Warehouse.Count+drops.Count>=sim.WarehouseCap)
                    state.Append(drops.Count==0 ? "（满仓）" : "（空位不足）");
            }
            if (sim.CurrentField && sim.Outside && e.TypeId=="biter" && !e.Gray)
                state.Append($"\n灰腐残骸    可再继承 {Mathf.Max(0,e.ForgeCapacity-e.Inherited.Count)} 件");
            if (sim.Modern) state.Append($"\n稳定 {e.Stability:0}   ·   质量 {e.Mass}   ·   "+
                Workshop.HandName(inspectedImage && sim.FieldRevision>=2 ? projection.Hand : e.Hand));
            if (sim.Outside && e.MarkTimer>0)
            {
                if (e.Gray) state.Append("\n标记读数    灰腐完成 100%");
                else if (sim.MarkedContact(e,out double rate) is CanonicalUnit host)
                {
                    state.Append("\n"+(inspectedImage ? "本体接触    " : "接触    ")+host.Def.Name+" · "+Workshop.HandName(host.Hand));
                    state.Append($"\n宿主灰腐    {host.Exposure:0.0}%   ·   接触 +{rate:0.###} / 秒");
                }
            }
            if (e.Flying) state.Append("\n飞行");
            if (e.Captive!=0)
            {
                foreach(var host in sim.Units)
                    if (host.Alive && host.Id==e.Captive)
                    {
                        state.Append($"\n附着    {host.Def.Name}  {System.Math.Max(0,e.Grip-sim.Time):0.0} 秒");
                        if (e.HostMass>0) state.Append($"\n含宿主质量 {e.HostMass}    拉离 1.25 格脱落");
                        if (e.GateShot!=0) state.Append("\n跨门附着    关闭通道可解除");
                        break;
                    }
            }
            if (e.SplitThroughSpace) state.Append("\n空间裂解子体    投影威力 25%");
            if (e.CloseAfterMiss) state.Append("\n酸液落空    装填期间向前移动");
            if (!inspectedImage && e.StalledShots>0)
                state.Append(e.AdvancingFire ? "\n酸蚀未能压低耐久    边射边推进" :
                    $"\n耐久未创新低    {e.StalledShots} / {CanonicalEnemy.AcidPatience} 次");
            if (!inspectedImage && !e.Gray && CanonicalSimulation.BlockedPower(e)>1 && !feeding)
                state.Append($"\n受阻 {e.BlockedTime:0.0} 秒    近战 ×{CanonicalSimulation.BlockedPower(e):0.##}");
            if (e.RallyUntil>sim.Time) state.Append($"\n向第 {e.RallyLane+1} 行集结    {e.RallyUntil-sim.Time:0.0} 秒");
            if (e.DivisionAt>0) state.Append($"\n再次分裂    {System.Math.Max(0,e.DivisionAt-sim.Time):0.0} 秒");
            if (e.Power>1 && e.AuraUntil>sim.Time) state.Append($"\n指挥增益    ×{e.Power:0.##}    {e.AuraUntil-sim.Time:0.0} 秒");
            if (e.SupportChannel>0) state.Append($"    ·    {e.SupportChannel} 号门");
            if (e.HasteUntil>sim.Time) Timer(state,"加速",e.HasteUntil-sim.Time);
            if (e.CorrosionEnd>sim.Time && e.Corrosion>0)
            {
                state.Append("\n腐蚀    基础 "+Number(e.Corrosion)+" / 秒    "+Number(e.CorrosionEnd-sim.Time)+" 秒");
                if (e.CorrosionSource!=0)
                {
                    var source=sim.Units.Find(actor=>actor.Id==e.CorrosionSource && actor.Alive);
                    state.Append("\n施加者    "+(source==null ? "已离场" :
                        source.Def.Name+"  "+(source.Row+1)+" 行 "+(source.Col+1)+" 列"));
                }
            }
            if (e.Cloaked(sim.Time)) state.Append("\n隐匿");
            if (d.ControlImmune) state.Append("\n控制免疫");
            if (d.MarkImmune) state.Append("\n标记免疫");
            else if (sim.Modern && CanonicalSimulation.ResistsMark(e))
                state.Append(e.TypeId=="shade" ? "\n抵抗标记显形" : "\n抵抗标记增伤");
            if (e.EatTarget != null) state.Append("\n吞食目标    "+e.EatTarget.Def.Name);
            if (e.ExecuteTarget != null) state.Append("\n处决目标    "+e.ExecuteTarget.Def.Name);
            Timer(state,"吞食",e.EatLeft);
            Timer(state,"眩晕",e.StunTimer);
            Timer(state,sim.Modern && CanonicalSimulation.ResistsMark(e) ? "标记 · 增伤无效" :
                "标记 +"+Number(CanonicalSimulation.MarkBonus(e)*100)+"%",e.MarkTimer);
            Timer(state,"减速",e.SlowTimer);
            Timer(state,"削弱",e.WeakenTimer);
            Timer(state,"伤害降低",e.DamageDebuffTimer);
        }
        if (!inspectedImage && projection!=null)
            state.Append($"\n对应镜像    第 {projection.Lane+1} 行  第 {Number(projection.Col+1)} 列");
        if (u!=null) Timer(state,"投影恢复",u.ImageRecovery);
        if (sim.Lab != null) LabAttributes(info,state);
        attributes.text = info.ToString();
        effectsText.text = state.ToString();
    }
}
