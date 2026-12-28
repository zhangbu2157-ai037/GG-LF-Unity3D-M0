using System;
using GeneGearSim;
using GeneGearSim.Canonical;
using GeneGearView;
using UnityEngine;
using UnityEngine.UIElements;
using Order = GeneGearSim.Canonical.CampaignRun.Action;

public sealed partial class GameBootstrap
{
    static SliderInt Adjust(VisualElement row,int min,int max,int value,Action<int> change)
    {
        var slider=new SliderInt(min,max) { value=value };
        slider.style.width=Length.Percent(38); slider.style.height=38;
        row.Add(slider);
        var display=TextBlock(row,value.ToString(),17,GoldInk);
        display.style.width=48; display.style.unityTextAlign=TextAnchor.MiddleCenter;
        slider.RegisterValueChangedCallback(evt=>{ display.text=evt.newValue.ToString(); change(evt.newValue); });
        return slider;
    }
    void Relight(int brightness)
    {
        PresentationOptions.Illuminate(brightness,board.GetComponentInChildren<Light>(true),
            factionWall.GetComponentInChildren<Light>(true));
    }
    void SaveOptions()
    {
        PlayerPrefs.Save();
        PresentationOptions.Apply();
        Relight(DisplayBrightness.Read());
    }
    void Preferences()
    {
        IdentityOptions();
        DeskHeading("画面与操作    /    v"+Application.version,"亮度和启动器共用配置。音效与画质保存在本机。副官提示按守备者独立设置。");
        var q=DeskInfo(deskBody,"画质","阴影、抗锯齿与远景细节",Mint);
        string[] quality={"流畅","均衡","精细"};
        for(int i=0;i<3;i++)
        {
            int n=i;
            DeskButton(q,quality[n],()=>{ PlayerPrefs.SetInt(PresentationOptions.TierKey,n); SaveOptions(); DrawDesk(); },
                n==PresentationOptions.Tier,90);
        }
        var b=DeskInfo(deskBody,"亮度","默认 50，调整后立即预览。",GoldInk);
        Adjust(b,0,100,DisplayBrightness.Read(),v=>{
            if (DisplayBrightness.Save(v)) Relight(v);
            else deskNote.text="无法写入亮度设置";
        }).name="Brightness";
        var s=DeskInfo(deskBody,"战场音效","拉至 0 静音",PortalInk);
        Adjust(s,0,100,PresentationOptions.Volume,v=>{
            PlayerPrefs.SetInt(PresentationOptions.SoundKey,v); PresentationOptions.Apply();
        }).name="Sound";
        var sparks=DeskInfo(deskBody,"飞溅特效","关闭额外火花与碎屑，保留攻击、命中和危险范围。",PortalInk);
        DeskButton(sparks,PresentationOptions.Sparks ? "已开启" : "已关闭",()=>{
            PlayerPrefs.SetInt(PresentationOptions.SparksKey,PresentationOptions.Sparks ? 0 : 1);
            SaveOptions(); DrawDesk();
        }).name="Sparks";
        var touch=DeskInfo(deskBody,"扩大拾取范围","鼠标使用触摸尺寸的拾取范围，手指滑动始终使用大范围。",Mint);
        DeskButton(touch,PresentationOptions.LargeTouch ? "已开启" : "已关闭",()=>{
            PlayerPrefs.SetInt(PresentationOptions.TouchKey,PresentationOptions.LargeTouch ? 0 : 1);
            SaveOptions(); DrawDesk();
        });
        var camera=DeskInfo(deskBody,"核心受击震动","战场滚轮缩放，中键拖动，Home 复位。触屏双指缩放与移动。",PortalInk);
        DeskButton(camera,PresentationOptions.Shake ? "已开启" : "已关闭",()=>{
            PlayerPrefs.SetInt(PresentationOptions.ShakeKey,PresentationOptions.Shake ? 0 : 1);
            SaveOptions(); DrawDesk();
        }).name="CameraPulse";
        DeskButton(deskBody,"恢复默认设置",()=>{
            PlayerPrefs.DeleteKey(PresentationOptions.TierKey); PlayerPrefs.DeleteKey(PresentationOptions.TouchKey);
            PlayerPrefs.DeleteKey(PresentationOptions.SoundKey); PlayerPrefs.DeleteKey(PresentationOptions.ShakeKey);
            PlayerPrefs.DeleteKey(PresentationOptions.SparksKey);
            bool saved=DisplayBrightness.Save(DisplayBrightness.Default);
            SaveOptions(); DrawDesk();
            if (!saved) deskNote.text="亮度恢复失败，其他设置已恢复";
        },false,172);
        WebImportOptions();
    }

