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
    int FlightCount(string asset)
    {
        int count=0;
        var root=board.transform.Find("Battle effects");
        foreach (Transform item in root)
            if (item.gameObject.activeSelf && item.name=="In flight" &&
                item.GetComponent<MeshFilter>().sharedMesh==BlenderLibrary.Prop(asset) &&
                !item.GetComponent<Collider>()) count++;
        return count;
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

    IEnumerator RecordTransition()
    {
        Time.captureFramerate = 60;
        yield return null;
        var t = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        using(var stream = File.Create("Transition.rgb"))
        {
            for(int i=0; i<Mathf.RoundToInt(TransitionSeconds*60)+12; i++)
            {
                if (i==5) EnterBattle("chaos");
                yield return new WaitForEndOfFrame();
                t.ReadPixels(new Rect(0,0,t.width,t.height),0,0,false);
                var bytes = t.GetRawTextureData();
                stream.Write(bytes,0,bytes.Length);
            }
        }
        Destroy(t);
        Time.captureFramerate = 0;
    }

    IEnumerator RailSize(int width,int height)
    {
        Screen.SetResolution(width,height,FullScreenMode.Windowed);
        float deadline=Time.realtimeSinceStartup+6;
        do
        {
            yield return null;
            if (Time.realtimeSinceStartup>deadline)
                throw new System.InvalidOperationException("Resize timed out "+width+"x"+height);
        } while (Screen.width!=width || Screen.height!=height);
        yield return new WaitForSecondsRealtime(.35f);
    }

    IEnumerator ExerciseRail()
    {
        while (!UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
        // Like the Frontier probe, let a hidden player establish its drawable
        // back buffer before any camera or transition frame is sampled.
        yield return RailSize(1280,700);
        yield return RailSize(1280,720);
        for (int i=0;i<18;i++)yield return null;
        yield return RailShot("Protocols");
        if (File.Exists("Transition.flag")) yield return RecordTransition();
        else { EnterBattle("chaos"); yield return new WaitForSeconds(TransitionSeconds+.45f); }
        yield return RailShot("Top");
        bool ok=RailValid();
        bool Visible(string id) => cardButtons[id].Btn.style.display.value == DisplayStyle.Flex;
        ok &= !sim.Endless && sim.Rows==1 && sim.TotalWaves==6 && Visible("sym_amp") && !Visible("sym_converter");
        Debug.Log("Intro and filter="+ok);
        // A real restart must enter endless. Freeze the fixture before adding test buildings.
        if (!NewGame("chaos",endless:true)) { Application.Quit(6); yield break; }
        ok &= NextEndless("chaos") && sim.Endless && sim.Rows==5;
        int n=0;
        foreach (var slot in sim.Cards)
        {
            if (slot.Def.Category!="build" || slot.Def.Kind!="unit" || slot.Def.Faction=="chaos") continue;
            var building = CanonicalSimulation.CreateSandbox(slot.DefId).SandboxUnit;
            building.Id=sim.NextEntityId++;
            building.Row=n%5; building.Col=n/5;
            building.EnergyActive=true;
            sim.Units.Add(building);
            n++;
        }
        ApplyCardStyles();
        ok &= Visible("sym_converter") && Visible("chaos_infinite_energy");
        Debug.Log("Unlock and restart="+ok);
        yield return new WaitForSeconds(.3f);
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
        yield return RailSize(1024,768);
        yield return RailShot("Narrow");
        ok &= RailValid() && CornerVisible();
        yield return RailSize(1440,600);
        yield return RailShot("Wide");
        ok &= RailValid() && CornerVisible();
        yield return RailSize(1280,720);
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
        ok &= CameraChecks();
        board.ZoomAt(new Vector2(640,360),4);
        board.UpdateView(1,false);
        sim.ExpandBoardTo(7,9);
        board.Refresh(.01f);
        board.FinishExpansion();
        ok &= board.Magnification==1 && !board.MovingCamera;
        hudTimer=1;
        UpdateHud();
        Wheel(20);
        yield return RailShot("Expanded");
        ok &= RailValid() && CornerVisible();
        yield return ExercisePickups();
        ok &= pickupOk;
        if (File.Exists("Field.flag")) yield return PreviewRadiation();
        if (File.Exists("Preview.flag")) yield return PreviewProtocols();
        if (File.Exists("Heads.flag")) yield return PreviewHeads();
        Debug.Log("CHECK rail="+ok);
        Application.Quit(ok ? 0 : 4);
    }

    bool CameraChecks()
    {
        Physics.SyncTransforms();
        var cam=Camera.main;
        int count=run.commands.Count;
        var home=cam.transform.position;
        var anchor=ViewState.CellToWorld(2,4,sim.Rows,sim.Cols);
        Vector2 ScreenAt(Vector3 p) => cam.WorldToScreenPoint(p);
        Vector2 focus=ScreenAt(anchor);
        var ui=cardRail.contentViewport.worldBound.center;
        var deck=new Vector2(ui.x*Screen.width/areaA.panel.visualTree.layout.width,
            Screen.height-ui.y*Screen.height/areaA.panel.visualTree.layout.height);
        bool result=!ZoomBoard(deck,1) && !board.MovingCamera && ZoomBoard(focus,4);
        board.UpdateView(.03f,false);
        result &= board.MovingCamera && board.Magnification>1 && Vector2.Distance(focus,ScreenAt(anchor))<.4f;
        var atPress=cam.transform.position;
        board.UpdateView(.1f,true);
        result &= atPress==cam.transform.position;
        board.UpdateView(1,false);
        var to=focus+new Vector2(25,-18);
        board.DragView(focus,to);
        board.UpdateView(1,false);
        result &= Vector2.Distance(ScreenAt(anchor),to)<.4f && board.PickTile(to,out var r,out var c) && r==2 && c==4;
        float zoom=board.Magnification;
        MoveFingers(to-Vector2.right*35,to+Vector2.right*35,to-Vector2.right*84,to+Vector2.right*84);
        board.UpdateView(1,false);
        result &= board.Magnification>zoom && Vector2.Distance(ScreenAt(anchor),to)<.4f && count==run.commands.Count;
        board.FitView();
        board.UpdateView(1,false);
        result &= board.Magnification==1 && Vector3.Distance(home,cam.transform.position)<.001f;
        Debug.Log($"CAMERA check={result} zoom={zoom} UI={deck} commands={run.commands.Count-count}");
        return result;
    }

    bool pickupOk;
    IEnumerator ExercisePickups()
    {
        NewGame("chaos",endless:true);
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
        status.text="鼠标或手指划过金色晶体即可收集能量孢";
        int crystals=FlightCount("mote");
        yield return RailShot("Shield");
        int before=sim.StatEnergyCollected;
        BattleMouse(Point(2,1,1.38f),false);
        yield return null;
        BattleMouse(Point(2,4,1.38f),false);
        pickupOk = crystals==3 && sim.Motes.Count==1 && sim.StatEnergyCollected>before;
        Debug.Log("Mouse sweep="+pickupOk);
        BattleTouch(7,Point(3,2),TouchPhase.Began,false);
        yield return null;
        BattleTouch(7,Point(2,5,1.38f),TouchPhase.Moved,true);
        yield return null;
        BattleTouch(7,Point(3,2),TouchPhase.Ended,false);
        pickupOk &= sim.Motes.Count==1 && !HasSelection && sim.Units.Count==2;
        Debug.Log("Mixed UI and field multi-touch cancelled="+pickupOk);
        BattleTouch(1,Point(3,2),TouchPhase.Began,false);
        yield return null;
        BattleTouch(1,Point(2,5,1.38f),TouchPhase.Moved,false);
        yield return null;
        BattleTouch(1,Point(3,2),TouchPhase.Ended,false);
        board.Refresh(0);
        int remaining=FlightCount("mote");
        pickupOk &= sim.Motes.Count==0 && remaining==0 && !HasSelection && sim.Units.Count==2;
        Debug.Log($"PICKUPS visible={crystals} after={remaining}");
        Debug.Log($"Touch sweep={pickupOk} motes={sim.Motes.Count} selection={HasSelection} units={sim.Units.Count}");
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
        Place("ark_infantry",2,2,0);
        for (int i=0;i<16;i++) board.Refresh(.05f);
        selectedCard = "sym_amp";
        selectedCategory = "build";
        RefreshCards();
        yield return null;
        BattleMouse(Point(3,2),false);
        pickupOk &= selectedUnit == u;
        yield return RailShot("Inspect");
        int beforeClick = run.commands.Count;
        void Click(Vector2 p)
        {
            BattleMouse(p,true,true);
            BattleMouse(p,false,false,true);
        }
        Click(Point(3,2)); // Occupied, so deployment must fall back to persistent selection.
        BattleMouse(Point(3,5),false);
        board.Refresh(0);
        pickupOk &= pinned && selectedUnit==u && run.commands.Count==beforeClick;
        yield return RailShot("Pinned");
        selectedCard = null;
        Click(Point(3,5));
        bool inspectedEnemy=pinned && selectedEnemy!=null && run.commands.Count==beforeClick && u.MoveDuration==0;
        Debug.Log("Enemy inspection before movement="+inspectedEnemy);
        pickupOk &= inspectedEnemy;
        Click(Point(2,4));
        pickupOk &= !pinned && !HasSelection;
        Click(Point(3,2));
        pickupOk &= pinned && selectedUnit==u;
        Debug.Log("Pin, switch and clear="+pickupOk);
        selectedCard = "sym_amp";
        var a = Point(1,1);
        BattleMouse(a,true,true);
        yield return null;
        BattleMouse(a,false,false,true);
        pickupOk &= !pinned && !HasSelection && sim.UnitAtCell(1,1)?.CardId == "sym_amp" &&
            cardButtons["sym_converter"].Btn.style.display.value==DisplayStyle.Flex;
        Debug.Log("Hover and deploy="+pickupOk);
        selectedCard="sym_converter";
        sim.UnitAtCell(1,1).Hp=0;
        ApplyCardStyles();
        pickupOk &= selectedCard==null && cardButtons["sym_converter"].Btn.style.display.value==DisplayStyle.None;
        selectedCard="sym_amp";
        var start = Point(3,2)-new Vector2(62,35);
        var end = Point(2,2)+new Vector2(64,86);
        BattleMouse(start,true,true);
        yield return null;
        BattleMouse(end,false,true);
        yield return RailShot("Marquee");
        BattleMouse(end,false,false,true);
        Debug.Log("Squad count="+squad.Count);
        pickupOk &= squad.Count==2;
        board.Refresh(.02f);
        yield return RailShot("Squad");
        int commands=run.commands.Count;
        BattleMouse(Point(3,4),true,true);
        yield return null;
        BattleMouse(Point(3,4),false,false,true);
        pickupOk &= squad.Count==0 && run.commands.Count==commands+2 && run.commands[commands].action==CampaignRun.Action.Move;
        Debug.Log($"Group order and filter={pickupOk} orders={run.commands.Count-commands}");
        // Reuse the same screen coordinates on a clean field, with no enemy or card under the cursor.
        NewGame("chaos",endless:true);
        var lone=Place("ark_infantry",2,2,0);
        for(int i=0;i<16;i++) board.Refresh(.05f);
        selectedCard=null;
        yield return null;
        Click(Point(2,2));
        int single=run.commands.Count;
        Click(Point(2,3));
        pickupOk &= !HasSelection && run.commands.Count==single+1 && run.commands[single].action==CampaignRun.Action.Move &&
            run.commands[single].id==lone.Id && lone.MoveDuration>0;
        Debug.Log("Empty ground direct order="+pickupOk);

        // Touch uses the same deployed card and pinned-unit priority as a normal click.
        IEnumerator Tap(Vector2 position)
        {
            BattleTouch(5,position,TouchPhase.Began,false);
            yield return null;
            BattleTouch(5,position,TouchPhase.Ended,false);
        }
        NewGame("chaos",endless:true);
        lone=Place("ark_infantry",2,2,0);
        selectedCard=null;
        for(int i=0;i<16;i++) board.Refresh(.05f);
        yield return null;
        SetPaused(true);
        yield return Tap(Point(2,2));
        bool touch=!HasSelection;
        SetPaused(false);
        watching=run.Watch("chaos",true);
        yield return Tap(Point(2,2));
        touch &= watching!=null && !HasSelection;
        watching=null;
        yield return Tap(Point(2,2));
        touch &= pinned && selectedUnit==lone;
        BattleTouch(6,Point(2,3),TouchPhase.Began,false);
        yield return null;
        BattleTouch(6,Point(2,3),TouchPhase.Moved,true);
        yield return null;
        BattleTouch(6,Point(2,3),TouchPhase.Ended,false);
        touch &= pinned && selectedUnit==lone && run.commands.Count==0;
        sim.Motes.Add(new CanonicalMote { Id=sim.NextEntityId++,Row=2,ColF=3,Life=6,MaxLife=6,Value=22 });
        BattleTouch(7,Point(2,1,1.38f),TouchPhase.Began,false);
        yield return null;
        BattleTouch(7,Point(2,3,1.38f),TouchPhase.Moved,false);
        yield return null;
        BattleTouch(7,Point(2,3),TouchPhase.Ended,false);
        touch &= pinned && selectedUnit==lone && sim.Motes.Count==0 && run.commands.Count==1 &&
            run.commands[0].action==CampaignRun.Action.Collect && lone.MoveDuration==0;
        yield return Tap(Point(2,3));
        touch &= !HasSelection && run.commands.Count==2 && run.commands[1].action==CampaignRun.Action.Move &&
            run.commands[1].id==lone.Id && lone.MoveDuration>0;
        Debug.Log("Touch pin, pause, replay, pinch, sweep and one move="+touch);
        pickupOk &= touch;

        sim.Time=lone.MoveStartTime+lone.MoveDuration*.5;
        var mid=CanonicalSimulation.MoveVisualPoint(lone,.5);
        RefreshMinimap();
        bool map=MapDot(mid.Row,mid.Col,new Color(.37f,.82f,.48f));
        // The old campaign has no mirrors. Check a moving enemy before switching to the lab.
        AttachRun(new CampaignRun("third",true,42u));
        var foe=sim.SpawnEnemyAt("crawler",1,4,500);
        foe.PosRow=1.375;
        RefreshMinimap();
        var red=new Color(.88f,.35f,.31f);
        map &= sim.Images.Count==0 && MapDot(foe.PosRow,4,red) && !MapDot(foe.Row,4,red);
        NewGame("third",spatialLab:true);
        run.Issue(CampaignRun.Action.EarlyStart);
        sim.SpawnQueue.Clear();
        run.Step();
        RefreshMinimap();
        map &= sim.Lab.Reflecting && MapDot(3,1,Color.cyan);
        run.Issue(CampaignRun.Action.SetCircuit,(int)LabCircuit.Mirror,0);
        RefreshMinimap();
        map &= !sim.Lab.Reflecting && !MapDot(3,1,Color.cyan);
        Debug.Log("Minimap moving unit, old campaign and lab mirror="+map);
        pickupOk &= map;

        NewGame("chaos",endless:true);
        lone=Place("ark_infantry",1,2,0);
        var anchor=Place("phase_anchor",1,3,0);
        sim.SpawnEnemyAt("crawler",1,4,500);
        bool mirror=run.Issue(CampaignRun.Action.TurnEdge,col:1,id:anchor.Id);
        selectedCard=null;
        for(int i=0;i<16;i++) board.Refresh(.05f);
        RefreshMinimap();
        mirror &= sim.Images.Count==2 && MapDot(2,2,Color.cyan) && MapDot(2,4,GoldInk);
        int marked=run.commands.Count;
        yield return Tap(Point(2,2));
        mirror &= pinned && selectedUnit==lone && inspectedImage;
        yield return Tap(Point(3,2));
        mirror &= run.commands.Count==marked && lone.MoveDuration==0;
        sim.Energy=0;
        mirror &= run.Issue(CampaignRun.Action.TurnEdge,col:1,id:anchor.Id);
        RefreshMinimap();
        mirror &= sim.Images.Count==0 && !MapDot(2,2,Color.cyan) && !MapDot(2,4,GoldInk);
        Debug.Log("Minimap live projections, no projection move and power loss="+mirror);
        pickupOk &= mirror;
    }

    bool MapDot(double row,double col,Color32 ink)
    {
        int cell=minimapTex.width/MinimapCells;
        int x=(int)((col+(MinimapCells-sim.Cols)/2+.5)*cell);
        int y=minimapTex.height-1-(int)((row+(MinimapCells-sim.Rows)/2+.5)*cell);
        return minimapPixels[y*minimapTex.width+x].Equals(ink);
    }

    IEnumerator PreviewHeads()
    {
        NewGame("plant",endless:true);
        CanonicalUnit Place(string id,int r,int c)
        {
            var u = CanonicalSimulation.CreateSandbox(id).SandboxUnit;
            u.Id = sim.NextEntityId++;
            u.Row = r; u.Col = c;
            sim.Units.Add(u);
            return u;
        }
        var shooter = Place("multi_shooter",2,3);
        shooter.Cooldown = 3.3;
        int mask = 0;
        sim.Presented += cue => {
            if (cue.Source == shooter.Id && cue.Type == BattleCueType.Launch) mask |= 1 << cue.Head;
        };
        sim.StartWave();
        sim.SpawnQueue.Clear();
        sim.SpawnEnemyAt("crawler",2,6,5000).Speed = 0;
        for (int i=0;i<20;i++) board.Refresh(.05f);
        selectedCategory = "elite";
        selectedCard = "multi_shooter";
        RefreshCards();
        var camera = Camera.main;
        var start = camera.transform.position;
        var focus = ViewState.CellToWorld(2,3,sim.Rows,sim.Cols) + Vector3.up*.78f;
        var frame = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        int placed = 0, peak = 0;
        using (var stream = File.Create("Heads.rgb"))
        for (int i=0;i<360;i++)
        {
            if (i>=60 && i%15==0 && placed<8)
            {
                int cell = placed<4 ? placed : placed+1;
                Place("sym_rooter",1+cell/3,2+cell%3);
                placed++;
            }
            float pull = Mathf.SmoothStep(0,1,Mathf.InverseLerp(251,325,i));
            camera.transform.position = Vector3.Lerp(focus-camera.transform.forward*3.05f,start,pull);
            if (i%3==0) sim.Step();
            board.Refresh(1f/60,(i%3)/60f);
            int seeds=FlightCount("seed");
            if (seeds!=sim.Projectiles.Count) throw new System.InvalidOperationException("Spore mesh count");
            peak=Mathf.Max(peak,seeds);
            if (i%6==0)
            {
                hudTimer=1; UpdateHud();
                status.text = $"多头射手    /    共生 {shooter.SynergyLevel}    ·    {shooter.HeadCount} 头    /    "+
                    (i<60 ? "静息" : i<180 ? "生长" : "逐头齐射");
            }
            yield return new WaitForEndOfFrame();
            frame.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0,false);
            var bytes = frame.GetRawTextureData();
            stream.Write(bytes,0,bytes.Length);
            if (i==42 || i==185 || i==215 || i==339) File.WriteAllBytes($"Heads{i}.png",frame.EncodeToPNG());
        }
        Destroy(frame);
        if (peak==0) throw new System.InvalidOperationException("No physical seed round");
        Debug.Log($"HEADS count={shooter.HeadCount} mask={mask} seeds={peak}");
    }

    IEnumerator PreviewRadiation()
    {
        NewGame("human",endless:true);
        sim.Energy = 1200;
        CanonicalUnit Place(string id,int row,int col)
        {
            var unit = CanonicalSimulation.CreateSandbox(id).SandboxUnit;
            unit.Id = sim.NextEntityId++;
            unit.Row = row; unit.Col = col;
            sim.Units.Add(unit);
            return unit;
        }
        foreach (int r in new[]{0,1,3,4}) Place("ark_amp",r,0);
        var top = Place("ark_rad",1,3);
        var bottom = Place("ark_rad",3,3);
        top.Cooldown = bottom.Cooldown = .2;
        selectedCategory = "elite";
        selectedCard = "ark_rad";
        RefreshCards();
        sim.StartWave();
        sim.SpawnQueue.Clear();
        var target = sim.SpawnEnemyAt("crawler",2,5.6,5000);
        target.Speed = 0;
        for (int i=0;i<22;i++) board.Refresh(.05f);
        status.text = "电磁辐射    /    双源同步发射    ·    同相增强，反相相消";
        var frame = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        int overlap = 0;
        using (var stream = File.Create("Field.rgb"))
        for (int i=0;i<240;i++)
        {
            if (i==108)
            {
                bottom.Cooldown += RadianceWave.TickInterval;
                status.text = "电磁辐射    /    下方波源延迟 0.25 秒    ·    干涉条纹随相位变化";
            }
            if (i%3==0) sim.Step();
            board.Refresh(1f/60,(i%3)/60f);
            if (i%12==0) { hudTimer=1; UpdateHud(); }
            if (top.RadWaves.Count>0 && bottom.RadWaves.Count>0) overlap++;
            yield return new WaitForEndOfFrame();
            frame.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0,false);
            var bytes = frame.GetRawTextureData();
            stream.Write(bytes,0,bytes.Length);
            if (i==42 || i==60 || i==153) File.WriteAllBytes($"Field{i}.png",frame.EncodeToPNG());
        }
        Destroy(frame);
        Debug.Log($"FIELD overlap={overlap} range={top.Range} hp={target.Hp}");
        if (overlap==0) Application.Quit(7);
    }

    IEnumerator PreviewProtocols()
    {
        NewGame("chaos",endless:true);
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
