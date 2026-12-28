using System.Text;
using GeneGearSim;
using GeneGearSim.Canonical;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class GameBootstrap
{
    const string LabTitle = "空间实验室";
    static readonly string[] EdgeNames = { "右边", "下边", "左边", "上边" };
    static readonly Color PortalInk = new Color(.36f,.92f,1);
    Button labButton, again, gateA, gateB, edgeA, edgeB, gatePower, mirrorPower, gravityPower, startLab;
    Label restartHint, labStage, labGuide, labPower, labResults;
    VisualElement labStrip;
    string BattleTitle => OnExpedition ? sim.Plan.Site.Name : run.spatialLab ? LabTitle : GameData.Faction(currentFaction).Name;

    bool RestartBattle() => !OnExpedition && NewGame(currentFaction,endless:!run.spatialLab,spatialLab:run.spatialLab);

    void BuildLabEntry(VisualElement root)
    {
        labButton = MenuAction(root,"观测协议   /   空间实验室",() => {
            if (screen == UiScreen.Select && !archiveOpen && !transitioning) EnterBattle("third",true);
        });
        labButton.name = "SpatialLab";
        labButton.style.position = Position.Absolute;
        labButton.style.top = 18;
        labButton.style.right = 28;
        labButton.style.width = 245;
        labButton.style.borderLeftWidth = 3;
        labButton.style.borderLeftColor = ProtocolColor("third");
        labButton.style.color = PortalInk;
    }

    void BuildLabStrip(VisualElement parent)
    {
        labStrip = Box(parent,"lab-strip");
        labStrip.name = "LabControls";
        labStrip.style.display = DisplayStyle.None;
        var row = Box(labStrip,"lab-controls");
        Button Key(string name,System.Action action)
        {
            var btn = new Button(() => {
                if (!CanInteract || !run.spatialLab) return;
                blockPointerFrame = Time.frameCount;
                action();
            }) { name=name, focusable=false };
            btn.AddToClassList("lab-key");
            row.Add(btn);
            return btn;
        }
        gateA = Key("NumberA",() => ChangePortal(0,false));
        edgeA = Key("EdgeA",() => ChangePortal(0,true));
        gateB = Key("NumberB",() => ChangePortal(1,false));
        edgeB = Key("EdgeB",() => ChangePortal(1,true));
        gateA.AddToClassList("lab-number");
        gateB.AddToClassList("lab-number");
        gatePower = Key("Pair",() => ToggleDevice(LabCircuit.Gates,!sim.Lab.Linked));
        mirrorPower = Key("Mirror",() => ToggleDevice(LabCircuit.Mirror,!sim.Lab.Reflecting));
        gravityPower = Key("Gravity",() => ToggleDevice(LabCircuit.Gravity,!sim.Lab.Pulling));
        labPower = Caption(row,"","lab-load");
        startLab = Key("StartLab",EarlyWave);
        startLab.AddToClassList("lab-start");
        var readout = Box(labStrip,"lab-controls");
        labStage = Caption(readout,"","lab-stage");
        labGuide = Caption(readout,"","lab-guide");
        labResults = Caption(readout,"","lab-results");
        labStrip.RegisterCallback<GeometryChangedEvent>(e => labStrip.EnableInClassList("compact",e.newRect.width < 1070));
    }

    void UpdateLabLayout()
    {
        labStrip.style.display = run.spatialLab ? DisplayStyle.Flex : DisplayStyle.None;
        inspector.style.top = run.spatialLab ? 144 : 64;
        again.text = run.spatialLab ? "再次实验" : "再来一局 · 无尽";
        // This loadout has no mobile units and no part rewards. Position changes use the bench.
        inventory.style.display = orderButtons[CampaignRun.Action.Move].style.display =
            run.spatialLab ? DisplayStyle.None : DisplayStyle.Flex;
    }

    void ChangePortal(int end,bool turn)
    {
        var lab = sim.Lab;
        var port = end == 0 ? lab.A : lab.B;
        int number = turn ? port.Number : port.Number%SpatialLab.Channels+1;
        int side = (int)port.Edge;
        if (turn)
        {
            for (int n=0;n<4;n++)
            {
                side = (side+1)%4;
                if (lab.CanFace(port,(CellEdge)side)) break;
            }
        }
        CommitDevice(run.Issue(CampaignRun.Action.ConfigureGate,end,side,id:number));
    }

    void ToggleDevice(LabCircuit circuit,bool on) =>
        CommitDevice(run.Issue(CampaignRun.Action.SetCircuit,(int)circuit,on ? 1 : 0));

    void CommitDevice(bool accepted)
    {
        if (accepted) dirty = true;
        status.text = accepted ? LabInstruction() : sim.LastError;
        RefreshLab();
    }

    string LabInstruction()
    {
        var lab = sim.Lab;
        if (lab.State == LinkState.Missing) return "从建筑栏补建观测节点或从备战席放回节点，再手动开门。";
        if (!lab.Paired) return "两扇门编号不同，已停止传送和扣能。点击 A、B 的编号，使两侧数字相同。";
        if (lab.LinkTripped) return "供能不足，两端已安全关闭。积攒 4 能量后可手动开门。";
        if (lab.MirrorReady && lab.MirrorTripped) return "双面镜已断能。积攒 2 能量后可手动重启，关闭传送门可以降低负载。";
        if (!lab.LinkEnabled) return "传送门已关闭。需要换位置时先召回节点，再用备战席重新部署。";
        if (lab.MirrorReady && !lab.Reflecting) return "双面镜已关闭。部署相位锚并开启镜面后才能形成投影。";
        if (sim.ActiveWaveId == 1) return "点击编号或边线切换。敌人从门外穿过边线时改道，每扇门消耗 2 能量/秒。备战期间暂停计费。";
        if (sim.ActiveWaveId == 2) return "镜面两侧的标记观察者会投射出青色分身。敌方橙色复制体与本体共享生命，可用电磁震荡命中。";
        return "M1 为轻型，M3 为重型。首秒偏移只比较前两组等速敌人。能量紧张时可关闭双面镜。";
    }

    void RefreshLab()
    {
        var lab = sim.Lab;
        if (lab == null || labStrip == null) return;
        void End(EdgePortal port,string name,Button number,Button edge)
        {
            number.text = name+"  #"+port.Number;
            edge.text = port.Present ? EdgeNames[(int)port.Edge] : "缺失";
            number.style.color = lab.Paired ? PortalInk : GoldInk;
            number.SetEnabled(port.Present);
            edge.SetEnabled(port.Present);
        }
        End(lab.A,"A",gateA,edgeA);
        End(lab.B,"B",gateB,edgeB);
        gatePower.SetEnabled(lab.Paired);
        gatePower.text = lab.Linked ? "传送门 · 开" : lab.State == LinkState.Unpaired ? "编号不同" :
            lab.State == LinkState.Missing ? "缺少节点" : lab.State == LinkState.NoPower ? "断能 · 重启" : "传送门 · 关";
        gatePower.style.color = lab.Linked ? PortalInk : GoldInk;
        mirrorPower.SetEnabled(lab.MirrorReady && lab.Anchor != null);
        mirrorPower.text = !lab.MirrorReady ? "镜面 · Ⅱ" : lab.Anchor == null ? "缺少相位锚" :
            lab.Reflecting ? "镜面 · 开" : lab.MirrorTripped ? "镜面 · 断能" : "镜面 · 关";
        mirrorPower.style.color = lab.Reflecting ? accent : lab.MirrorTripped ? GoldInk : Muted;
        gravityPower.SetEnabled(lab.FieldReady && lab.Collector != null);
        gravityPower.text = !lab.FieldReady ? "引力 · Ⅲ" : lab.Collector == null ? "缺少观察者" :
            lab.Pulling ? "引力 · 开" : "引力 · 关";
        gravityPower.style.color = lab.Pulling ? Mint : Muted;
        bool prep = sim.Phase == SimPhase.Prep;
        labPower.text = prep ? $"开波负载  {lab.Load:0}/秒" : $"负载 {lab.Load:0}/秒   净值 {sim.EnergyPerSecond():+0.0;-0.0;0}";
        labPower.style.color = lab.LinkTripped || lab.MirrorTripped ? Coral : GoldInk;
        int wave = sim.ActiveWaveId;
        startLab.style.display = prep ? DisplayStyle.Flex : DisplayStyle.None;
        startLab.text = $"开始第 {wave} 波";
        labStage.text = wave == 1 ? "01    边线传送" : wave == 2 ? "02    双面镜" : "03    质量与引力";
        labGuide.text = lab.LinkTripped ? "门已断能。恢复 4 能量后点击重启。" :
            lab.State == LinkState.Missing ? "门已关闭。补齐节点，手动重启。" :
            !lab.Paired ? "点击两端的编号，使 A 和 B 同号。" :
            lab.MirrorTripped ? "镜面已断能。恢复 2 能量后可重新开启。" :
            wave == 1 ? "第 1 行来袭。敌人穿过边线后从同号门外侧出现。" :
            wave == 2 ? "青色友军协防，击破橙色复制体可同步消灭本体。" :
            "轻敌更易向中线偏移。在第 3 行左侧补充两名射手。";
        var w = lab.Wave;
        labResults.text = prep ? "备战期间免维护费" :
            wave == 1 ? $"改道  {w.Crossings}    {w.Route}" :
            wave == 2 ? $"投影开火  {w.MirrorShots}    联动击杀  {w.LinkedKills}" :
            $"首秒偏移   M1 {MeanShift(w,false)}    M3 {MeanShift(w,true)}";
    }

    static string MeanShift(SpatialReport report,bool heavy)
    {
        int n = heavy ? report.HeavyCount : report.LightCount;
        return n == 0 ? "—" : ((heavy ? report.HeavyShift : report.LightShift)/n).ToString("0.00")+" 格";
    }

    void DescribeProjection()
    {
        bool hostile=selectedEnemy!=null;
        badge.style.color=healthFill.style.backgroundColor=inspector.style.borderTopColor=hostile ? GoldInk : PortalInk;
        if (hostile)
        {
            badge.text="敌方复制体   /   共享生命";
            abilityText.text="优先攻击同格附近的友方投影。击破本体或复制体会同时消灭两者，只结算一次击杀和掉落。\n本体    "+abilityText.text;
            return;
        }
        var u=selectedUnit;
        string role="拦截";
        string rule="只阻挡敌方复制体。";
        if (sim.Modern && (u.Ability=="ark_shieldman" || u.Ability=="obs_chrono"))
        {
            role="支援";
            rule+="修复范围内完整度比例最低的其他友方投影。";
        }
        else if (sim.Modern && u.Ability=="obs_freq")
        {
            role="降稳";
            rule+="命中时对目标降稳 5 点，不造成直接伤害。";
        }
        else if (sim.ActionInterval(u,true)>0 && u.Damage>0)
        {
            role="独立开火";
            rule+="每击基础威力为本体的 65%。";
            if (sim.FieldRevision>=2 && sim.NarrowFront && u.Ability=="ark_sniper") rule+="按投影手性确定偏转方向。";
        }
        badge.text="友方投影   /   "+role;
        abilityText.text=rule+"完整度为本体生命上限的 35%。破碎后本体虚化 3 秒"+
            (sim.Modern ? "，相位锚处于散射态时缩短至 1.5 秒。" : "。");
    }

    void DescribeLabEntity()
    {
        if (selectedUnit != null)
        {
            switch (selectedUnit.Ability)
            {
                case "obs_node":
                    abilityText.text = "边线传送门\n两端编号相同且通电后，敌人从外侧穿入边线即会改道。每个敌人仅通过一次。每端额外消耗 2 能量/秒。";
                    break;
                case "obs_phase":
                    abilityText.text = "双面镜\n第二波起，沿锚点相邻边线映射两侧的标记观察者与敌人，向左右各延伸 3 格。维持镜面消耗 2 能量/秒。\n"+abilityText.text;
                    break;
                case "obs_space":
                    abilityText.text = "第三波起持续牵引范围内的敌人，使其向自身所在行聚集。相同位置下，质量 3 的敌人只受到质量 1 敌人三分之一的加速度。";
                    break;
            }
        }
    }

    void LabAttributes(StringBuilder info,StringBuilder state)
    {
        var u = selectedUnit;
        var e = selectedEnemy;
        var lab = sim.Lab;
        info.Append($"\n质量    {u?.Mass ?? e.Mass}");
        if (u == null)
        {
            sim.FieldAcceleration(e.PosRow,e.ColF,e.Mass,out double pull,out _);
            if (lab.FieldReady) info.Append($"\n行向加速度    {Number(pull)} 格/秒²\n行向速度    {Number(e.DriftRow)} 格/秒");
            if (e.Transited) state.Append("\n已通过传送门");
            return;
        }
        if (u == lab.A.Node || u == lab.B.Node)
        {
            var port = u == lab.A.Node ? lab.A : lab.B;
            info.Append($"\n传送门    {(port == lab.A ? "A" : "B")} #{port.Number}    {EdgeNames[(int)port.Edge]}");
            state.Append(lab.Linked ? "\n传送门已连接" : "\n传送门未连接");
        }
        else if (u == lab.Anchor) state.Append(lab.Reflecting ? "\n双面镜已开启" : "\n双面镜待机");
        else if (u == lab.Collector) state.Append(lab.Pulling ? "\n引力场已开启" : "\n引力场待机");
    }

    string LabRecap()
    {
        int jumps = 0, linked = 0, stops = 0;
        foreach (var report in sim.Reports)
        {
            jumps += report.Spatial.Crossings;
            linked += report.Spatial.LinkedKills;
            stops += report.Spatial.SafeClosures;
        }
        return $"实验记录    改道 {jumps}    联动击杀 {linked}    安全关闭 {stops}" +
            $"\n击杀 {sim.StatKills}    漏防 {sim.StatLeaks}    核心 {sim.Core:0.#}/{sim.CoreMax}";
    }

    void ShowLabReport(WaveReport report)
    {
        var w = report.Spatial;
        TextBlock(reviewBody,"空间实验记录",16,PortalInk,14);
        TextBlock(reviewBody,$"开波    A #{w.NumberA} {EdgeNames[(int)w.EdgeA]}    B #{w.NumberB} {EdgeNames[(int)w.EdgeB]}      改道 {w.Crossings} 次" +
            (w.Route == "" ? "" : "      最后路线  "+w.Route),16,Color.white,6);
        TextBlock(reviewBody,$"峰值负载 {w.PeakLoad:0}/秒    累计耗能 {w.EnergySpent:0.#}    其中传送门 {w.GateEnergy:0.#}    调整门 {w.PairChanges} 次",16,Muted,5);
        if (w.SafeClosures > 0) TextBlock(reviewBody,$"安全关闭    失去节点 {w.NodeLosses}    门断能 {w.PowerTrips}    镜面断能 {w.MirrorTrips}",16,GoldInk,5);
        if (report.Wave >= 2) TextBlock(reviewBody,$"生成复制体 {w.EnemyCopies}    投影开火 {w.MirrorShots}    联动击杀 {w.LinkedKills}    投影破碎 {w.ImagesLost}",16,Muted,5);
        if (report.Wave >= 3) TextBlock(reviewBody,$"首秒平均偏移    质量 1  {MeanShift(w,false)}（{w.LightCount}）    质量 3  {MeanShift(w,true)}（{w.HeavyCount}）",16,Mint,5);
    }
}
