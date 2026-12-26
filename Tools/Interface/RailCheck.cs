// Included only by the isolated Windows UI probe.
using GeneGearSim.Canonical;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using TouchPhase = UnityEngine.TouchPhase;
using GeneGearView;

public sealed partial class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CheckRail()
    {
        if(!Application.productName.StartsWith("RailQA-")) {Application.Quit(9);return;}
        Application.runInBackground=true;
        var g=FindAnyObjectByType<GameBootstrap>();
        g.StartCoroutine(g.ExerciseRail());
    }
    IEnumerator RailShot(string name)
    {
        yield return new WaitForSeconds(.23f);
        yield return new WaitForEndOfFrame();
        var t=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        t.ReadPixels(new Rect(0,0,t.width,t.height),0,0);t.Apply();
        File.WriteAllBytes(name+".png",t.EncodeToPNG());Destroy(t);
    }
    void Wheel(int count)
    {
        var mouse = cardRail.contentViewport.worldBound.center;
        for (int i=0;i<Mathf.Abs(count);i++)
        {
            var target=cardRail.panel.Pick(mouse);
            using (var e=WheelEvent.GetPooled(new Event { type=EventType.ScrollWheel, delta=new Vector2(0,Mathf.Sign(count)*3), mousePosition=mouse }))
            { e.target=target; target.SendEvent(e); }
        }
    }
    bool RailValid()
    {
        var b=categoryButtons["build"];
        var pick=b.panel.Pick(b.worldBound.center);
        var view=cardRail.contentViewport;
        bool ok=(b==pick || b.Contains(pick)) && inventory.worldBound.yMax<=view.worldBound.yMin+.5f;
        ok &= view.resolvedStyle.overflow == Overflow.Hidden &&
            cardRail.parent.resolvedStyle.overflow == Overflow.Hidden;
        foreach(var button in categoryButtons.Values) ok &= Clickable(button);
        foreach(var button in orderButtons.Values) ok &= Clickable(button);
        Debug.Log($"RAIL ok={ok} count={cardButtons.Count} y={cardRail.scrollOffset.y} max={cardRail.verticalScroller.highValue} clip={view.resolvedStyle.overflow} bounds={view.worldBound} button={b.worldBound} picked={pick?.name}");
        return ok;
    }
    static bool Clickable(Button button)
    {
        var hit = button.panel.Pick(button.worldBound.center);
        return hit == button || (hit != null && button.Contains(hit));
    }

    bool CornerVisible()
    {
        var p = GeneGearView.ViewState.CellToWorld(sim.Rows-1,0,sim.Rows,sim.Cols);
        var point = Camera.main.WorldToScreenPoint(p);
        bool clear = OnBattleField(point);
        Debug.Log($"CORNER {Screen.width}x{Screen.height} at {point} clear={clear}");
        return clear;
    }

    IEnumerator ExerciseRail()
    {
        for (int i=0;i<18;i++)yield return null;
        yield return RailShot("Protocols");
        EnterBattle("chaos");
        yield return new WaitForSeconds(1.65f);
        yield return RailShot("Top");
        bool ok=RailValid();
        Wheel(3);
        yield return RailShot("Middle");
        ok &= RailValid();
        Wheel(35);
        yield return RailShot("Bottom");
        ok &= RailValid() && cardRail.scrollOffset.y>0;
        for(int i=0;i<6;i++){
            Wheel(-35); yield return null; ok &= RailValid() && cardRail.scrollOffset.y<1;
            Wheel(35); yield return null; ok &= RailValid() && cardRail.scrollOffset.y>0;
        }
        foreach(var cat in new[]{"tactic","regular","elite","build"}){
            selectedCategory=cat;selectedCard=FirstCardInCategory(cat);RefreshCards();
            yield return new WaitForSeconds(.2f);
            ok &= RailValid() && cardRail.scrollOffset.y<1;
            Wheel(30);yield return null;
            ok &= RailValid();
        }
        Screen.SetResolution(1024,768,FullScreenMode.Windowed);
        yield return RailShot("Narrow");
        ok &= RailValid() && CornerVisible();
        Screen.SetResolution(1440,600,FullScreenMode.Windowed);
        yield return RailShot("Wide");
        ok &= RailValid() && CornerVisible();
        Screen.SetResolution(1280,720,FullScreenMode.Windowed);
        yield return new WaitForSeconds(.4f);
        SetPaused(true);
        yield return RailShot("Pause");
        SetPaused(false);
        foreach(var id in new[]{"plant","human","third"}){
            if(!NewGame(id)) {Application.Quit(5);yield break;}
            hudTimer=1;UpdateHud();
            yield return RailShot(id);
            ok &= RailValid() && cardRail.scrollOffset.y<1;
        }
        battleStarted = false;
        enabled = false;
        NewGame("chaos",endless:true);
        sim.ExpandBoardTo(7,9);
        board.Refresh(.01f);
        board.FinishExpansion();
        hudTimer=1;
        UpdateHud();
        Wheel(20);
        yield return RailShot("Expanded");
        ok &= RailValid() && CornerVisible();
        yield return ExercisePickups();
        ok &= pickupOk;
        if (File.Exists("Preview.flag")) yield return PreviewProtocols();
        Debug.Log("CHECK rail="+ok);
        Application.Quit(ok ? 0 : 4);
    }

    bool pickupOk;
    IEnumerator ExercisePickups()
    {
        NewGame("chaos");
        selectedCard = "sprout";
        tool = CampaignRun.Action.Deploy;
        CanonicalUnit Place(string type, int row, int col, int shield)
        {
            var unit = CanonicalSimulation.CreateSandbox(type).SandboxUnit;
            unit.Id = sim.NextEntityId++;
            unit.Row = row;
            unit.Col = col;
            unit.ShieldHp = shield;
            unit.ShieldMax = 1000;
            sim.Units.Add(unit);
            return unit;
        }
        var u = Place("ark_shieldman",3,2,640);
        Place("sprout",1,4,1000);
        sim.SpawnEnemyAt("crawler",3,5,500);
        Vector2 Point(int row,int col,float y=0) =>
            Camera.main.WorldToScreenPoint(ViewState.CellToWorld(row,col,sim.Rows,sim.Cols)+Vector3.up*y);
        foreach(int col in new[]{2,3,5})
            sim.Motes.Add(new CanonicalMote { Id=sim.NextEntityId++, Row=2,ColF=col,Life=6,MaxLife=6,Value=22 });
        // Let the models complete their deployment before checking the bar positions.
        for (int i=0;i<22;i++) board.Refresh(.05f);
        hudTimer=1;
        UpdateHud();
        status.text="鼠标或手指划过金色光球即可收集能量孢";
        yield return RailShot("Shield");
        int before=sim.StatEnergyCollected;
        BattleMouse(Point(2,1,1.38f),false);
        yield return null;
        BattleMouse(Point(2,4,1.38f),false);
        pickupOk = sim.Motes.Count==1 && sim.StatEnergyCollected>before;
        Debug.Log("Mouse sweep="+pickupOk);
        BattleTouch(1,Point(3,2),TouchPhase.Began,false);
        yield return null;
        BattleTouch(1,Point(2,5,1.38f),TouchPhase.Moved,false);
        yield return null;
        BattleTouch(1,Point(3,2),TouchPhase.Ended,false);
        pickupOk &= sim.Motes.Count==0 && !HasSelection && sim.Units.Count==2;
        Debug.Log("Touch sweep="+pickupOk);
        BattleTouch(2,Point(3,2),TouchPhase.Began,false);
        yield return null;
        BattleTouch(2,Point(3,2),TouchPhase.Ended,false);
        pickupOk &= selectedUnit==u;
        Debug.Log("Touch tap="+pickupOk);
        ClearSelection();
        yield return null;
        BattleTouch(3,Point(3,2),TouchPhase.Began,false);
        yield return null;
        BattleTouch(3,Point(3,2),TouchPhase.Canceled,false);
        pickupOk &= !HasSelection;
        BattleTouch(4,new Vector2(100,300),TouchPhase.Began,false);
        yield return null;
        BattleTouch(4,Point(3,2),TouchPhase.Ended,false);
        pickupOk &= !HasSelection;
        Debug.Log("Touch cancel and UI="+pickupOk);
    }

    IEnumerator PreviewProtocols()
    {
        NewGame("chaos");
        sim.Energy = 1800;
        void Unit(string id,int row,int col)
        {
            var u = CanonicalSimulation.CreateSandbox(id).SandboxUnit;
            u.Id = sim.NextEntityId++;
            u.Row = row;
            u.Col = col;
            u.Cooldown = .7 + row*.18;
            sim.Units.Add(u);
        }
        Unit("sprout",0,2);
        Unit("ark_infantry",1,2);
        Unit("observer",2,2);
        Unit("chaos_infinite_energy",3,1);
        Unit("ark_shieldman",1,1);
        Unit("multi_shooter",4,3);
        selectedCategory = "regular";
        selectedCard = "sprout";
        RefreshCards();
        status.text = "动作预览    /    共生 · 茎秆回弹      方舟 · 枪械后坐      观测 · 悬浮锁定      混沌 · 双环脉动";
        sim.StartWave();
        sim.SpawnQueue.Clear();
        for (int row=0;row<5;row++)
        {
            var enemy = sim.SpawnEnemyAt(row%2==0 ? "crawler" : "biter",row,5.8,2000);
            enemy.Speed = .28;
        }
        hudTimer=1;
        UpdateHud();
        yield return null;
        var t = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        using (var stream = File.Create("Battle.rgb"))
        for(int i=0; i<144; i++)
        {
            sim.Step();
            board.Refresh(.05f);
            if (i%5==0) { hudTimer=1; UpdateHud(); }
            yield return new WaitForEndOfFrame();
            t.ReadPixels(new Rect(0,0,t.width,t.height),0,0,false);
            var bytes = t.GetRawTextureData();
            stream.Write(bytes,0,bytes.Length);
            if (i==36) File.WriteAllBytes("Battle.png",t.EncodeToPNG());
        }
        Destroy(t);
    }
}
