using System;
using System.Collections.Generic;
using System.Linq;
using GeneGearSim;
using GeneGearSim.Canonical;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class GameBootstrap
{
    VisualElement reviewLayer;
    ScrollView reviewBody;
    Label reviewTitle, reviewSummary, reviewAdvice;
    Button pauseReview, previousWave, nextWave;
    int reviewIndex;
    IReadOnlyList<WaveReport> reviewWaves;
    Label reviewHeader;
    Button olderMatch, newerMatch;
    CampaignSave historySave;
    List<WaveReport>[] matches;
    int matchIndex;
    string historyMode;

    void BuildReview(VisualElement root)
    {
        reviewLayer = new VisualElement { name = "WaveReview" };
        reviewLayer.style.position = Position.Absolute;
        reviewLayer.style.left = reviewLayer.style.right = reviewLayer.style.top = reviewLayer.style.bottom = 0;
        reviewLayer.style.backgroundColor = new Color(.005f,.02f,.03f,.86f);
        reviewLayer.style.alignItems = Align.Center;
        reviewLayer.style.justifyContent = Justify.Center;
        reviewLayer.style.display = DisplayStyle.None;
        root.Add(reviewLayer);

        var panel = new VisualElement();
        panel.style.backgroundColor = Ink;
        panel.style.borderTopWidth = 3;
        panel.style.borderTopColor = Mint;
        panel.style.width = 820;
        panel.style.maxWidth = Length.Percent(92);
        panel.style.height = Length.Percent(84);
        panel.style.maxHeight = 750;
        panel.style.paddingLeft = panel.style.paddingRight = 30;
        panel.style.paddingTop = panel.style.paddingBottom = 22;
        reviewLayer.Add(panel);
        reviewHeader = TextBlock(panel,"",15,Mint);
        reviewTitle = TextBlock(panel,"",28,Color.white,6);
        reviewSummary = TextBlock(panel,"",17,Muted,8);
        reviewAdvice = TextBlock(panel,"",18,Mint,14);
        reviewBody = new ScrollView(ScrollViewMode.Vertical);
        reviewBody.style.flexGrow = 1;
        reviewBody.style.minHeight = 0;
        reviewBody.style.marginTop = reviewBody.style.marginBottom = 12;
        reviewBody.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        panel.Add(reviewBody);

        var nav = new VisualElement();
        nav.style.flexDirection = FlexDirection.Row;
        nav.style.flexShrink = 0;
        panel.Add(nav);
        olderMatch = MenuAction(nav,"上一局",() => ShowMatch(matchIndex + 1));
        newerMatch = MenuAction(nav,"下一局",() => ShowMatch(matchIndex - 1));
        previousWave = MenuAction(nav,"上一波",() => ShowWave(reviewIndex - 1));
        nextWave = MenuAction(nav,"下一波",() => ShowWave(reviewIndex + 1));
        var close = MenuAction(nav,"返回    Esc",CloseReview,true);
        foreach (var button in new[] { olderMatch,newerMatch,previousWave,nextWave,close })
        {
            button.style.flexGrow = 1;
            button.style.flexBasis = 0;
        }
        nextWave.style.marginLeft = nextWave.style.marginRight = 10;
    }

    void CloseReview()
    {
        blockPointerFrame = Time.frameCount;
        historySave = null;
        matches = null;
        reviewWaves = null;
        if (reviewLayer != null) reviewLayer.style.display = DisplayStyle.None;
    }

    void OpenReview()
    {
        if ((!paused && run.Active) || sim.Reports.Count == 0) return;
        reviewHeader.text = "副官复盘    /    已结束波次";
        olderMatch.style.display = newerMatch.style.display = DisplayStyle.None;
        reviewWaves = sim.Reports;
        reviewLayer.style.display = DisplayStyle.Flex;
        ShowWave(sim.Reports.Count - 1);
    }

    void OpenHistory(string mode)
    {
        if (!archiveOpen || selectedProfile != profileId) return;
        var save = Defender(profileId)[mode];
        if (save.Blocked || save.History.Count == 0) return;
        historyMode = GameData.Faction(CampaignSave.Protocol(mode)).Name + (CampaignSave.Infinite(mode) ? " · 无尽" : " · 战役");
        historySave = save;
        matches = save.History.Select(m => WaveReport.Unpack(m.waves)).ToArray();
        reviewLayer.BringToFront();
        reviewLayer.style.display = DisplayStyle.Flex;
        olderMatch.style.display = newerMatch.style.display = DisplayStyle.Flex;
        ShowMatch(0);
    }

    void ShowMatch(int index)
    {
        if (matches == null || index < 0 || index >= matches.Length) return;
        var match = historySave.History[index];
        var time = new DateTime(match.utc,DateTimeKind.Utc).ToLocalTime();
        reviewHeader.text = $"{historyMode}    {matches.Length-index}/{matches.Length}    {time:yyyy-MM-dd HH:mm}" +
            $"    {(match.won ? "通关" : "失守")}    种子 {match.seed}";
        olderMatch.SetEnabled(index+1 < matches.Length);
        newerMatch.SetEnabled(index > 0);
        int wave = reviewWaves == null ? -1 : reviewWaves[reviewIndex].Wave;
        matchIndex = index;
        var waves = matches[index];
        reviewWaves = waves;
        int same = waves.FindIndex(w => w.Wave == wave);
        ShowWave(same >= 0 ? same : waves.Count-1);
    }

    void CompareLanes(int wave)
    {
        var samples = matches.SelectMany(m => m).Where(w => w.Wave == wave).ToList();
        var leaks = samples.SelectMany(w => w.Breaches).ToList();
        int first = leaks.Count(b => b.Lane == 1);
        TextBlock(reviewBody,$"第 {wave} 波对照    ·    有记录的 {samples.Count} 局中，第 1 行突破 {first} 次，共突破 {leaks.Count} 次",16,Mint);
        if (leaks.Count > 0)
            TextBlock(reviewBody,string.Join("     ",leaks.GroupBy(b => b.Lane).OrderBy(g => g.Key)
                .Select(g => $"第 {g.Key} 行  {g.Count()} 次  −{g.Sum(b => b.CoreLoss):0.#}")),16,Muted,6);
    }

    static string SourceName(string id, bool enemy) =>
        (enemy ? GameData.Enemy(id)?.Name : GameData.Card(id)?.Name) ?? id;

    static string Roster(Dictionary<string,int> units, bool enemy)
    {
        if (units.Count == 0) return "无";
        return string.Join("    ",units.OrderByDescending(p => p.Value).ThenBy(p => p.Key,StringComparer.Ordinal)
            .Select(p => SourceName(p.Key,enemy)+" ×"+p.Value));
    }

    void DamageRow(string title, Dictionary<string,double> damage, bool enemy)
    {
        TextBlock(reviewBody,title,16,enemy ? Coral : Mint,14);
        var sorted = damage.OrderByDescending(p => p.Value).ThenBy(p => p.Key,StringComparer.Ordinal);
        TextBlock(reviewBody,damage.Count == 0 ? "无" : string.Join("     ",sorted.Select(p =>
            SourceName(p.Key,enemy)+"  "+p.Value.ToString("0.#"))),17,Color.white,4);
    }

    void ShowWave(int index)
    {
        if (reviewWaves == null || index < 0 || index >= reviewWaves.Count) return;
        reviewIndex = index;
        previousWave.SetEnabled(index > 0);
        nextWave.SetEnabled(index + 1 < reviewWaves.Count);
        var w = reviewWaves[index];
        reviewTitle.text = $"第 {w.Wave} 波    {(w.Lost ? "核心失守" : "防守成功")}";
        reviewSummary.text = $"击杀 {w.Kills}     漏防 {w.Breaches.Count}     核心 {w.StartCore:0.#} → {w.EndCore:0.#}" +
            (w.Repair > 0 ? $"（修复 +{w.Repair:0.#}）" : "") + $"     波末能量 {w.EndEnergy:0.#}";
        var lane = w.Breaches.GroupBy(b => b.Lane).OrderByDescending(g => g.Sum(b => b.CoreLoss)).FirstOrDefault();
        reviewAdvice.style.color = lane == null ? Mint : Coral;
        reviewAdvice.text = lane == null ? "本波没有敌人突破防线。" :
            $"优先检查第 {lane.Key} 行，共有 {lane.Count()} 次突破，核心损失 {lane.Sum(b => b.CoreLoss):0.#} 点。";
        reviewBody.Clear();
        if (matches != null) CompareLanes(w.Wave);
        DamageRow("我方造成的生命伤害",w.Dealt,false);
        DamageRow("敌方造成的生命伤害",w.Taken,true);
        TextBlock(reviewBody,"战场兵力",16,Mint,16);
        TextBlock(reviewBody,"开场友军    "+Roster(w.Initial,false),16,Muted,6);
        TextBlock(reviewBody,"波末友军    "+Roster(w.Surviving,false),16,Muted,6);
        TextBlock(reviewBody,"敌方入场    "+Roster(w.Spawned,true),16,Muted,6);
        if (w.Remaining.Count > 0) TextBlock(reviewBody,"波末敌人    "+Roster(w.Remaining,true),16,Muted,6);
        if (lane != null)
        {
            TextBlock(reviewBody,"漏防明细    /    开波后时间与经过的行",16,Coral,16);
            foreach (var b in w.Breaches)
                TextBlock(reviewBody,$"{b.Seconds:0.00} 秒    {SourceName(b.Enemy,true)}    第 {b.Route.Replace(">", " → ")} 行" +
                    $"    剩余生命 {b.Hp:0.#}    核心 −{b.CoreLoss:0.#}",16,Color.white,6);
        }
        TextBlock(reviewBody,"伤害只计实际扣除的生命，含吞食，不计护盾和溢出伤害。",14,Muted,14);
        reviewBody.scrollOffset = Vector2.zero;
    }
}