    void FieldGuide()
    {
        var tabs=DeskRow(deskBody);
        string[] names={"共生","方舟","观测","混沌","改造","敌人","制备","关卡"};
        for(int i=0;i<names.Length;i++)
        {
            int tab=i;
            DeskButton(tabs,names[i],()=>{deskFilter=tab;DrawDesk(true);},deskFilter==i,0).name="Guide"+i;
        }
        if (deskFilter==5) { EnemyGlossary(); return; }
        if (deskFilter==6) { ProductGuide(); return; }
        if (deskFilter==7) { SiteGuide(); return; }
        if (deskFilter==4)
        {
            DeskHeading("读懂战场","血条下方的箭头表示左旋或右旋，方块表示中性。金线一根为匹配单锁，两根为双锁。紫条是灰腐进程，红色下箭头提示过载或查封。");
            foreach(var key in Workshop.Basic)
            {
                var mod=Workshop.Mod(key);
                string source=GameData.Mod(key)!=null ? "初始" : "研发";
                DeskInfo(deskBody,mod.Slot+"   /   "+mod.Name+"    ·    "+source,Workshop.Effect(key,!deskBattle || sim.CurrentField)+"\n代价   "+BattleManual.Drawback(key)+
                    "    ·    继承   "+BattleManual.Inherit(key),mod.Slot=="G" ? Mint : PortalInk);
            }
            return;
        }
        var faction=GameData.Faction(ResearchLedger.Protocols[deskFilter]);
        DeskHeading(faction.Name,BattleManual.Passive(faction.Id));
        foreach(var d in BattleManual.Cards())
        {
            if (d.Faction!=faction.Id) continue;
            string req=BattleManual.Requires(d);
            if (req.Length>0) req="    前置 "+req;
            DeskInfo(deskBody,$"{d.Name}    ·    能量 {d.Cost}    冷却 {d.Cooldown} 秒"+req,
                BattleManual.Description(d,deskBattle ? sim : null),ProtocolColor(faction.Id));
        }
    }
    void ProductGuide()
    {
        DeskHeading("制备与配装","G 为共生件，M 为方舟件。每种配装后列出基础稳定性。计入邻接和干扰后，稳定性不高于 "+
            Workshop.Threshold+" 即过载。断电或查封会暂停制备。");
        foreach (string key in Workshop.Products)
        {
            string side=Workshop.Side(key);
            string maker=Workshop.Name(side=="G" ? Workshop.GeneShop : Workshop.MetalShop);
            string recipe=$"{maker}    ·    {Workshop.Ingredients(key)} 件 {side}    ·    {Workshop.Energy(key)} 能量    ·    基础 {Workshop.Seconds(key)} 秒";
            var item=DeskInfo(deskBody,Workshop.Name(key),recipe+"\n"+BattleManual.ProductUses(key),side=="G" ? Mint : PortalInk);
            item.name="ProductGuide_"+key;
        }
    }

    void SiteGuide()
    {
        DeskHeading("探索路线","列出常规开局的基础压力、素材上限和额外排除的敌人组合。实际压力还受失守、残留和工具影响。允许出场的敌人未必出现。");
        for(int index=0;index<Site.All.Length;index++)
        {
            var site=Site.All[index];
            string route=site.Branch ? "支线" : "主线";
            string entry=site.Parent<0 ? "取得探索许可" : "通过"+Site.All[site.Parent].Name;
            if (site.Mission==Mission.Heart) entry+="，取得任一抗体";
            string limits=string.Join("\n",BattleManual.SiteRestrictions(site));
            string stats=$"基础压力 {site.Blight}    ·    素材上限 {site.Cap}    ·    接种通关上限 {site.Capacity(1)}";
            string header=$"{site.Name}    /    {route} {site.Waves} 波    ·    {entry}";
            var item=DeskInfo(deskBody,header,stats+"\n"+site.Objective+"\n额外排除    "+
                (limits.Length==0 ? "无" : limits),site.Branch ? PortalInk : Mint);
            item.name="SiteGuide_"+index;
        }
    }

    void NetworkPage()
    {
        DeskHeading("观测网络","选中观测节点后设置门编号和朝向。相位锚与镜面碎片共用一个镜像空间。");
        // Only rebuild the information below the slider so an active drag keeps pointer capture.
        var routes=new VisualElement { name="CurrentRoutes" };
        routes.style.flexShrink=0;
        bool adjustable=false;
        void RefreshRoutes()
        {
            routes.Clear();
            if (adjustable)
            {
                var reduction=TextBlock(routes,"曲率冷却缩减    "+Number(100*sim.CurvatureReduction)+
                    "%    ·    固定冷却卡牌除外"+(sim.CurrentField ? "" : "    ·    旧局返回战场后刷新门网"),14,Mint,8);
                reduction.name="CurvatureReduction";
            }
            GatePlanner(routes);
        }
        foreach(var u in sim.Units)
        {
            if (!u.Alive || u.Ability!="obs_curvature") continue;
            adjustable=true;
            var row=DeskInfo(deskBody,"曲率增幅器    "+(u.Row+1)+" 行 "+(u.Col+1)+" 列","向右增加冷却缩减，向左留出门网容量。",PortalInk);
            Adjust(row,0,(int)(u.Def.MaxDrain>0 ? u.Def.MaxDrain : 16),(int)u.CurveDrain,v=>{
                if (!run.Issue(Order.Curvature,col:v,id:u.Id)) return;
                dirty=true;
                deskNote.text="曲率消耗 "+u.CurveDrain+" 能量 / 秒";
                RefreshRoutes();
            }).name="Curvature"+u.Id;
        }
        deskBody.Add(routes);
        RefreshRoutes();
    }
}
