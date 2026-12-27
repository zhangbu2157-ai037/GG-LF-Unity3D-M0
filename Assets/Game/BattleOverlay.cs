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
    bool pinned;
    Label inspectorHint;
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
        MenuAction(panel,"重新开始",() => {
            if (!paused || !NewGame(currentFaction,endless:true)) return;
            SetPaused(false);
            status.text = "新对局已开始";
        });
        MenuAction(panel,"保存并返回主菜单",() => {
            if (!paused) return;
            EnterSelect();
        });
        TextBlock(panel,"重新开始将结束本局并进入无尽模式",14,Muted,16).style.unityTextAlign = TextAnchor.MiddleCenter;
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
        pauseReview.SetEnabled(sim.Reports.Count > 0);
        pauseReview.text = sim.Reports.Count > 0 ? "逐波复盘" : "首波结束后可复盘";
        pauseCaption.text = $"档案 {profileId:00}  ·  "+GameData.Faction(currentFaction).Name+"   ·   第 "+sim.ActiveWaveId+" 波  ·  "+
            (board.IsExpanding ? "地图扩张" : sim.Phase == SimPhase.Prep ? "备战" : "战斗");
        SaveRun();
    }

    bool OnBattleField(Vector2 point)
    {
        if (blockPointerFrame == Time.frameCount || areaA.panel == null) return false;
        var p = RuntimePanelUtils.ScreenToPanel(areaA.panel,new Vector2(point.x,Screen.height-point.y));
        return !areaA.worldBound.Contains(p) && !hud.worldBound.Contains(p) && !status.worldBound.Contains(p)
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
        pinned = false;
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
        inspectorHint.text = "已选中    ·    右键取消";
        inspectorHint.style.color = GoldInk;
        board.SetSelection(selectedUnit?.Id ?? selectedEnemy.Id,selectedEnemy != null,true);
        return true;
    }

    bool InspectAt(Vector2 point)
    {
        if (!board.PickEntity(point,out int id,out bool enemy)) return false;
        if (enemy ? selectedEnemy?.Id == id : selectedUnit?.Id == id) return true;
        HideInspector();
        if (enemy) selectedEnemy = sim.Enemies.Find(e => e.Id == id && e.Alive);
        else selectedUnit = sim.Units.Find(u => u.Id == id && u.Alive);
        if (!HasSelection) return false;
        inspectorHint.text = "左键选中    ·    部署优先";
        inspectorHint.style.color = Muted;
        board.SetSelection(id,enemy);
        inspector.style.display = DisplayStyle.Flex;
        inspector.style.borderTopColor = healthFill.style.backgroundColor = badge.style.color = enemy ? Coral : Mint;
        details.scrollOffset = Vector2.zero;
        if (enemy)
        {
            var d = selectedEnemy.Def;
            badge.text = (selectedEnemy.Elite || d.Elite ? "精英敌人" : "敌方") + "  ·  "+d.Role;
            entityTitle.text = d.Name;
            abilityText.text = string.IsNullOrEmpty(d.Detail) ? d.Desc : d.Detail;
        }
        else
        {
            var d = selectedUnit.Def;
            badge.text = GameData.Faction(d.Faction).Name+"  ·  "+(d.Category == "build" ? "建筑" : "友军");
            entityTitle.text = d.Name;
            abilityText.text = d.Role+"\n"+(string.IsNullOrEmpty(d.Detail) ? d.Desc : d.Detail);
        }
        nextInspectorUpdate = 0;
        RefreshInspector();
        return true;
    }

    static string Number(double n) => n.ToString("0.##");
    static string ModName(string id) => string.IsNullOrEmpty(id) ? "空" : GameData.Mod(id)?.Name ?? id;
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
        double hp = u != null ? u.Hp : e.Hp, max = u != null ? u.MaxHp : e.MaxHp;
        healthLabel.text = "生命    "+Number(hp)+" / "+Number(max);
        healthFill.style.width = Length.Percent(Mathf.Clamp01((float)(hp/System.Math.Max(1,max)))*100);
        var info = new StringBuilder();
        var state = new StringBuilder();
        if (u != null)
        {
            var d = u.Def;
            var cell = sim.Cells[u.Row,u.Col];
            string ground = cell.Prion ? "灰腐" : cell.Terrain == WebTerrain.Root ? "根系" :
                cell.Terrain == WebTerrain.Space ? "空间" : "草坪";
            info.Append($"第 {u.Row+1} 行  ·  第 {u.Col+1} 列  ·  {ground}");
            info.Append($"\n占地  {u.Size} × {u.Size}   ·   等级  {u.Level}");
            info.Append($"\n护盾    {Number(u.ShieldHp)} / {Number(u.ShieldMax)}");
            if (u.Shield > 0) info.Append("\n额外护盾    "+Number(u.Shield));
            info.Append($"\n攻击  {Number(u.Damage)}   ·   射程  {Number(u.Range)} 格");
            if (u.Interval > 0) info.Append("\n攻击间隔    "+Number(u.Interval)+" 秒");
            info.Append("\n行动冷却    "+Number(u.Cooldown)+" 秒");
            info.Append("\n部署费用    "+Number(sim.EffectiveCost(d)));
            if (d.EnergyPerSecond != 0) info.Append("\n基础能量收支    "+Number(d.EnergyPerSecond)+" / 秒");
            if (u.Ability == "obs_curvature") info.Append("\n曲率消耗    "+Number(u.CurveDrain)+" / 秒");
            state.Append("稳定性  "+Number(u.Stability)+"   ·   "+(u.EnergyActive ? "供能正常" : "供能不足"));
            state.Append("\nG 槽    "+ModName(u.ModG)+"\nM 槽    "+ModName(u.ModM));
            if (d.Faction == "plant") state.Append("\n共生等级    "+u.SynergyLevel);
            if (u.HeadCount > 0) state.Append("    射手头数    "+u.HeadCount);
            if (d.Faction == "third") state.Append("\n观测态    "+(!u.ObsHigh && !u.ObsScatter && !u.ObsSpace ? "静默" : "")+
                (u.ObsSpace ? "空间 " : "")+(u.ObsHigh ? "高能 " : "")+(u.ObsScatter ? "散射" : ""));
            if (u.ImmuneReality) state.Append("\n现实免疫");
            if (u.MoveDuration > 0) state.Append("\n移动中");
            Timer(state,"压制",u.SuppressTimer);
            Timer(state,"虚化",u.PhaseTimer);
            Timer(state,"急速",u.HasteTimer);
            Timer(state,"电磁激活",u.EmpActivationTimer);
        }
        else
        {
            var d = e.Def;
            info.Append($"第 {e.Row+1} 行  ·  列坐标 {Number(e.ColF+1)}");
            info.Append($"\n攻击  {Number(e.Damage)}   ·   移速  {Number(e.Speed)} 格/秒");
            info.Append($"\n攻击间隔    {Number(e.Interval)} 秒");
            info.Append("\n攻击冷却    "+Number(e.AttackCooldown)+" 秒");
            info.Append("\n核心伤害    "+Number(e.CoreDmg));
            if (d.Range > 0) info.Append("\n射程    "+Number(d.Range)+" 格");
            if (e.Regen > 0) info.Append("\n回复    "+Number(e.Regen)+" / 秒");
            state.Append("继承    "+ModList(e.Inherited)+"\n锻造    "+ModList(e.ForgedMods));
            if (d.ControlImmune) state.Append("\n控制免疫");
            if (d.MarkImmune) state.Append("\n标记免疫");
            if (e.EatTarget != null) state.Append("\n吞食目标    "+e.EatTarget.Def.Name);
            if (e.ExecuteTarget != null) state.Append("\n处决目标    "+e.ExecuteTarget.Def.Name);
            Timer(state,"吞食",e.EatLeft);
            Timer(state,"眩晕",e.StunTimer);
            Timer(state,"标记 +"+Number(e.MarkAmount*100)+"%",e.MarkTimer);
            Timer(state,"减速",e.SlowTimer);
            Timer(state,"削弱",e.WeakenTimer);
            Timer(state,"伤害降低",e.DamageDebuffTimer);
        }
        attributes.text = info.ToString();
        effectsText.text = state.ToString();
    }
}
