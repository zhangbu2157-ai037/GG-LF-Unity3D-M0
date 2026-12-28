using System.Text;
using GeneGearSim;
using GeneGearSim.Canonical;
using UnityEngine.UIElements;

public sealed partial class GameBootstrap
{
    static string WebName(WebHistory info) =>
        info.name.Replace('<','＜').Replace('>','＞')+"    /    Web 草坪 "+info.lawn.ToString("00");
    static string WebSummary(WebHistory info)
    {
        var text=new StringBuilder();
        for (int i=0;i<4;i++)
        {
            if (i>0) text.Append('\n');
            text.Append(GameData.Faction(ResearchLedger.Protocols[i]).Name).Append("   得分 ").Append(info.scores[i])
                .Append("   通关 ").Append(info.wins[i]).Append("   失守 ").Append(info.fails[i])
                .Append(info.reached[i]>0 ? "   到达第 "+info.reached[i]+" 波" : "   波次未记录");
            if (info.pending[i]>0) text.Append("   未完第 ").Append(info.pending[i]).Append(" 波");
        }
        return text.ToString();
    }

    void WebImportOptions()
    {
        if (ledger==null) return;
        if (ledger.Web!=null)
        {
            DeskHeading("Web 纪念档案","历史分数与到达波次单独保存。已通关的单协议计入协议理解。");
            DeskInfo(deskBody,WebName(ledger.Web),WebSummary(ledger.Web),Mint);
            return;
        }
        var source=DeskInfo(deskBody,"一次性导入 Web 记录",
            "只合并已通关的单协议理解，保留原呼号和 3D 首局。Web 未完战斗仅显示波次。",GoldInk);
        var host=new VisualElement();
        host.style.flexShrink=0;
        deskBody.Add(host);
        int owner=profileId;
        void ShowInput()
        {
            host.Clear();
            TextBlock(host,"在此粘贴 gg_lawn_saves_v1 的值。仅在本机解析，预览不会写入。",15,Muted,8);
            var input=new TextField {name="WebJson",multiline=true,maxLength=WebRecordIndex.TextLimit+1};
            input.style.height=70; input.style.fontSize=14;
            input.style.marginTop=6; input.style.flexShrink=0;
            host.Add(input);
            var buttons=DeskRow(host);
            DeskButton(buttons,"预览记录",()=>{
                if (!WebRecordIndex.TryRead(input.value,out var records,out var message))
                { deskNote.text=message; return; }
                input.SetValueWithoutNotify("");
                host.Clear();
                deskNote.text="选择一份记录后再次确认。";
                foreach(var entry in records)
                {
                    var row=DeskInfo(host,WebName(entry),WebSummary(entry),Mint);
                    DeskButton(row,"选取",()=>Confirm(entry)).name="ChooseWeb"+entry.lawn;
                }
                DeskButton(host,"重新输入",ShowInput);
                ScrollToImport();
            },true).name="PreviewWeb";
            DeskButton(buttons,"取消",()=>{ input.SetValueWithoutNotify(""); host.Clear(); deskNote.text="已取消"; });
            ScrollToImport();
        }
        void ScrollToImport()
        {
            host.schedule.Execute(()=>{ if (deskOpen && host.panel!=null) deskBody.ScrollTo(host); });
        }
        void Confirm(WebHistory entry)
        {
            host.Clear();
            DeskInfo(host,WebName(entry),WebSummary(entry),GoldInk);
            TextBlock(host,"将记录保存在当前档案 "+Adjutant.Lawn(owner)+"（"+Adjutant.Name(ledger,owner)+"）。每份档案仅能导入一次。"+
                "保留 3D 胜负、进行中战斗和已研发内容，未完战斗仍在 Web 版继续。",15,GoldInk,8);
            var actions=DeskRow(host);
            DeskButton(actions,"确认导入",()=>{
                if (!deskOpen || deskBattle || owner!=profileId || journalProfile!=owner || ledger==null || !ledger.Import(entry))
                { deskNote.text="当前档案无法导入。"; return; }
                if (!PersistJournal())
                { deskNote.text="写入失败，原档案已保留。"; return; }
                deskMessage="已导入 "+WebName(entry);
                factionWall.SetMixedUnlocked(IsFactionUnlocked("chaos"));
                DrawDesk();
            },true).name="ConfirmWeb";
            DeskButton(actions,"返回输入",ShowInput);
            ScrollToImport();
        }
        DeskButton(source,"导入记录",ShowInput).name="OpenWebImport";
    }
}
