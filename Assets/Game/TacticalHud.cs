using GeneGearSim;
using GeneGearSim.Canonical;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class GameBootstrap
{
    Label deckCount, mapSize, protocolName, waveValue, energyValue, coreValue, killsValue, phaseValue, phaseKey;
    VisualElement protocolMark, mapFrame, coreBar, deckHeader;
    Label emptyDeck;
    Color accent;
    static readonly Color GoldInk = new Color(1f,.8f,.39f);

    static Color ProtocolColor(string id) =>
        ColorUtility.TryParseHtmlString(GameData.Faction(id)?.Color,out var color) ? color : Mint;

    static VisualElement Box(VisualElement parent,string style)
    {
        var el = new VisualElement();
        el.AddToClassList(style);
        parent.Add(el);
        return el;
    }

    static Label Caption(VisualElement parent,string text,string style)
    {
        var label = new Label(text) { pickingMode = PickingMode.Ignore };
        label.AddToClassList(style);
        parent.Add(label);
        return label;
    }

    void BuildDeck(VisualElement root)
    {
        // Paint the opaque fixed header last. ColumnReverse keeps it above the rail
        // in layout and hit testing, even while a scroll transform is changing.
        areaA = Box(root,"deck");
        areaA.style.flexDirection = FlexDirection.ColumnReverse;
        areaA.style.overflow = Overflow.Hidden;
        var clip = Box(areaA,"deck-clip");
        clip.style.flexGrow = 1;
        clip.style.flexBasis = clip.style.minHeight = 0;
        clip.style.overflow = Overflow.Hidden;
        cardRail = new ScrollView(ScrollViewMode.Vertical) {
            name = "DeploymentCards", horizontalScrollerVisibility = ScrollerVisibility.Hidden,
            touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped, mouseWheelScrollSize = 24
        };
        cardRail.style.minHeight = cardRail.style.flexBasis = 0;
        cardRail.style.flexGrow = 1;
        cardRail.style.overflow = cardRail.contentViewport.style.overflow = Overflow.Hidden;
        cardRail.contentViewport.style.minHeight = 0;
        clip.Add(cardRail);
        emptyDeck = Caption(clip,"暂无可部署卡牌\n建造前置建筑后解锁","section-name");
        emptyDeck.style.position = Position.Absolute;
        emptyDeck.style.top = 22;
        emptyDeck.style.left = 12;

        deckHeader = Box(areaA,"deck-header");
        var banner = Box(deckHeader,"protocol-banner");
        protocolMark = Box(banner,"protocol-mark");
        protocolMark.generateVisualContent += DrawProtocol;
        protocolName = Caption(banner,"","protocol-name");
        mapSize = Caption(banner,"","map-size");
        mapFrame = Box(deckHeader,"radar");
        minimapTex = new Texture2D(MinimapCells*16,MinimapCells*16,TextureFormat.RGBA32,false);
        minimapImage = new Image { image = minimapTex, scaleMode = ScaleMode.ScaleToFit };
        minimapImage.style.position = Position.Absolute;
        minimapImage.style.top = minimapImage.style.bottom = 0;
        minimapImage.style.left = minimapImage.style.right = 0;
        mapFrame.Add(minimapImage);
        areaA.RegisterCallback<GeometryChangedEvent>(evt =>
            mapFrame.style.height = Mathf.Clamp(evt.newRect.height*.21f,92,220));

        var tabs = Box(deckHeader,"deck-tabs");
        foreach (var cat in GameData.Categories)
        {
            string id = cat.Id;
            var btn = new Button(() => {
                if (!CanInteract) return;
                tool = CampaignRun.Action.Deploy;
                ClearSelection();
                selectedCategory = id;
                selectedCard = FirstCardInCategory(id);
                RefreshCards();
            }) { name = "Tab-"+id, focusable = false };
            btn.AddToClassList("deck-tab");
            btn.Add(IconElement(ArtMap.CategoryIcon(id),19));
            Caption(btn,cat.Name,"tab-title");
            categoryButtons[id] = btn;
            tabs.Add(btn);
        }
        AddControls(deckHeader);
        var listBar = Box(deckHeader,"deck-heading");
        Caption(listBar,"部署列表","section-name");
        deckCount = Caption(listBar,"","deck-count");
    }

    void DrawProtocol(MeshGenerationContext ctx)
    {
        var pen = ctx.painter2D;
        pen.lineWidth = 2.4f;
        pen.strokeColor = accent;
        var c = protocolMark.contentRect.center;
        if (currentFaction == "plant" || currentFaction == "chaos")
        {
            pen.BeginPath();
            pen.Arc(c,12,Angle.Degrees(0),Angle.Degrees(360));
            pen.Stroke();
        }
        if (currentFaction == "human" || currentFaction == "chaos")
        {
            float r = currentFaction == "chaos" ? 7 : 11;
            pen.BeginPath();
            pen.MoveTo(c+new Vector2(-r,r)); pen.LineTo(c+new Vector2(r,r));
            pen.LineTo(c+new Vector2(r,-r)); pen.LineTo(c-new Vector2(r,r));
            pen.ClosePath(); pen.Stroke();
        }
        if (currentFaction == "third" || currentFaction == "chaos")
        {
            float r = currentFaction == "chaos" ? 5 : 13;
            pen.BeginPath();
            pen.MoveTo(c+Vector2.down*r); pen.LineTo(c+new Vector2(r,r*.8f));
            pen.LineTo(c+new Vector2(-r,r*.8f)); pen.ClosePath(); pen.Stroke();
        }
        else
        {
            pen.fillColor = accent;
            pen.BeginPath(); pen.Arc(c,4,Angle.Degrees(0),Angle.Degrees(360)); pen.Fill();
        }
    }

    void RefreshProtocol()
    {
        accent = ProtocolColor(currentFaction);
        protocolName.text = BattleTitle;
        UpdateLabLayout();
        protocolName.style.color = accent;
        protocolMark.MarkDirtyRepaint();
        deckHeader.style.borderTopColor = accent;
        deckCount.style.color = accent;
        foreach (var pair in categoryButtons)
        {
            bool active = pair.Key == selectedCategory;
            pair.Value.EnableInClassList("is-current",active);
            pair.Value.style.borderBottomColor = active ? accent : Color.clear;
            pair.Value.Q<Label>().style.color = active ? accent : Muted;
        }
        RefreshReadouts();
    }

    CardButtonRefs BuildCard(Button btn,CardDef def)
    {
        btn.name = "Card-"+def.Id;
        btn.focusable = false;
        btn.AddToClassList("deployment");
        var icon = IconElement(ArtMap.CardIcon(def.Id),46);
        btn.Add(icon);
        var body = Box(btn,"card-body");
        var head = Box(body,"card-heading");
        var title = Caption(head,def.Name,"card-name");
        var cost = Caption(head,"","card-cost");
        var detail = Caption(body,"","card-detail");
        var cooldown = Box(btn,"cooldown");
        return new CardButtonRefs {
            Btn=btn, Icon=icon, Title=title, Detail=detail, Cost=cost, Cooldown=cooldown,
            Accent=ProtocolColor(def.Faction)
        };
    }

    static void StyleCard(CardButtonRefs card,CardSlot slot,CardAvailability av,bool selected)
    {
        var tone = card.Accent;
        card.Btn.EnableInClassList("is-current",selected);
        card.Btn.EnableInClassList("unavailable",!av.Available);
        card.Btn.style.borderLeftColor = selected || av.Available ? tone : Color.Lerp(Ink,tone,.38f);
        card.Icon.style.opacity = av.Available ? 1f : .58f;
        card.Title.style.color = selected ? tone : av.Available ? Color.white : Muted;
        card.Cost.text = av.Cost.ToString("0");
        card.Cost.style.color = av.Available ? GoldInk : Muted;
        string reason = av.Reason ?? "";
        card.Detail.text = slot.Cooldown > 0 ? $"冷却  {slot.Cooldown:0.0} 秒" :
            av.Available ? slot.Def.Role : reason;
        card.Cooldown.style.backgroundColor = tone;
        card.Cooldown.style.width = Length.Percent(100*Mathf.Clamp01((float)(slot.Cooldown/System.Math.Max(.01,slot.Def.Cooldown))));
    }

    void BuildReadouts(VisualElement parent)
    {
        hud = Box(parent,"readouts");
        Label Stat(string title,Color color)
        {
            var group = Box(hud,"stat");
            Caption(group,title,"stat-title");
            var value = Caption(group,"","stat-value");
            value.style.color = color;
            return value;
        }
        waveValue = Stat("波次",Color.white);
        energyValue = Stat("能量",GoldInk);
        coreValue = Stat("核心",Mint);
        coreBar = Box(Box(coreValue.parent,"core-track"),"core-fill");
        killsValue = Stat("击杀",Color.white);
        var phase = Box(hud,"phase");
        phaseValue = Caption(phase,"","phase-title");
        phaseKey = Caption(phase,"","phase-key");
        var pause = new Button(() => { if (screen == UiScreen.Battle && !transitioning && run.Active && !paused) SetPaused(true); })
            { text="暂停   Esc",focusable=false };
        pause.AddToClassList("pause-key");
        hud.Add(pause);
        hud.RegisterCallback<GeometryChangedEvent>(evt => hud.EnableInClassList("narrow",evt.newRect.width<970));
    }

    void RefreshReadouts()
    {
        mapSize.text = $"{sim.Rows} × {sim.Cols}";
        waveValue.text = sim.Endless ? $"{sim.ActiveWaveId}  无尽" : $"{sim.ActiveWaveId:00} / {sim.TotalWaves:00}";
        waveValue.style.color = accent;
        energyValue.text = sim.Energy.ToString("0");
        coreValue.text = sim.Core.ToString("0");
        float hp = Mathf.Clamp01((float)(sim.Core/System.Math.Max(1,sim.CoreMax)));
        coreBar.style.width = Length.Percent(hp*100);
        coreBar.style.backgroundColor = coreValue.style.color = hp < .3f ? Coral : Mint;
        killsValue.text = sim.StatKills.ToString();
        bool prep = sim.Phase == SimPhase.Prep && !board.IsExpanding;
        phaseValue.text = board.IsExpanding ? "地图扩张中" : prep ? run.spatialLab ? "自由备战" : $"备战  {Mathf.CeilToInt((float)sim.PrepRemaining)} 秒" :
            run.Active ? "交战中" : sim.Phase == SimPhase.Won ? "防守成功" : "核心失守";
        phaseValue.style.color = prep ? accent : Color.white;
        phaseKey.text = prep ? run.spatialLab ? "空格  开始实验" : "空格  提前开波" : "";
        RefreshLab();
    }
}
