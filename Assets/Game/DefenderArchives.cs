using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GeneGearSim;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class GameBootstrap
{
    const string ActiveProfileKey = "gglf3d.defender";
    static readonly string[] Modes = { "plant", "plant-endless", "human", "human-endless",
        "third", "third-endless", "chaos", "endless" };
    readonly Dictionary<int,Dictionary<string,CampaignSave>> defenders =
        new Dictionary<int,Dictionary<string,CampaignSave>>();
    int profileId, selectedProfile;
    bool archiveOpen;
    VisualElement archiveLayer;
    Button profileButton, useProfile;
    Label profileTitle, profileNote;
    readonly Button[] profileRows = new Button[CampaignSave.ProfileCount];
    readonly Label[] modeRows = new Label[Modes.Length];
    readonly Button[] historyButtons = new Button[Modes.Length];

    void InitArchives()
    {
        profileId = PlayerPrefs.GetInt(ActiveProfileKey,1);
        if (profileId < 1 || profileId > CampaignSave.ProfileCount) profileId = 1;
    }

    Dictionary<string,CampaignSave> Defender(int id)
    {
        if (defenders.TryGetValue(id,out var saves)) return saves;
        string root = Path.Combine(Application.persistentDataPath,"Campaigns");
        saves = new Dictionary<string,CampaignSave>();
        foreach (var mode in Modes) saves.Add(mode,new CampaignSave(root,id,mode));
        defenders.Add(id,saves);
        return saves;
    }

    CampaignSave SaveFor(string faction, bool endless) => Defender(profileId)[CampaignSave.Mode(faction,endless)];
    bool NextEndless(string id) => CampaignSave.NextEndless(SaveFor(id,false),SaveFor(id,true));
    static bool Unlocked(Dictionary<string,CampaignSave> modes)
    {
        bool Passed(string id) => CampaignSave.Qualified(modes[id],modes[CampaignSave.Mode(id,true)]);
        return Passed("plant") && Passed("human") && Passed("third");
    }

    bool OverMenuButton()
    {
        var p = RuntimePanelUtils.ScreenToPanel(profileButton.panel,
            new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y));
        return profileButton.worldBound.Contains(p);
    }

    void BuildArchives(VisualElement root)
    {
        profileButton = MenuAction(root,$"守备者档案   {profileId:00}",OpenArchives);
        profileButton.style.position = Position.Absolute;
        profileButton.style.top = 18;
        profileButton.style.left = 28;
        profileButton.style.width = 184;
        profileButton.style.color = Mint;
        archiveLayer = new VisualElement { name = "DefenderArchives" };
        archiveLayer.style.position = Position.Absolute;
        archiveLayer.style.left = archiveLayer.style.right = archiveLayer.style.top = archiveLayer.style.bottom = 0;
        archiveLayer.style.justifyContent = Justify.Center;
        archiveLayer.style.alignItems = Align.Center;
        archiveLayer.style.backgroundColor = new Color(.005f,.02f,.03f,.80f);
        archiveLayer.style.display = DisplayStyle.None;
        root.Add(archiveLayer);

        var panel = new VisualElement();
        panel.style.width = 792;
        panel.style.maxWidth = Length.Percent(92);
        panel.style.maxHeight = Length.Percent(94);
        panel.style.backgroundColor = Ink;
        panel.style.borderTopWidth = 3;
        panel.style.borderTopColor = Mint;
        panel.style.paddingLeft = panel.style.paddingRight = 30;
        panel.style.paddingTop = panel.style.paddingBottom = 22;
        archiveLayer.Add(panel);
        TextBlock(panel,"守备者档案",28,Color.white);
        TextBlock(panel,"每种协议首局六波，后续进入无尽。续局保留当前模式。",16,Muted,6);
        var tabs = new VisualElement();
        tabs.style.flexDirection = FlexDirection.Row;
        tabs.style.marginTop = 10;
        panel.Add(tabs);
        for (int i=0; i<profileRows.Length; i++)
        {
            int id = i+1;
            var btn = MenuAction(tabs,"",() => PreviewProfile(id));
            btn.style.flexBasis = 0;
            btn.style.flexGrow = 1;
            profileRows[i] = btn;
        }
        var scroll = new ScrollView(ScrollViewMode.Vertical);
        scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        scroll.style.minHeight = 0;
        scroll.style.flexShrink = 1;
        scroll.style.marginTop = 14;
        panel.Add(scroll);
        profileTitle = TextBlock(scroll,"",16,Mint,4);
        for (int i=0; i<Modes.Length; i++)
        {
            string mode = Modes[i];
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexShrink = 0;
            scroll.Add(row);
            var line = TextBlock(row,"",17,Color.white,6);
            line.style.flexGrow = 1;
            line.style.paddingLeft = 14;
            line.style.paddingTop = line.style.paddingBottom = 11;
            line.style.backgroundColor = new Color(.06f,.12f,.14f);
            modeRows[i] = line;
            var history = MenuAction(row,"战报",() => OpenHistory(mode));
            history.style.width = 104;
            history.style.marginTop = 6;
            history.style.height = 44;
            history.style.fontSize = 16;
            historyButtons[i] = history;
        }
        profileNote = TextBlock(scroll,"",15,Muted,12);
        var actions = new VisualElement();
        actions.style.flexDirection = FlexDirection.Row;
        actions.style.marginTop = 12;
        panel.Add(actions);
        var back = MenuAction(actions,"返回    Esc",CloseArchives);
        back.style.flexGrow = 1;
        useProfile = MenuAction(actions,"使用此档案",SelectProfile,true);
        useProfile.style.flexGrow = 1;
    }

    void OpenArchives()
    {
        if (screen != UiScreen.Select || transitioning) return;
        archiveOpen = true;
        archiveLayer.style.display = DisplayStyle.Flex;
        PreviewProfile(profileId);
    }

    void ShowArchiveError(string reason)
    {
        OpenArchives();
        profileNote.style.color = Coral;
        profileNote.text = reason;
    }

    void PreviewProfile(int id)
    {
        selectedProfile = id;
        var modes = Defender(id);
        for (int i=0; i<profileRows.Length; i++)
        {
            int slot = i+1;
            var button = profileRows[i];
            string flag = slot == profileId ? "当前" :
                Defender(slot).Values.Any(s => s.HasProgress || s.Blocked) ? "有记录" : "空档";
            button.text = $"档案 {slot:00}   ·   {flag}";
            button.style.backgroundColor = slot == id ? new Color(.08f,.33f,.25f) : new Color(.095f,.165f,.19f);
            button.style.color = slot == id ? Mint : Color.white;
        }
        long recent = modes.Values.Max(s => s.LastWrite);
        profileTitle.text = recent > 0 ? "最近保存    "+new DateTime(recent,DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd  HH:mm:ss")
            : modes.Values.Any(s => s.Legacy) ? "旧版档案    首次进入对应模式时迁移" : "尚无新版本记录";
        bool mixed = Unlocked(modes);
        for (int i=0; i<Modes.Length; i++)
        {
            var key = Modes[i];
            var save = modes[key];
            string protocol = CampaignSave.Protocol(key);
            bool endless = CampaignSave.Infinite(key);
            bool next = CampaignSave.NextEndless(modes[protocol],modes[CampaignSave.Mode(protocol,true)]);
            string name = GameData.Faction(protocol).Name + (endless ? " · 无尽" : " · 战役");
            bool locked = protocol == "chaos" && !mixed;
            string state = save.Blocked ? "已保护" : locked ? "未解锁" :
                next != endless ? (endless ? "首局后开放" : "已结束") : save.HasRun ?
                (save.Wave > 0 ? $"续局 · 第 {save.Wave} 波" : "旧版续局") : "可开新局";
            modeRows[i].text = $"{name}     {state}     胜 {save.Wins}    负 {save.Losses}    最高守住 {save.Best} 波";
            modeRows[i].style.color = save.Blocked ? Coral : locked || next != endless ? Muted : save.HasRun ? Mint : Color.white;
            var history = historyButtons[i];
            history.style.display = id == profileId ? DisplayStyle.Flex : DisplayStyle.None;
            history.text = save.History.Count == 0 ? "暂无战报" : $"战报 · {save.History.Count}";
            history.SetEnabled(!save.Blocked && save.History.Count > 0);
        }
        var error = modes.Values.FirstOrDefault(s => s.Blocked);
        profileNote.style.color = error == null ? Muted : Coral;
        profileNote.text = error != null ? error.Error : modes.Values.Any(s => s.NeedsRecovery) ?
            "检测到异常存档，进入对应模式时将验证备用进度。" :
            "选择档案后点击协议图标续局。切换档案会保留当前记录。";
        useProfile.text = id == profileId ? "继续使用当前档案" : $"切换到档案 {id:00}";
    }

    void SelectProfile()
    {
        if (!archiveOpen) return;
        if (selectedProfile != profileId)
        {
            if (!SaveRun()) { ShowArchiveError(CurrentSave.Error); return; }
            battleStarted = false;
            profileId = selectedProfile;
            PlayerPrefs.SetInt(ActiveProfileKey,profileId);
            PlayerPrefs.Save();
            profileButton.text = $"守备者档案   {profileId:00}";
            factionWall.SetMixedUnlocked(IsFactionUnlocked("chaos"));
        }
        CloseArchives();
    }

    void CloseArchives()
    {
        archiveOpen = false;
        archiveLayer.style.display = DisplayStyle.None;
        blockPointerFrame = Time.frameCount;
    }
}
