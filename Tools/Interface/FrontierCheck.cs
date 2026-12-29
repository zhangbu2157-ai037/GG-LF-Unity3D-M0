// Compiled into the isolated Windows probe only. Drive the real UI and game update loop.
using System.Collections;
using System.IO;
using GeneGearSim.Canonical;
using GeneGearView;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CheckFrontier()
    {
        if (!Application.productName.StartsWith("RailQA-")) { Application.Quit(9); return; }
        Application.runInBackground = true;
        Application.logMessageReceived+=(msg,details,kind)=>{ if (kind==LogType.Exception) Application.Quit(9); };
        var game = FindAnyObjectByType<GameBootstrap>();
        game.StartCoroutine(game.ExerciseFrontier());
    }

    bool spaceOk = true;
    Texture2D buffer;
    void Require(bool value,string item)
    {
        if (value) return;
        spaceOk = false;
        Debug.LogError("FRONTIER fail "+item);
    }

    bool Reachable(Button button)
    {
        var p = button.worldBound.center;
        var picked = button.panel.Pick(p);
        return button.enabledInHierarchy && (picked == button || picked != null && button.Contains(picked));
    }

    void Press(Button button)
    {
        Require(Reachable(button),"cannot reach "+button.name+" "+button.text+" "+button.worldBound);
        using (var evt = NavigationSubmitEvent.GetPooled())
        {
            evt.target = button;
            button.SendEvent(evt);
        }
    }

    void Capture(string name,Stream stream=null)
    {
        if (name == null && stream == null) return;
        if (!buffer || buffer.width != Screen.width || buffer.height != Screen.height)
        {
            if (buffer) Destroy(buffer);
            buffer = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        }
        buffer.ReadPixels(new Rect(0,0,buffer.width,buffer.height),0,0,false);
        if (name != null) File.WriteAllBytes(name+".png",buffer.EncodeToPNG());
        if (stream != null)
        {
            var bytes = buffer.GetRawTextureData();
            stream.Write(bytes,0,bytes.Length);
        }
    }

    Vector2 FrontierPoint(double row,double col,float y=0) =>
        Camera.main.WorldToScreenPoint(ViewState.CellToWorld(row,col,sim.Rows,sim.Cols)+Vector3.up*y);

    // Keep one real, populated board and simulation frozen. Different boards with different
    // opponents intentionally cache different meshes, so repeat the same rebuild every time.
    IEnumerator RebuildBoards()
    {
        var end=new WaitForEndOfFrame();
        int meshes=0,mats=0,textures=0,targets=0,sources=0;
        int ticks=run.ticks;
        for(int cycle=0;cycle<=12;cycle++)
        {
            ResetBoard(true);
            board.Refresh(0);
            // Destruction of meshes and materials is deferred by Unity's native frame loop.
            yield return null; yield return null; yield return null; yield return end;
            Require(run.ticks==ticks && FindObjectsByType<BoardView3D>().Length==1,"board lifetime "+cycle);
            int m=Resources.FindObjectsOfTypeAll<Mesh>().Length,
                a=Resources.FindObjectsOfTypeAll<Material>().Length,
                t=Resources.FindObjectsOfTypeAll<Texture2D>().Length,
                r=Resources.FindObjectsOfTypeAll<RenderTexture>().Length,
                s=Resources.FindObjectsOfTypeAll<AudioSource>().Length;
            Debug.Log("LIFETIME cycle="+cycle+" meshes="+m+" materials="+a+" textures="+t+" targets="+r+" sources="+s);
            if(cycle==0) { meshes=m; mats=a; textures=t; targets=r; sources=s; }
            if(cycle==12)
                Require(m<=meshes && a<=mats && t<=textures && r<=targets && s==sources,"native resources grew");
        }
    }

    IEnumerator CheckWindow(Vector2Int size)
    {
        for(int n=0;n<3;n++)
        {
            Screen.SetResolution(size.x,size.y,FullScreenMode.Windowed);
            for (int i=0;i<100 && (Screen.width!=size.x || Screen.height!=size.y);i++) yield return null;
            yield return new WaitForSecondsRealtime(.3f);
            if (Screen.width==size.x && Screen.height==size.y) break;
        }
        Require(Screen.width==size.x && Screen.height==size.y,"resize "+size+" got "+Screen.width+"x"+Screen.height);
        yield return new WaitForEndOfFrame();
    }

    IEnumerator CheckSpreadReplay()
    {
        var end=new WaitForEndOfFrame();
        Press(profileButton); yield return null; yield return end;
        var button=archiveLayer.Q<Button>("Watch-"+CampaignSave.FieldMode);
        archiveLayer.Q<ScrollView>().ScrollTo(button);
        yield return null; yield return end;
        Require(ledger.Spreading && spreadClock.style.display.value==DisplayStyle.Flex,"warning in archive");
        double before=ledger.online;
        Press(button);
        while(transitioning) yield return null;
        yield return null; yield return end;
        Require(watching!=null && !watching.Diverged && spreadClock.style.display.value==DisplayStyle.None &&
            ledger.online==before,"playback keeps active countdown frozen");
        if (watching==null) { Application.Quit(9); yield break; }
        Press(playbackLayer.Q<Button>("StopPlayback"));
        while(transitioning) yield return null;
        yield return null; yield return end;
        Require(archiveOpen && watching==null && spreadClock.style.display.value==DisplayStyle.Flex &&
            Journal.Losses==1,"countdown restored without resettlement");
        CloseArchives();
    }

    IEnumerator Tab(int i)
    {
        var button=deskTabs.Q<Button>("DeskTab"+i);
        for(int n=0;n<12 && !Reachable(button);n++) yield return null;
        Press(button);
        yield return null; yield return new WaitForEndOfFrame();
    }

    IEnumerator Hit(string button)
    {
        var b=deskBody.Q<Button>(button);
        Require(b!=null,"cannot find "+button);
        if (b==null) yield break;
        deskBody.ScrollTo(b);
        yield return null; yield return new WaitForEndOfFrame();
        Press(b); yield return null; yield return new WaitForEndOfFrame();
    }

    IEnumerator VerifyBlueprintEditor(int width)
    {
        yield return Tab(4);
        yield return Hit("Plan_sprout");
        int data=ledger.data, matter=ledger.matter;
        yield return Hit("PrintFrame_frame_m");
        yield return Hit("PrintPart_root_lock");
        Require(!deskBody.Q<Button>("PrintPart_photoskin").enabledInHierarchy,"enforce 1G socket");
        yield return Hit("PrintPart_selfgear");
        yield return Hit("PrintSave");
        var p=Journal.Research().prints.Find(job=>job.card=="sprout");
        Require(p!=null && p.structure=="frame_m" && p.parts.Count==2,"saved new draft");
        Capture("Blueprint"+width);
        yield return Hit("PrintClear");
        Require(ledger.prints[0].parts.Count==2 && blueprintDraft.parts.Count==0,"draft isolation");
        yield return Hit("PrintBack");
        yield return Hit("Plan_sprout");
        Require(blueprintDraft.parts.Count==2,"restored blueprint");
        if (width!=1280)
        {
            yield return Hit("PrintReset");
            yield return Hit("PrintCancel");
            Require(ledger.prints.Count==1,"cancel reset");
            yield return Hit("PrintReset");
            yield return Hit("PrintReset");
            Require(Journal.Research().prints.Count==0 && blueprintDraft==null,"remove blueprint");
        }
        Require(ledger.data==data && ledger.matter==matter,"free blueprint changes");
    }

    IEnumerator VerifyFieldGuide(string suffix)
    {
        int tick=run.ticks;
        yield return Hit("Guide6");
        foreach (string key in Workshop.Products)
            Require(deskBody.Q("ProductGuide_"+key)!=null,"missing product "+key);
        Capture("Products"+suffix);
        var lastTag=deskBody.Q("ProductGuide_"+Workshop.MetalTag);
        if (lastTag!=null)
        {
            deskBody.ScrollTo(lastTag);
            yield return null; yield return new WaitForEndOfFrame();
            Require(deskBody.worldBound.Contains(lastTag.worldBound.center),"last tag below fold "+suffix);
            Capture("GraftGuide"+suffix);
        }
        yield return Hit("Guide7");
        for (int i=0;i<Site.All.Length;i++)
            Require(deskBody.Q("SiteGuide_"+i)!=null,"missing site "+i);
        Capture("Restrictions"+suffix);
        var last=deskBody.Q("SiteGuide_"+(Site.All.Length-1));
        if (last!=null)
        {
            deskBody.ScrollTo(last);
            yield return null; yield return new WaitForEndOfFrame();
            Require(deskBody.worldBound.Contains(last.worldBound.center),"last node below fold "+suffix);
        }
        Require(run.ticks==tick,"guide advanced simulation");
    }

    // Automated pilot. Only issue recorded player orders while playing Survey.
    void DefendShore()
    {
        bool Put(string card,int r,int c) => run.Issue(CampaignRun.Action.Deploy,r,c,card:card);
        if (sim.Motes.Count>0) run.Issue(CampaignRun.Action.Collect,id:sim.Motes[0].Id);
        if (run.ticks%8!=0) return;
        if (sim.UnitCount("ark_oil")<3)
            foreach(int r in new[]{2,0,1,3,4}) if (Put("ark_oil",r,0)) break;
        if (sim.UnitCount("sym_amp")==0) Put("sym_amp",4,0);
        if (sim.UnitCount("space_accumulator")==0) Put("space_accumulator",3,0);
        CanonicalEnemy nearest=null;
        foreach(var enemy in sim.Enemies)
            if (enemy.Alive && enemy.ColF<sim.Cols-.25 && (nearest==null || nearest.ColF>enemy.ColF)) nearest=enemy;
        if (nearest!=null) Put("ark_barrage",nearest.Row,Mathf.Max(0,(int)nearest.ColF));
        for (int i=sim.Corpses.Count-1;i>=0;i--)
        {
            var debris=sim.Corpses[i];
            if (sim.Cells[debris.Row,debris.Col].Prion) Put("purge_spore",debris.Row,debris.Col);
            run.Issue(CampaignRun.Action.Salvage,debris.Row,debris.Col);
        }
        if (sim.UnitCount("protocol_tower")==0) Put("protocol_tower",2,1);
        for(int c=1;c<5;c++)
        foreach(int r in new[]{0,4,1,3,2})
        {
            if (sim.UnitAtCell(r,c)!=null) continue;
            if (sim.Cells[r,c].Prion) Put("purge_spore",r,c);
            if (c==3) Put("protocol_tower",r,c);
            else if (c==4 || (!Put("observer",r,c) && c==1)) Put("ark_infantry",r,c);
        }
    }

    IEnumerator CheckDefeat()
    {
        int losses=Journal.Losses, wallet=ledger.matter, failed=ledger.sites[0].failures;
        Require(TryDepart(0),"unreinforced expedition");
        while(transitioning) yield return null;
        for(int i=0;i<24000 && run.Active;i++)
        {
            if (sim.Phase==SimPhase.Prep) run.Issue(CampaignRun.Action.EarlyStart);
            run.Step();
            dirty=true;
        }
        yield return null; yield return new WaitForEndOfFrame();
        int serial=sim.Plan.serial, carry=sim.Cargo.material;
        Require(sim.Phase==SimPhase.Lost && carry==2 && !resultSaved && Journal.HasRun &&
            Journal.Losses==losses && Journal.Research().matter==wallet,"await loss choice");
        if (sim.Phase!=SimPhase.Lost || !Journal.HasRun || carry!=2) { Application.Quit(9); yield break; }
        var expected=new ExtractionPreview(sim.Plan,sim.Cargo,Extraction.Retreat,sim.PrionTotal,true,new RetreatLoad(1));
        Capture("Loss");
        EnterSelect(); while(transitioning) yield return null;
        Press(deskEntry); yield return null; yield return Tab(2);
        yield return Hit("ResumeField"); while(transitioning) yield return null;
        yield return null; yield return new WaitForEndOfFrame();
        Require(sim.Phase==SimPhase.Lost && sim.Plan.serial==serial && !resultSaved,"resume loss");
        Press(retreatOptions.Q<Button>("EvacuationMatter"));
        yield return null; yield return new WaitForEndOfFrame();
        Require(retreatOptions.Q<Button>("EvacuationMatter").text.Contains("1 / 2"),"partial recovery");
        Capture("LossChoice");
        Press(retreatOptions.Q<Button>("Evacuate")); while(transitioning) yield return null;
        var saved=Journal.Research();
        Require(!Journal.HasRun && Journal.Losses==losses+1 && Journal.Wins==1 && saved.settled==serial &&
            saved.matter==wallet+1 && saved.sites[0].failures==failed+1 &&
            saved.sites[0].residue==expected.Residue,"reward and loss applied once");
        Debug.Log($"FRONTIER loss held={carry} kept={saved.matter-wallet} residue={expected.Residue} losses={Journal.Losses}");
    }

    IEnumerator CheckVictory()
    {
        Require(TryDepart(0),"second departure");
        while (transitioning) yield return null;
        int wallet=ledger.matter;
        int guard=0;
        while(run.Active && guard++<18000)
        {
            DefendShore();
            run.Step();
            dirty=true;
        }
        yield return null; yield return new WaitForEndOfFrame();
        Require(sim.Phase==SimPhase.Won && sim.ClearedWave==3 && Journal.HasRun && Journal.Wins==0,"victory held");
        Require(waveValue.text=="03 / 03" && phaseValue.text=="防守成功" && killsValue.text==sim.StatKills.ToString() &&
            energyValue.text==sim.Energy.ToString("0"),"same-frame victory HUD");
        if (sim.Phase!=SimPhase.Won) { Application.Quit(9); yield break; }
        for (int i=0;i<exitChoices.Length;i++)
        {
            var forecast=new ExtractionPreview(sim.Plan,sim.Cargo,(Extraction)i,sim.PrionTotal);
            Require(Reachable(exitChoices[i]) && exitChoices[i].text.EndsWith("残留 "+forecast.Residue),"quote "+i);
        }
        var clean=new ExtractionPreview(sim.Plan,sim.Cargo,Extraction.Clean,sim.PrionTotal);
        int serial=sim.Plan.serial;
        Capture("Victory");
        EnterSelect(); while (transitioning) yield return null;
        Press(deskEntry); yield return null; yield return Tab(2);
        Require(deskTitle.text.Contains("白榆") && ledger.settled<serial,"identity and pending award");
        yield return Hit("ResumeField"); while (transitioning) yield return null;
        yield return null; yield return new WaitForEndOfFrame();
        Require(sim.Phase==SimPhase.Won && sim.Plan.serial==serial && sim.Cargo.material==clean.Matter,"resume pending choice");
        Press(exitChoices[(int)Extraction.Clean]); while (transitioning) yield return null;
        var saved=Journal.Research();
        Require(!Journal.HasRun && Journal.Wins==1 && saved.settled==serial && saved.sites[0].residue==clean.Residue &&
            saved.matter==wallet+clean.Matter && saved.Open(1),"exactly one award");
        yield return CheckDefeat();
        yield return null;
        Require(ledger.SpreadCountdown>0 && deskEntry.text.Contains("蔓延") &&
            spreadClock.style.display.value==DisplayStyle.None,"active profile warning on title");
        yield return CheckSpreadReplay();
        Press(deskEntry); yield return null; yield return Tab(0);
        if (Tips) yield return Hit("AdjutantTips");
        yield return Tab(2);
        Require(!Tips && spreadClock.style.display.value==DisplayStyle.Flex &&
            spreadClock.text.Contains("LF-01") && spreadClock.pickingMode==PickingMode.Ignore &&
            spreadClock.worldBound.yMin>=deskTabs.parent.worldBound.yMax,"clock outside research panel");
        Capture("NextSite");
        yield return Hit("Site1"); while (transitioning) yield return null;
        Require(sim.Plan.site==1 && sim.Ports.Count==2 && sim.OpenGates==0,"mission gate nodes");
        int gateSerial=sim.Plan.serial;
        Require(gateSerial==serial+2,"one intervening loss before the gate mission");
        yield return null; yield return new WaitForEndOfFrame();
        foreach(var size in new[]{new Vector2Int(1024,768),new Vector2Int(1440,600),new Vector2Int(1280,720)})
        {
            yield return CheckWindow(size);
            float gap=spreadClock.worldBound.xMin-(status.worldBound.xMax-status.resolvedStyle.paddingRight);
            Require(spreadClock.style.display.value==DisplayStyle.Flex && gap>=0 &&
                spreadClock.worldBound.yMin>=status.worldBound.yMin &&
                spreadClock.worldBound.yMax<=status.worldBound.yMax,"clock leaves order text clear at "+size);
            Debug.Log($"FRONTIER spread width={Screen.width} gap={gap:F2} tips={Tips}");
            Capture("Spread"+size.x);
        }
        SetPaused(true);
        int pausedTick=run.ticks;
        yield return null; yield return new WaitForEndOfFrame();
        Require(spreadClock.style.display.value==DisplayStyle.Flex && run.ticks==pausedTick,"warning during pause");
        Capture("SpreadPaused");
        SetPaused(false);
        yield return null;
        Press(inventory); yield return null; yield return Tab(3);
        var entrance=sim.Ports[0];
        var exit=sim.Ports[1];
        yield return Hit("GateStyle"+entrance.Node.Id);
        yield return Hit("GateChoice1");
        yield return Hit("RouteNumber3");
        Require(entrance.Node.Flow==GateFlow.Entrance && sim.OpenGates==0,"incomplete route cannot open");
        yield return Hit("GateStyle"+exit.Node.Id);
        Require(!deskBody.Q<Button>("RouteNumber3").enabledSelf,"one-way number rejects bidirectional link");
        yield return Hit("GateChoice2");
        Capture("GateEditor");
        yield return Hit("RouteNumber3");
        Require(sim.OpenGates==2 && sim.Other(entrance)==exit && exit.Online && sim.Other(exit)==null &&
            sim.FieldLoad==4 && RouteStatus(exit).Contains("1 个入口"),"one way mission gates");
        Capture("GateMission");
        Press(deskLayer.Q<Button>("DeskBack")); yield return null;
        Require(PinAt(FrontierPoint(entrance.Node.Row,entrance.Node.Col,.36f)) && selectedUnit==entrance.Node,
            "select entrance");
        nextInspectorUpdate=0;
        RefreshInspector();
        Require(attributes.text.Contains("单向入口") && attributes.text.Contains("3 号门") &&
            attributes.text.Contains("连接至") && attributes.text.Contains("门耗能"),"directed gate readout");
        yield return null; yield return new WaitForEndOfFrame();
        Capture("GateDetails");
        // Exercise the campaign's preplaced gates on the running clock, without modifying
        // energy, cooldowns or the fixture. Keep both pointer gestures within the HUD.
        if (sim.Phase==SimPhase.Prep) EarlyWave();
        int started=run.ticks;
        float deadline=Time.realtimeSinceStartup+12;
        var edit=inspector.Q<Button>("InspectorSetNumber");
        while((run.ticks<=started || !edit.enabledInHierarchy) && Time.realtimeSinceStartup<deadline)
            yield return null;
        yield return new WaitForEndOfFrame();
        Require(CanInteract && pinned && run.ticks>started && Reachable(edit),"retune while playing the waterway");
        var mouse=new Event { type=EventType.MouseDown,button=0,clickCount=1,mousePosition=edit.worldBound.center };
        using(var down=PointerDownEvent.GetPooled(mouse)) { down.target=edit; edit.SendEvent(down); }
        mouse.type=EventType.MouseUp;
        using(var up=PointerUpEvent.GetPooled(mouse)) { up.target=edit; edit.SendEvent(up); }
        yield return null; yield return new WaitForEndOfFrame();
        var six=inspector.Q<Button>("InspectorNumber6");
        Require(Reachable(six) && entrance.Number==3 && sim.OpenGates==2,"mouse opened the number grid only");
        int orders=run.commands.Count;
        var touch=new Touch { fingerId=0, phase=TouchPhase.Began, tapCount=1, position=six.worldBound.center };
        using(var down=PointerDownEvent.GetPooled(touch,EventModifiers.None)) { down.target=six; six.SendEvent(down); }
        touch.phase=TouchPhase.Ended;
        using(var up=PointerUpEvent.GetPooled(touch,EventModifiers.None)) { up.target=six; six.SendEvent(up); }
        Require(run.commands.Count==orders+1 && entrance.Number==6 && entrance.Flow==GateFlow.Entrance &&
            exit.Number==3 && sim.OpenGates==0 && sim.Phase==SimPhase.Wave && pinned && CanInteract,
            "touch renumbers only the entrance in active combat");
        Debug.Log("FRONTIER waterway live gate edit tick="+started+" -> "+run.ticks+" entrance="+entrance.Number);
        ClearSelection();
        Press(inventory); yield return null;
        yield return Tab(2); yield return Hit("Evacuate"); while (transitioning) yield return null;
        Require(!Journal.HasRun && Journal.Wins==1 && ledger.settled==gateSerial,"leave mission");
        Press(deskEntry); yield return null; yield return Tab(0);
        yield return Hit("AdjutantTips");
        Require(Tips,"tips restored");
        Press(deskLayer.Q<Button>("DeskBack")); yield return null;
        // Distinct profiles must not share title damage, a pending departure tool, or campaign records.
        ledger.sites[4].residue=46;
        Require(ledger.Learn("culture") && PersistJournal(),"profile fixture");
        chosenTool=1;
        yield return null; yield return new WaitForEndOfFrame();
        float mark=factionWall.Residue;
        Require(mark>.5f && titleStatus.text.Contains("LF-01") && titleStatus.text.Contains("灰腐残留"),"corruption");
        Capture("MarkedTitle");
        foreach(int id in new[]{2,1})
        {
            Press(profileButton); yield return null; yield return new WaitForEndOfFrame();
            Press(profileRows[id-1]); yield return null; yield return new WaitForEndOfFrame();
            Press(useProfile); yield return null; yield return new WaitForEndOfFrame();
            Require(chosenTool==0 && profileId==id && titleStatus.text.Contains(Adjutant.Lawn(id)),"switched title");
            if (id==2)
            {
                Require(!deskEntry.text.Contains("蔓延") && spreadClock.text=="","no warning in another profile");
                Require(!ledger.outside && !ledger.Has("culture") && factionWall.Residue==0 && !titleStatus.text.Contains("灰腐残留"),"clean title");
                Press(deskEntry); yield return null; yield return Tab(6);
                yield return Hit("OpenWebImport");
                var data=deskBody.Q<TextField>("WebJson");
                data.value=File.ReadAllText("WebRecords.json");
                yield return Hit("PreviewWeb");
                Require(ledger.Web==null && !IsFactionUnlocked("chaos") && data.value=="","preview only");
                yield return Hit("ChooseWeb4");
                Capture("Import");
                Require(ledger.Web==null && !Journal.HasProgress,"no write without confirmation");
                yield return Hit("ConfirmWeb");
                Require(ledger.Web?.name=="云杉 09" && Journal.Research().Web.pending[3]==19 &&
                    ledger.Web.reached[3]==23 && IsFactionUnlocked("chaos") && !NextEndless("chaos") && ledger.data==0,
                    "web records, first run and unlock");
                Require(deskBody.Q<Button>("OpenWebImport")==null,"one-time import");
                CloseDesk(); yield return null; yield return new WaitForEndOfFrame();
            }
            else Require(ledger.Web==null && ledger.outside && ledger.Has("culture") && Mathf.Approximately(factionWall.Residue,mark) &&
                ledger.callSign=="白榆" && Journal.Wins==1,"restored profile");
        }
        Debug.Log("FRONTIER pilot victory, forecast, resume, gates ok="+spaceOk+" reward="+clean.Matter);
    }

    IEnumerator ExerciseFrontier()
    {
        var end=new WaitForEndOfFrame();
        while (!UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
        // Force the initially hidden player to create a drawable window before any readback.
        for (int i=0;i<2;i++)
        {
            Screen.SetResolution(1280,i==0 ? 700 : 720,FullScreenMode.Windowed);
            yield return new WaitForSeconds(.35f);
        }
        yield return new WaitForSeconds(.6f);
        Require(ledger!=null && !ledger.outside && Journal.Wins==0,"fresh profile");
        yield return end; Capture("Title");
        Press(deskEntry);
        yield return null; yield return end;
        Require(deskOpen,"hub");
        Capture("Lab");
        yield return Tab(6);
        var identity=deskBody.Q<TextField>("DefenderName");
        identity.value="守备者02";
        yield return Hit("SaveName");
        Require(string.IsNullOrEmpty(ledger.callSign),"duplicate");
        identity.value="白榆";
        yield return Hit("SaveName");
        Require(Journal.Research().callSign=="白榆" && profileButton.text.Contains("白榆"),"identity");
        // This copy has a unique product name. Exercise real unlock conditions without editing a player profile.
        for(int i=0;i<3;i++) ledger.Observe(i,10,true,1,10,true);
        ledger.matter=75;
        Require(PersistJournal(),"persist fixture");
        yield return Tab(1);
        yield return end; Capture("Research");
        yield return Hit("Tech_root_lock");
        yield return Hit("Tech_blueprint");
        yield return Hit("Tech_gene_lab");
        yield return Hit("Tech_frame_g");
        yield return Hit("Tech_silicon_foundry");
        yield return Hit("Tech_frame_m");
        Require(ledger.Has("frame_g"),"shop unlock");
        foreach(var size in new[]{ new Vector2Int(1024,768),new Vector2Int(1440,600),new Vector2Int(1280,720)})
        {
            yield return CheckWindow(size);
            yield return VerifyBlueprintEditor(size.x);
            yield return Tab(5);
            Require(blueprintDraft==null,"draft removed on tab switch");
            yield return Hit("Guide5"); yield return Hit("Threat12");
            yield return end;
            Capture("Guide"+size.x);
            yield return VerifyFieldGuide(size.x.ToString());
            yield return Tab(6); yield return end; Capture("Settings"+size.x);
            yield return Hit("Sparks");
            Require(!PresentationOptions.Sparks,"disable extra fragments");
            yield return Hit("Sparks");
            Require(PresentationOptions.Sparks,"restore extra fragments");
            yield return Tab(2); yield return end; Capture("Map"+size.x);
            Require(Reachable(deskBody.Q<Button>("Site0")),"first node "+size);
        }
        yield return Hit("Site0");
        while(transitioning) yield return null;
        yield return end;
        Require(OnExpedition && sim.Rows==5 && sim.Cols==9,"departure");
        if (!OnExpedition) { Application.Quit(9); yield break; }
        Capture("Camp");
        Require(run.Issue(CampaignRun.Action.Deploy,0,0,card:"sym_amp"),"generator");
        Require(run.Issue(CampaignRun.Action.Deploy,0,1,card:"sprout"),"host");
        Require(run.Issue(CampaignRun.Action.Deploy,1,0,card:Workshop.GeneShop),"workshop");
        Require(run.Issue(CampaignRun.Action.Deploy,2,0,card:Workshop.MetalShop),"blueprint workshop");
        dirty=true;
        var host=sim.UnitAtCell(0,1);
        var shop=sim.UnitAtCell(1,0);
        Require(board.SoundsPlayed>0,"deployed units silent");
        focusUnit=host.Id;
        yield return null; yield return end;
        Press(inventory);
        yield return null; yield return end;
        Require(deskOpen && deskBattle,"assembly entry");
        Capture("Assembly");
        yield return Tab(4);
        yield return VerifyFieldGuide("Battle");
        yield return Tab(0);
        double budget=sim.Energy;
        yield return end;
        Capture("QueueBlueprint");
        yield return Hit("QueueBlueprint");
        var foundry=sim.UnitAtCell(2,0);
        Require(sim.Energy==budget-20 && foundry.Jobs.Count==1 && foundry.Jobs[0].Product=="frame_m" &&
            sim.Warehouse.Contains("selfgear") && sim.Warehouse.Contains("root_lock") &&
            deskBody.Q<Button>("QueueBlueprint")==null,"paid once and kept the selected parts");
        Capture("QueuedBlueprint");
        string item=sim.Warehouse.Find(x=>Workshop.Side(x)=="M");
        yield return Hit("Install_"+item);
        Require(host.Parts.Count==1,"install");
        yield return Hit("SaveBlueprint");
        Require(ledger.prints.Count==1,"blueprint");
        yield return Hit("Remove_"+item);
        yield return Hit("ApplyBlueprint");
        Require(host.Parts.Count==1 && !sim.Warehouse.Contains(item),"apply");
        Require(!deskBody.Q<Button>("ApplyBlueprint").enabledSelf,"an applied print has no pending parts");
        yield return Tab(1);
        yield return end; Capture("Production");
        if (sim.Warehouse.FindAll(x=>Workshop.Side(x)=="G").Count>=2) yield return Hit("Make_frame_g");
        yield return Tab(2); yield return end; Capture("Recovery");
        Press(deskLayer.Q<Button>("DeskBack")); yield return null;
        Require(!deskOpen && Journal.HasRun,"journal active");
        SetPaused(true); yield return null; yield return end;
        Capture("Pause");
        EnterSelect(); while(transitioning) yield return null;
        battleStarted=false;
        Press(deskEntry); yield return null; yield return Tab(2);
        yield return Hit("ResumeField"); while(transitioning) yield return null;
        Require(sim.UnitAtCell(0,1).Parts.Count==1 && OnExpedition,"restored count");
        var restored=sim.UnitAtCell(2,0);
        Require(restored.Jobs.Count==1 && restored.Jobs[0].Product=="frame_m" &&
            string.Join("|",restored.Jobs[0].Paid)=="rootdrill|quarantine","restore blueprint bill after replacing plan");
        Debug.Log("FRONTIER blueprint restore="+restored.Jobs.Count+" items="+string.Join("|",restored.Jobs[0].Paid));

        yield return null; yield return end;
        Press(inventory); yield return null; yield return Tab(2);
        yield return Hit("Evacuate"); while(transitioning) yield return null;
        Require(screen==UiScreen.Select && !Journal.HasRun && !string.IsNullOrEmpty(Journal.LastReplay),"retreat");
        long stamp=Journal.LastWrite;
        string original=Journal.LastReplay;
        yield return null; yield return end;
        Press(profileButton); yield return null; yield return end;
        var play=archiveLayer.Q<Button>("Watch-"+CampaignSave.FieldMode);
        archiveLayer.Q<ScrollView>().ScrollTo(play);
        yield return null; yield return end;
        Capture("Archive");
        Press(play);
        while(transitioning) yield return null;
        Require(watching!=null,"play session");
        Require(spreadClock.style.display.value==DisplayStyle.None,"no active profile clock in replay");
        if(watching==null) { Application.Quit(9); yield break; }
        if (!watching.Done)
        {
            Press(playbackHold);
            int tick=run.ticks;
            yield return new WaitForSeconds(.35f);
            Require(run.ticks==tick,"hold");
            Press(playbackRate);
            Require(playbackSpeed==2,"playback rate");
            Press(playbackHold);
        }
        for(int i=0;i<1200 && !watching.Done && !watching.Diverged;i++) yield return null;
        Require(watching.Done && !watching.Diverged && sim.UnitAtCell(0,1).Parts.Count==1,"retreat playback");
        yield return new WaitForSeconds(.75f); yield return end; Capture("Playback");
        Press(playbackLayer.Q<Button>("StopPlayback"));
        while(transitioning) yield return null;
        Require(archiveOpen && watching==null && !Journal.HasRun && Journal.LastWrite==stamp && Journal.LastReplay==original,"read only replay");
        CloseArchives();

        yield return CheckVictory();

        Require(TryDepart(0),"revisit after defeat");
        while(transitioning) yield return null;
        Require(sim.Plan.pressure>Site.All[0].Blight && ledger.sites[0].failures==1,"loss increased starting pressure");
        // Freeze the separate lighting / effects fixture at its initial pressure and seed.
        // Never write this prearranged battle to the journal or count it as a played match.
        AttachRun(CampaignRun.Start("chaos",false,46,new Deployment{site=0,serial=1,
            pressure=Site.All[0].Blight,research=ledger.tech.ToArray()}));
        resultSaved=true;
        ResetBoard(true);
        sim.Energy=6000;
        CanonicalUnit Put(string card,int r,int c)
        {
            var slot=sim.Slot(card);
            if (slot==null) { Require(false,"missing "+card); return null; }
            slot.Cooldown=0;
            Require(run.Issue(CampaignRun.Action.Deploy,r,c,card:card),card+" "+sim.LastError);
            return sim.UnitAtCell(r,c);
        }
        Put("ark_oil",0,2);
        Put("ark_accel",0,0); Put("ark_amp",2,0);
        Put("space_accumulator",2,2);
        var a=Put("protocol_tower",0,3); var b=Put("protocol_tower",4,3);
        Put("phase_anchor",2,4);
        var leftHost=Put("observer",1,3); Put("observer",3,3);
        Put("ark_rad",1,4); Put("ark_rad",3,4);
        var rightHost=Put("ark_infantry",2,3);
        Put("sym_amp",4,0); Put("sprout",4,1);
        sim.Plan.locks=new[]{"observer-","ark_infantry-","ark_infantry+"};
        sim.Warehouse.Add("photoskin"); sim.Warehouse.Add("rootdrill");
        Require(run.Issue(CampaignRun.Action.Equip,1,3,card:"photoskin") &&
            run.Issue(CampaignRun.Action.Equip,2,3,card:"rootdrill"),"hand glyphs");
        leftHost.Exposure=48; rightHost.Exposure=73;
        Require(leftHost.Hand<0 && rightHost.Hand>0 && sim.Plan.Immunity(leftHost.CardId,-1)==-1 &&
            sim.Plan.Immunity(rightHost.CardId,1)==2,"lock counts");
        Time.timeScale=0;
        foreach(int step in new[]{1,2,3,4})
        {
            board.Refresh(step==1 ? .08f : .22f);
            yield return null; yield return end;
            Capture("Construction"+step);
        }
        Time.timeScale=1;
        dirty=true;
        yield return null; yield return end;
        Press(inventory); yield return null; yield return Tab(3);
        yield return Hit("GateNumber"+a.Id);
        yield return Hit("GateNumber"+b.Id);
        Require(sim.OpenGates==2,"connected");
        yield return Hit("ShardSide"); Require(sim.ShardEdge==1,"turn");
        yield return end; Capture("Network");
        Press(deskLayer.Q<Button>("DeskBack"));
        yield return null;
        foreach(var u in sim.Units) u.Cooldown=u.CardId=="ark_rad" ? .05 : .35;
        int beams=0, pulses=0;
        sim.Presented+=x=>{ if (x.Type==BattleCueType.Beam) beams++; if(x.Type==BattleCueType.Pulse) pulses++; };
        for(int i=0;i<Threat.All.Length;i++)
        {
            var threat=Threat.All[i];
            var e=sim.SpawnVariant(threat.Key,(Strain)(1+(i*7)%11),i%5,5.15+i/5*.87);
            Require(e!=null,"spawn "+threat.Key);
        }
        sim.PrionTimer=1.4; nextRead=0;
        double start=sim.Time;
        while(sim.Time-start<.40 && run.Active) yield return null;
        Require(beams>=2 && pulses>=2,"simultaneous beams "+beams+" fields "+pulses);
        Require(fieldNote.style.display.value==DisplayStyle.Flex && fieldNote.pickingMode==PickingMode.Ignore,"forecast overlay");
        Time.timeScale=0;
        // Reproduce the 79a6c9a ambient and key light on the exact same paused modern frame.
        // Models, palette, camera, weather geometry and battle logic are intentionally held fixed.
        Relight(50);
        RenderSettings.fogColor=new Color(.18f,.26f,.21f);
        RenderSettings.ambientSkyColor=new Color(.24f,.32f,.26f);
        RenderSettings.ambientEquatorColor=new Color(.14f,.19f,.15f);
        RenderSettings.ambientGroundColor=new Color(.05f,.08f,.05f);
        board.GetComponentInChildren<Light>(true).intensity=.88f;
        yield return null; yield return end;
        Capture("Baseline");
        foreach(int v in new[]{0,50,100}) { Relight(v); yield return null; yield return end; Capture("B"+v); }
        Relight(50);
        board.ZoomAt(Camera.main.WorldToScreenPoint(ViewState.CellToWorld(2,3,sim.Rows,sim.Cols)),5);
        board.UpdateView(1,false);
        yield return null; yield return end; Capture("Signs");
        board.FitView(); board.UpdateView(1,false);
        Time.timeScale=1; Relight(50);
        yield return new WaitForSeconds(.88f); yield return end; Capture("Waves");
        Time.timeScale=0;
        var weaver=CanonicalSimulation.CreateSandbox("weaver").SandboxUnit;
        weaver.Id=sim.NextEntityId++; weaver.Row=1; weaver.Col=1; weaver.VineCooldown=0;
        weaver.Hp-=400; sim.Units.Add(weaver);
        var onNet=sim.SpawnVariant("gearhost",Strain.Base,1,2.7);
        onNet.Speed=0;
        run.Step();
        board.Refresh(.14f);
        Require(sim.ReadVines(1,1,out int paired,out int count,out _,out _) && paired>1 && count==1,
            "deployed network");
        var hit=Camera.main.WorldToScreenPoint(ViewState.CellToWorld(1,1,sim.Rows,sim.Cols)+Vector3.up*.45f);
        Require(PinAt(hit) && selectedUnit==weaver,"select weaver");
        nextInspectorUpdate=0;
        RefreshInspector();
        Require(attributes.text.Contains("生命源泉"),"reserve in inspector");
        yield return null; yield return end; Capture("Vines");
        int sounds=board.SoundsPlayed;
        yield return RebuildBoards();
        yield return LookThroughMirror();
        yield return CheckGateExplosion();
        yield return CheckPullOnVine();
        yield return CheckDualShooter();
        yield return CheckCorrosion();
        yield return CheckAcidAdvance();
        yield return CheckEquipmentReadout();
        yield return CheckCurvaturePanel();
        yield return CheckSideGates();
        yield return CheckInspectorFacing();
        yield return CheckLiveGateEditor();
        yield return CheckSolarPreview();
        yield return CheckContaminatedParts();
        yield return CheckArchiveSeal();
        yield return CheckMarker();
        Time.timeScale=1;
        Debug.Log("FRONTIER ok="+spaceOk+" mobs="+Threat.All.Length+" stock="+sim.Warehouse.Count+" projections="+sim.Copies.Count+" beams="+beams+" pulses="+pulses+" sounds="+sounds);
        Application.Quit(spaceOk ? 0 : 9);
    }

    IEnumerator CheckEquipmentReadout()
    {
        var previous=run;
        var end=new WaitForEndOfFrame();
        run=CampaignRun.Start("chaos",false,42,new Deployment {site=0,serial=1,locks=new[]{"ark_infantry-"},
            research=new[]{"root_lock","coolant",Workshop.GeneShop,Workshop.GeneTag}});
        sim=run.Sim;
        sim.Energy=1500;
        sim.Warehouse.AddRange(new[]{"nerve","coolant","root_lock"});
        Require(run.Issue(CampaignRun.Action.Deploy,0,0,card:"ark_oil") &&
            run.Issue(CampaignRun.Action.Deploy,0,1,card:"ark_infantry") &&
            run.Issue(CampaignRun.Action.Equip,0,1,card:"nerve") &&
            run.Issue(CampaignRun.Action.Deploy,1,0,card:"sym_amp") &&
            run.Issue(CampaignRun.Action.Equip,1,0,card:"root_lock"),"equipment setup "+sim.LastError);
        var gun=sim.UnitAtCell(0,1);
        var cell=sim.Cells[0,1];
        if (!cell.Prion) { cell.Prion=true; sim.PrionTotal++; }
        cell.Terrain=WebTerrain.Root; cell.Chirality=gun.Hand;
        sim.PrionTimer=500;
        ResetBoard(true);
        for(int f=0;f<18;f++) board.Refresh(.05f);
        yield return null; yield return end;
        Require(PinAt(FrontierPoint(0,1,.75f)) && selectedUnit==gun,"select equipped infantry");
        nextInspectorUpdate=0; RefreshInspector();
        double ambient=sim.EnvironmentalExposure(gun);
        Require(ambient==.5 && effectsText.text.Contains("根系减半") &&
            effectsText.text.Contains("根须保护") && effectsText.text.Contains("单锁匹配"),"root and protection");
        yield return null; yield return end;
        Capture("RootCover");
        Require(run.Issue(CampaignRun.Action.Equip,0,1,card:"coolant"),"equip coolant "+sim.LastError);
        gun.Hp=gun.MaxHp*.25;
        board.Refresh(.1f);
        nextInspectorUpdate=0; RefreshInspector();
        double burn=sim.OverloadBurnRate(gun);
        Require(burn>0 && effectsText.text.Contains("每秒烧灼 "+Number(burn)) &&
            effectsText.text.Contains("仅计烧灼") && !effectsText.text.Contains("环境同化") &&
            Adjutant.Front(sim).Contains("仅计烧灼"),"burn warning for neutral hand");
        yield return null; yield return end;
        Capture("Overload");
        gun.Hp=gun.MaxHp*.1;
        nextInspectorUpdate=0; RefreshInspector();
        Require(effectsText.text.Contains("已到烧灼下限") && !Adjutant.Front(sim).Contains("仅计烧灼"),"stop at floor");
        Debug.Log($"FRONTIER root={ambient:F3} burn={burn:F3} floor={sim.OverloadBurnRate(gun):F3}");
        Require(run.Issue(CampaignRun.Action.Unequip,0,1,card:"coolant") &&
            run.Issue(CampaignRun.Action.Unequip,0,1,card:"nerve"),"prepare refit "+sim.LastError);
        gun.Hp=60;
        sim.Warehouse.Add(Workshop.GeneTag);
        sim.Warehouse.Add("quarantine");
        int tick=run.ticks;
        OpenDesk(true);
        yield return null; yield return end;
        var install=deskBody.Q<Button>("Install_"+Workshop.GeneTag);
        Require(install!=null && install.enabledInHierarchy,"graft available");
        if (install!=null)
        {
            deskBody.ScrollTo(install.parent);
            yield return null; yield return end;
            Require(install.parent.Query<Label>().ToList().Exists(label=>label.text.Contains("破盾")),"recipient preview");
            Require(install.parent.worldBound.yMax<=deskBody.worldBound.yMax+1,"preview clipped");
            Capture("GraftPreview");
        }
        yield return Hit("Install_"+Workshop.GeneTag);
        yield return Hit("Install_quarantine");
        Require(gun.MaxHp==480 && System.Math.Abs(gun.Hp-96)<.00001 && run.ticks==tick,"proportional refit");
        CloseDesk();
        nextInspectorUpdate=0; RefreshInspector();
        Require(attributes.text.Contains("防吞食 2 次") && attributes.text.Contains("防翻转 1 次") &&
            effectsText.text.Contains("破盾") && healthLabel.text.Contains("96 / 480"),"graft and plate readout");
        yield return null; yield return end; Capture("GraftArmor");
        gun.Hp=.4;
        nextInspectorUpdate=0; RefreshInspector();
        Require(healthLabel.text.Contains("0.4 / 480"),"fractional HP");
        gun.Hp=.0001;
        nextInspectorUpdate=0; RefreshInspector();
        Require(healthLabel.text.Contains("不足0.01 / 480"),"positive HP never rounded to zero");
        Debug.Log("FRONTIER graft and plate 60/300 -> 96/480, positive fraction "+healthLabel.text);
        run=previous; sim=run.Sim;
        ResetBoard(true);
    }

    IEnumerator CheckCurvaturePanel()
    {
        var previous=run;
        bool wasDirty=dirty;
        var end=new WaitForEndOfFrame();
        run=CampaignRun.Start("chaos",false,42,new Deployment {site=0,serial=1});
        sim=run.Sim;
        sim.Energy=5000;
        CanonicalUnit Put(string card,int r,int c)
        {
            sim.Slot(card).Cooldown=0;
            Require(run.Issue(CampaignRun.Action.Deploy,r,c,card:card),card+" "+sim.LastError);
            return sim.UnitAtCell(r,c);
        }
        Put("space_accumulator",4,0);
        Put("protocol_tower",0,1);
        Put("gravity_controller",2,0);
        var amp=Put("curvature_amp",0,0);
        for(int r=1;r<=3;r++) Put("protocol_tower",r,1);
        for(int r=0;r<4;r++)
            Require(run.Issue(CampaignRun.Action.LinkGate,1+r/2,0,sim.UnitAtCell(r,1).Id),"power two pairs");
        int tick=run.ticks;
        double energy=sim.Energy;
        ResetBoard(true);
        for(int f=0;f<18;f++) board.Refresh(.05f);
        yield return null; yield return end;
        OpenDesk(true,3);
        yield return null; yield return end;
        string name="Curvature"+amp.Id;
        var slider=deskBody.Q<SliderInt>(name);
        Require(slider!=null,"missing curvature control");
        if (slider!=null)
        {
            foreach(int v in new[]{0,16,8})
            {
                slider.value=v;
                yield return null; yield return end;
                int open=v==16 ? 2 : 4, cap=2+(16-v)/4;
                var load=deskBody.Q("NetworkLoad");
                var labels=load.Query<Label>().ToList();
                Require(deskBody.Q<SliderInt>(name)==slider && slider.value==v,"retain slider during drag");
                Require(labels.Exists(l=>l.text.Contains("负载    "+(open*2)+" / 秒")) &&
                    labels.Exists(l=>l.text.Contains("开放 "+open+" 扇") && l.text.Contains("上限 "+cap+" 扇")) &&
                    deskBody.Q<Label>("CurvatureReduction").text.Contains((5*v)+"%"),"live route display "+v);
                Require(sim.OpenGates==open && sim.GateCapacity==cap && sim.Energy==energy && run.ticks==tick,
                    "curvature while paused "+v);
                Debug.Log($"FRONTIER curve={v} tick={run.ticks} energy={energy} open={sim.OpenGates}/{sim.GateCapacity} load={sim.FieldLoad}");
                Capture("Curve"+v);
            }
        }
        CloseDesk();
        ClearSelection();
        tool=CampaignRun.Action.Deploy;
        selectedCard="phase_anchor";
        foreach(double remainder in new[]{.25,.31})
        {
            sim.Energy=sim.EffectiveCost(Workshop.Card(selectedCard))+remainder;
            yield return null;
            board.HoverRow=2; board.HoverCol=2; previewRefresh=0;
            UpdateSpellPreview(); board.Refresh(0);
            bool visible=remainder>.3;
            Require(board.HasMirrorPreview==visible && spellHint.text.Contains("供能不足")==!visible &&
                spellHint.text.Contains("相位锚"),"anchor power warning "+remainder+" "+spellHint.text);
            Require(sim.Mirrors.Count==0 && sim.OpenGates==4 && run.ticks==tick,"preview changed the simulation");
            yield return end;
            Capture(visible ? "AnchorReady" : "AnchorStandby");
        }
        selectedCard=null;
        UpdateSpellPreview();
        // Finish the frozen assembly and preview checks before letting the live HUD advance.
        sim.Energy=energy;
        hudTimer=1;
        Require(run.Issue(CampaignRun.Action.EarlyStart) && sim.Phase==SimPhase.Wave,"start live curvature wave");
        yield return CheckInspectorCurvature(amp);

        // Buildings have no projection. A real observer image must not inherit the last control.
        var eye=Put("observer",1,3);
        sim.Cells[1,3].Shard=1+(int)CellEdge.South;
        run.Step(); board.Refresh(.35f);
        Require(PinAt(FrontierPoint(2,3,.4f)) && selectedUnit==eye && inspectedImage,"select projected observer");
        yield return null; yield return end;
        Require(!CurveControlVisible(),"no curvature control on projection");
        run=previous; sim=run.Sim; dirty=wasDirty;
        ResetBoard(true);
    }

    bool CurveControlVisible()
    {
        var slider=inspector.Q<SliderInt>("InspectorCurvature");
        if (slider==null || slider.panel==null) return false;
        for (VisualElement el=slider;el!=null;el=el.parent)
            if (el.resolvedStyle.display==DisplayStyle.None || !el.visible) return false;
        return true;
    }

    IEnumerator CheckInspectorCurvature(CanonicalUnit amp)
    {
        var end=new WaitForEndOfFrame();
        var point=FrontierPoint(amp.Row,amp.Col,.4f);
        int count=run.commands.Count, tick=run.ticks;
        yield return null;
        ClearSelection();
        Require(CanInteract && InspectAt(point) && selectedUnit==amp && !pinned,"hover curvature amplifier");
        yield return end;
        Require(!CurveControlVisible(),"hover must not expose curvature control");
        BoardClick(point);
        yield return null; yield return end;
        var slider=inspector.Q<SliderInt>("InspectorCurvature");
        Require(CurveControlVisible() && slider.enabledInHierarchy && slider.lowValue==0 && slider.highValue==16,
            "missing live curvature slider");
        if (slider==null) yield break;
        void CheckValue(int v)
        {
            int cap=2+(16-v)/4, open=Mathf.Min(4,cap);
            Require(CanInteract && pinned && selectedUnit==amp && !inspectedImage && !deskOpen && !paused &&
                inspector.Q<SliderInt>("InspectorCurvature")==slider && slider.value==v && amp.CurveDrain==v,
                $"adjust pinned body without leaving battle {v}, slider={slider.value}, setting={amp.CurveDrain}");
            Require(sim.GateCapacity==cap && sim.OpenGates==open && sim.FieldLoad==open*2 &&
                inspector.Q<Label>("InspectorCurveEnergy")?.text.Contains(v+" / 秒")==true &&
                inspector.Q<Label>("InspectorCurveReduction")?.text.Contains((5*v)+"%")==true &&
                inspector.Q<Label>("InspectorCurveCapacity")?.text.Contains((cap-open)+" / "+cap)==true,
                "live energy, cooldown and spare gate capacity "+v);
        }
        CheckValue(8);
        Require(run.commands.Count==count,"selecting the amplifier must not change its setting");
        // Dispatch a continuous drag to the element actually hit at the thumb, including the return to centre.
        var thumb=slider.Q(className:BaseSlider<int>.draggerUssClassName);
        var start=thumb?.worldBound.center ?? slider.worldBound.center;
        var target=slider.panel.Pick(start);
        bool reachable=thumb!=null && target!=null && (target==slider || slider.Contains(target));
        Require(reachable,"curvature thumb obscured or clipped "+slider.worldBound);
        if (!reachable) yield break;
        float speed=Time.timeScale;
        Time.timeScale=1;
        // Use a dedicated touch pointer across frames. A synthetic mouse shares the desktop
        // cursor's pointer ID and can receive unrelated OS motion while the slider has capture.
        var touch=new Touch { fingerId=0, phase=TouchPhase.Began, tapCount=1, position=start };
        using (var down=PointerDownEvent.GetPooled(touch,EventModifiers.None)) { down.target=target; target.SendEvent(down); }
        foreach(int v in new[]{0,16,8})
        {
            int before=run.ticks;
            var to=new Vector2(v==0 ? slider.worldBound.xMin-80 : v==16 ? slider.worldBound.xMax : start.x,start.y);
            touch.phase=TouchPhase.Moved;
            touch.deltaPosition=to-touch.position;
            touch.position=to;
            using (var move=PointerMoveEvent.GetPooled(touch,EventModifiers.None)) { move.target=target; target.SendEvent(move); }
            var cmd=run.commands[run.commands.Count-1];
            count++;
            Require(run.commands.Count==count && cmd.action==CampaignRun.Action.Curvature &&
                cmd.id==amp.Id && cmd.col==v && cmd.tick==before,"single recorded curvature order "+v);
            CheckValue(v);
            for(int i=0;i<90 && run.ticks==before;i++) yield return null;
            Require(run.ticks>before && sim.Phase==SimPhase.Wave,"battle advances during drag "+v);
            CheckValue(v);
        }
        touch.phase=TouchPhase.Ended; touch.deltaPosition=Vector2.zero;
        using (var up=PointerUpEvent.GetPooled(touch,EventModifiers.None)) { up.target=target; target.SendEvent(up); }
        // Also exercise the mouse as a single event batch with no intervening hardware input.
        var mouse=new Event { type=EventType.MouseDown,button=0,clickCount=1,mousePosition=start };
        using (var down=PointerDownEvent.GetPooled(mouse)) { down.target=target; target.SendEvent(down); }
        foreach(int v in new[]{16,8})
        {
            var to=new Vector2(v==16 ? slider.worldBound.xMax : start.x,start.y);
            mouse.type=EventType.MouseDrag;
            mouse.delta=to-mouse.mousePosition;
            mouse.mousePosition=to;
            using (var move=PointerMoveEvent.GetPooled(mouse)) { move.target=target; target.SendEvent(move); }
            count++;
            CheckValue(v);
        }
        mouse.type=EventType.MouseUp; mouse.delta=Vector2.zero;
        using (var up=PointerUpEvent.GetPooled(mouse)) { up.target=target; target.SendEvent(up); }
        Time.timeScale=speed;
        yield return end;
        CheckValue(8);
        Require(run.ticks>tick && run.commands.Count==count && CurveControlVisible() && Reachable(unitDesk) &&
            !dragging && squad.Count==0,
            "live slider leaves the battle clock and selection active");
        Debug.Log("FRONTIER inspector curve 8 -> 0 -> 16 -> 8, ticks "+tick+" -> "+run.ticks);
        Capture("CurveInspector");
        Require(PinAt(FrontierPoint(2,0,.4f)) && selectedUnit==sim.UnitAtCell(2,0),"switch to gravity controller");
        yield return null; yield return end;
        Require(!CurveControlVisible(),"no curvature control on another building");
    }

    IEnumerator CheckSideGates()
    {
        var previous=run;
        var end=new WaitForEndOfFrame();
        run=CampaignRun.Start("chaos",false,42,new Deployment {site=0,serial=1});
        sim=run.Sim;
        sim.Energy=5000;
        CanonicalUnit Put(string card,int r,int c)
        {
            sim.Slot(card).Cooldown=0;
            Require(run.Issue(CampaignRun.Action.Deploy,r,c,card:card),card+" "+sim.LastError);
            return sim.UnitAtCell(r,c);
        }
        Put("space_accumulator",0,0);
        var a=Put("protocol_tower",2,2);
        var b=Put("protocol_tower",2,5);
        var gravity=Put("gravity_controller",2,3);
        Put("curvature_amp",0,1);
        Put("ark_oil",4,0);
        var gun=Put("ark_infantry",3,1);
        run.Step();
        Require(a.ObsSpace && b.ObsSpace && sim.GateCapacity==6,"two nodes in space mode");
        int tick=run.ticks;
        double energy=sim.Energy;
        ResetBoard(true);
        for(int i=0;i<18;i++) board.Refresh(.05f);
        yield return null; yield return end;
        OpenDesk(true,3);
        yield return null; yield return end;
        yield return Hit("GateNumber"+a.Id);
        yield return Hit("GateNumber"+b.Id);
        yield return Hit("AddGate"+a.Id+"_1");
        Require(!deskBody.Q<Button>("RouteNumber1").enabledSelf,"primary pair reserves its number");
        yield return null; yield return end;
        Require(deskBody.Q("RouteNumbers").worldBound.yMax<=deskBody.contentViewport.worldBound.yMax+1,
            "show channel numbers after expanding an edge");
        yield return Hit("GateChoice1");
        yield return null; yield return end;
        var numbers=deskBody.Q("RouteNumbers");
        Debug.Log($"FRONTIER route editor {numbers.worldBound} viewport {deskBody.contentViewport.worldBound} offset {deskBody.scrollOffset}");
        Require(numbers.worldBound.yMin>=deskBody.contentViewport.worldBound.yMin-1 &&
            numbers.worldBound.yMax<=deskBody.contentViewport.worldBound.yMax+1,"show channel numbers without manual scrolling");
        Capture("SideEditor");
        yield return Hit("RouteNumber2");
        yield return Hit("AddGate"+b.Id+"_1");
        yield return Hit("GateChoice2");
        yield return Hit("RouteNumber2");
        Require(sim.OpenGates==4 && sim.Other(a.SideGate(1))==b.SideGate(1) &&
            sim.Other(b.SideGate(1))==null && sim.FieldLoad==8,"independent one-way pair");
        yield return Hit("Transit"+a.Id+"_1_"+gun.Id);
        Require(gun.Row==3 && gun.Col==5 && sim.StatCrossings==1,"friendly selected the south entrance");
        var retry=deskBody.Q<Button>("Transit"+b.Id+"_"+gun.Id);
        Require(retry!=null && !retry.enabledSelf && System.Math.Abs(sim.SecondsUntil(gun.NextTransit)-2)<.00001,
            "paused route through a different gate must show the same traveler cooldown");
        if (retry!=null)
        {
            deskBody.ScrollTo(retry);
            yield return null; yield return end;
            Capture("SideCooldown");
        }
        foreach(var u in new[]{a,b})
        {
            yield return Hit("AddGate"+u.Id+"_3");
            yield return Hit("RouteNumber3");
            yield return Hit("AddGate"+u.Id+"_2");
            yield return Hit("RouteNumber4");
        }
        Require(sim.Ports.Count==8 && sim.OpenGates==6 && sim.FieldLoad==12 &&
            !a.SideGate(2).Online && !b.SideGate(2).Online && sim.Energy==energy && run.ticks==tick,
            "three routes powered and one waiting without a tick");
        deskBody.ScrollTo(deskBody.Q<Button>("GateNumber"+a.Id));
        yield return null; yield return end;
        Capture("SideRoutes");
        CloseDesk();
        ClearSelection();
        yield return null; yield return end;
        Capture("SideField");
        Require(PinAt(FrontierPoint(2,2,.36f)) && selectedUnit==a,"inspect multi-gate node");
        nextInspectorUpdate=0; RefreshInspector();
        Require(attributes.text.Contains("1 号门") && attributes.text.Contains("4 号门") &&
            attributes.text.Contains("单向入口") && attributes.text.Contains("6 / 秒"),"multi-gate readout "+attributes.text);
        yield return null; yield return end;
        Capture("SideDetail");
        gravity.Hp=0;
        run.Step(); board.Refresh(.05f);
        Require(sim.OpenGates==2 && sim.FieldLoad==4 && !a.ObsSpace && a.SideGate(1).Number==2,
            "non-right openings suspend without losing numbers");
        Debug.Log($"FRONTIER side gates ports={sim.Ports.Count} active=6 silent={sim.OpenGates} arrival={gun.Row},{gun.Col}");
        ClearSelection();
        run=previous; sim=run.Sim;
        ResetBoard(true);
    }

    IEnumerator CheckInspectorFacing()
    {
        var previous=run;
        bool wasDirty=dirty;
        var end=new WaitForEndOfFrame();
        run=CampaignRun.Start("chaos",false,42,new Deployment {site=0,serial=1});
        sim=run.Sim; sim.Energy=5000;
        CanonicalUnit Put(string card,int r,int c)
        {
            sim.Slot(card).Cooldown=0;
            Require(run.Issue(CampaignRun.Action.Deploy,r,c,card:card),card+" "+sim.LastError);
            return sim.UnitAtCell(r,c);
        }
        Put("space_accumulator",0,0);
        var a=Put("protocol_tower",2,2);
        var b=Put("protocol_tower",2,5);
        var gravity=Put("gravity_controller",2,3);
        Put("curvature_amp",0,1);
        var anchor=Put("phase_anchor",0,4);
        var observer=Put("observer",1,5);
        run.Step();
        Require(a.ObsSpace && b.ObsSpace && run.Issue(CampaignRun.Action.GateEntrance,1,0,a.Id) &&
            run.Issue(CampaignRun.Action.GateExit,1,0,b.Id) && run.Issue(CampaignRun.Action.SidePair,2,1,a.Id) &&
            run.Issue(CampaignRun.Action.SidePair,2,1,b.Id),"directional main gates with independent south pair");
        for(int i=0;i<40;i++) run.Step();
        Require(run.Issue(CampaignRun.Action.EarlyStart),"start live facing wave");
        ResetBoard(true);
        tool=CampaignRun.Action.Deploy; selectedCard=null;
        for(int i=0;i<18;i++) board.Refresh(.05f);
        var panel=inspector.Q("InspectorFacing");
        Button Edge(int i) => panel.Q<Button>("InspectorEdge"+i);
        Button Flow(int i) => panel.Q<Button>("InspectorFlow"+i);
        var point=FrontierPoint(a.Row,a.Col,.36f);
        yield return null;
        ClearSelection();
        Require(InspectAt(point) && selectedUnit==a && !pinned,"hover main gate");
        yield return end;
        Require(panel.resolvedStyle.display==DisplayStyle.None,"hover cannot turn gates");
        BoardClick(point);
        yield return null; yield return end;
        Require(pinned && selectedUnit==a && CanInteract && Edge(0).ClassListContains("current") &&
            !Edge(0).enabledInHierarchy && !Edge(1).enabledInHierarchy && !Flow(0).enabledInHierarchy &&
            !Flow(2).enabledInHierarchy && Reachable(unitDesk),"current edge, south pair and flow conflicts");
        Capture("GateInspector");
        var side=a.SideGate(1);
        double retune=side.RetuneAt;
        int n=run.commands.Count,tick=run.ticks;
        Press(Edge(2));
        var cmd=run.commands[run.commands.Count-1];
        Require(run.commands.Count==n+1 && cmd.action==CampaignRun.Action.GateEntrance && cmd.id==a.Id &&
            cmd.row==1 && cmd.col==2 && a.Facing==2 && a.Channel==1 && a.Flow==GateFlow.Entrance &&
            sim.Other(sim.Ports.Find(p=>p.Node==a && !p.Additional))?.Node==b,"turn only the numbered entrance");
        Require(side==a.SideGate(1) && side.Number==2 && side.Flow==GateFlow.Pair && side.RetuneAt==retune &&
            sim.Other(side)==b.SideGate(1) && sim.OpenGates==4 && sim.FieldLoad==10,"south route unchanged");
        yield return null; yield return end;
        Require(Edge(2).ClassListContains("current") && !Edge(0).enabledInHierarchy &&
            sim.SecondsUntil(a.RetuneAt)>0 && CanInteract,"gate retune locks the old edge");
        float speed=Time.timeScale, deadline=Time.realtimeSinceStartup+5;
        Time.timeScale=1;
        while(run.ticks-tick<40 && Time.realtimeSinceStartup<deadline) yield return null;
        Time.timeScale=speed;
        nextInspectorUpdate=0; RefreshInspector();
        Require(run.ticks-tick>=40 && sim.Phase==SimPhase.Wave && CanInteract && selectedUnit==a &&
            Edge(0).enabledInHierarchy && !Edge(1).enabledInHierarchy,"battle continues through gate cooldown");
        gravity.Hp=0;
        run.Step(); board.Refresh(.05f); nextInspectorUpdate=0; RefreshInspector();
        Require(!a.ObsSpace && !Edge(3).enabledInHierarchy && !side.Online && side.Number==2,"silent gate limits");

        BoardClick(FrontierPoint(anchor.Row,anchor.Col,.4f));
        yield return null; yield return end;
        Require(selectedUnit==anchor && Edge(1).ClassListContains("current") && !Edge(3).enabledInHierarchy &&
            sim.ImageOf(observer.Id)?.Lane==0,"anchor faces south at top boundary");
        n=run.commands.Count;
        Press(Edge(0));
        yield return null; yield return end;
        cmd=run.commands[run.commands.Count-1];
        var image=sim.ImageOf(observer.Id);
        Require(run.commands.Count==n+1 && cmd.action==CampaignRun.Action.TurnEdge && cmd.id==anchor.Id &&
            cmd.col==0 && anchor.Facing==0 && Edge(0).ClassListContains("current") && Edge(1).enabledInHierarchy &&
            image!=null && image.Lane==1 && image.Col==4 && CanInteract,"anchor turns and relocates the projection");
        Capture("AnchorInspector");
        Require(PinAt(FrontierPoint(b.Row,b.Col,.36f)) && selectedUnit==b,"select numbered exit");
        yield return null; yield return end;
        n=run.commands.Count;
        Press(Flow(1));
        Require(run.commands.Count==n+1 && b.Flow==GateFlow.Entrance && b.Channel==1 && b.Facing==0 &&
            b.SideGate(1).Number==2 && !Flow(2).enabledInHierarchy && sim.OpenGates==0,
            "change exit to inlet without renumbering or leaving a phantom connection");
        run=previous; sim=run.Sim; dirty=wasDirty;
        ResetBoard(true);
    }

    IEnumerator CheckLiveGateEditor()
    {
        var previous=run;
        bool wasDirty=dirty;
        var end=new WaitForEndOfFrame();
        run=CampaignRun.Start("chaos",false,42,new Deployment {site=0,serial=1});
        sim=run.Sim; sim.Energy=5000;
        CanonicalUnit Put(string card,int r,int c)
        {
            sim.Slot(card).Cooldown=0;
            Require(run.Issue(CampaignRun.Action.Deploy,r,c,card:card),card+" "+sim.LastError);
            return sim.UnitAtCell(r,c);
        }
        Put("space_accumulator",0,0);
        var a=Put("protocol_tower",2,2);
        var b=Put("protocol_tower",2,5);
        var gravity=Put("gravity_controller",2,3);
        Put("curvature_amp",0,1);
        run.Step();
        Require(run.Issue(CampaignRun.Action.LinkGate,1,0,b.Id) &&
            run.Issue(CampaignRun.Action.SideExit,2,1,b.Id) &&
            run.Issue(CampaignRun.Action.SidePair,3,3,b.Id),"destinations for live gate edits");
        for(int i=0;i<40;i++) run.Step();
        Require(run.Issue(CampaignRun.Action.EarlyStart),"start live gate editor wave");
        ResetBoard(true);
        tool=CampaignRun.Action.Deploy; selectedCard=null;
        for(int i=0;i<18;i++) board.Refresh(.05f);
        yield return null; yield return end;
        ClearSelection();
        BoardClick(FrontierPoint(a.Row,a.Col,.36f));
        yield return null; yield return end;
        var panel=inspector.Q("InspectorFacing");
        Button Key(string name)=>panel.Q<Button>("Inspector"+name);
        IEnumerator Tap(string name)
        {
            var button=Key(name);
            Press(button);
            yield return null; yield return end;
            Require(CanInteract && pinned && selectedUnit==a && sim.Phase==SimPhase.Wave && !paused && !deskOpen,
                "stay on the active node in combat after "+name);
        }
        void AdvanceCooldown()
        {
            for(int i=0;i<40;i++) run.Step();
            board.Refresh(.1f);
            nextInspectorUpdate=0;
            RefreshInspector();
        }
        int count=run.commands.Count, tick=run.ticks;
        yield return Tap("SetNumber");
        Require(!Key("Number2").enabledSelf && Reachable(Key("Number1")) &&
            Key("Number1").ClassListContains("peer") && Key("Number3").ClassListContains("peer") &&
            !Key("Number8").ClassListContains("peer"),"mark only compatible main numbers with counterparts");
        Capture("GateNumberInspector");
        yield return Tap("Number1");
        Require(run.commands.Count==count+1 && a.Channel==1 && a.Facing==0 && sim.OpenGates==2 &&
            !Key("SetNumber").enabledSelf,"assign a paired main gate in combat");
        yield return Tap("AddSide");
        Require(!Key("Number8").enabledSelf && !Key("Edge0").enabledSelf,"pick an empty edge before a number");
        yield return Tap("Edge3");
        yield return Tap("Flow2");
        Require(!Key("Number2").enabledSelf,"reject a duplicate exit");
        yield return Tap("SetNumber"); // Cancel. No commands or retunes on the proposed edge.
        Require(!a.HasSideGates && a.SideGate(3)==null && run.commands.Count==count+1,"cancel side creation");
        yield return Tap("AddSide");
        yield return Tap("Edge1");
        yield return Tap("Flow1");
        Require(!Key("Number1").enabledSelf && !Key("Number3").enabledSelf &&
            Key("Number2").ClassListContains("peer"),"protect both two-way numbers and suggest the single exit");
        foreach(var size in new[]{new Vector2Int(1024,768),new Vector2Int(1440,600),new Vector2Int(1280,720)})
        {
            yield return CheckWindow(size);
            Require(Reachable(Key("Number2")) && Reachable(Key("Number8")) && Reachable(Key("SetNumber")) &&
                Reachable(unitDesk) && details.contentViewport.worldBound.height>24 &&
                panel.worldBound.yMax<details.worldBound.yMin+1,"gate layout "+size+" "+panel.worldBound+" "+details.worldBound);
            Capture("GateAdd"+size.x);
        }
        Require(run.commands.Count==count+1 && !a.HasSideGates,"no orders from the open editor");
        yield return Tap("Number2");
        Require(run.commands.Count==count+2 && a.SideGate(1)?.Flow==GateFlow.Entrance &&
            sim.Other(a.SideGate(1))==b.SideGate(1) && sim.OpenGates==4 && !Key("RemoveGate").enabledSelf,
            "add south entrance without waiting for main cooldown");
        float speed=Time.timeScale, deadline=Time.realtimeSinceStartup+12;
        Time.timeScale=1;
        while(run.ticks-tick<40 && Time.realtimeSinceStartup<deadline) yield return null;
        Time.timeScale=speed;
        nextInspectorUpdate=0; RefreshInspector();
        yield return null; yield return end;
        Require(run.ticks-tick>=40 && !Key("Edge0").enabledSelf && Reachable(Key("Edge2")) &&
            Key("Side1").ClassListContains("current"),"time advances on the selected side gate");
        count=run.commands.Count;
        yield return Tap("Edge2");
        var cmd=run.commands[run.commands.Count-1];
        Require(run.commands.Count==count+1 && cmd.action==CampaignRun.Action.MoveSideGate && cmd.id==a.Id &&
            cmd.row==1 && cmd.col==2 && a.SideGate(1)?.Number==0 && a.SideGate(2)?.Number==2 &&
            sim.Other(a.SideGate(2))==b.SideGate(1) && sim.OpenGates==4 && Key("Side2").ClassListContains("current"),
            "turn entrance with a single order while keeping both paths");
        Capture("GateMovedInspector");
        yield return Tap("Main");
        Require(!Key("Edge1").enabledSelf && !Key("Edge2").enabledSelf,"cannot turn over an occupied or cooling edge");
        yield return Tap("SetNumber");
        yield return Tap("Number8");
        Require(a.Channel==8 && a.Facing==0 && sim.Other(a.SideGate(2))==b.SideGate(1) &&
            sim.OpenGates==2,"renumber main without changing the extra link");
        AdvanceCooldown();
        yield return Tap("Side2");
        Require(panel.Q<Label>("FacingNote").text.Contains("连接至 3 行 6 列"),"live exit on the active side");
        Capture("GateSideInspector");
        yield return Tap("SetNumber");
        yield return Tap("Flow0");
        Require(a.SideGate(2)?.Flow==GateFlow.Entrance && sim.OpenGates==2,"maintain the old connection until commit");
        yield return Tap("Number3");
        Require(a.SideGate(2)?.Flow==GateFlow.Pair && sim.Other(a.SideGate(2))==b.SideGate(3) &&
            !b.SideGate(1).Online && a.Channel==8,"change side number and flow together");
        yield return Tap("Main");
        yield return Tap("SetNumber");
        yield return Tap("RemoveGate");
        Require(a.Channel==0 && a.HasSideGates && sim.OpenGates==2,"close only the main gate");
        AdvanceCooldown();
        yield return Tap("Side2");
        yield return Tap("RemoveGate");
        Require(!a.HasSideGates && !b.SideGate(3).Online && sim.OpenGates==0 && !Key("Edge2").enabledSelf &&
            Key("Main").ClassListContains("current") && Key("RemoveGate").resolvedStyle.display==DisplayStyle.None,
            "remove only the requested edge and prevent a double close");
        yield return Tap("AddSide");
        yield return Tap("Edge1");
        gravity.Hp=0;
        run.Step(); board.Refresh(.05f); nextInspectorUpdate=0; RefreshInspector();
        yield return null; yield return end;
        Require(!a.ObsSpace && !Key("Number8").enabledSelf && Reachable(Key("SetNumber")),
            "losing space while adding cannot commit an invalid edge");
        Require(PinAt(FrontierPoint(b.Row,b.Col,.36f)) && selectedUnit==b,"switch to peer");
        yield return null; yield return end;
        Require(panel.Q("InspectorNumbers").resolvedStyle.display==DisplayStyle.None &&
            Key("Main").ClassListContains("current") && !a.HasSideGates,"discard draft on node switch");
        Debug.Log("FRONTIER inspector gate numbers 01 -> 08 -> off, side south 02 -> west 02 -> west 03 -> removed");
        run=previous; sim=run.Sim; dirty=wasDirty;
        ResetBoard(true);
    }

    IEnumerator CheckSolarPreview()
    {
        var previous=run;
        var end=new WaitForEndOfFrame();
        run=CampaignRun.Start("chaos",false,42,new Deployment {site=0,serial=1});
        sim=run.Sim;
        sim.Energy=5000; sim.PrionTimer=500;
        void Put(string card,int r,int c) =>
            Require(run.Issue(CampaignRun.Action.Deploy,r,c,card:card),card+" "+sim.LastError);
        Put("sym_amp",0,0);
        Put("sym_converter",1,0);
        Put("sym_core",2,0);
        Put("ark_oil",4,0);
        Put("ark_infantry",1,4);
        sim.Warehouse.Add("nerve");
        Require(run.Issue(CampaignRun.Action.Equip,1,4,card:"nerve"),"solar host");
        sim.UnitAtCell(1,4).Exposure=100;
        run.Step();
        var gray=sim.Enemies.Find(e=>e.Gray);
        Require(run.Issue(CampaignRun.Action.TurnEdge,col:1),"project solar target");
        Put(Workshop.Mirror,1,4);
        var ordinary=sim.SpawnEnemyAt("crawler",2,5,500);
        Require(gray!=null && sim.ImageOf(gray.Id)?.Lane==2,"reflected gray infantry");
        ResetBoard(true);
        for(int f=0;f<18;f++) board.Refresh(.05f);
        ClearSelection();
        tool=CampaignRun.Action.Deploy;
        selectedCard="solar_strike";
        int tick=run.ticks;
        double energy=sim.Energy;
        yield return null;
        board.HoverRow=2; board.HoverCol=4; previewRefresh=0;
        UpdateSpellPreview(); board.Refresh(0);
        Require(spellHint.text.Contains("普通 1×100") && spellHint.text.Contains("灰腐 1×200") &&
            spellHint.text.Contains("能量 9") && run.ticks==tick && sim.Energy==energy,
            "solar preview counts bodies once "+spellHint.text);
        yield return end;
        Capture("SolarPreview");
        Put("solar_strike",2,4);
        Require(gray.Hp==25 && ordinary.Hp==400 && sim.ImageOf(gray.Id).Health==gray.Hp &&
            sim.Energy==energy-9 && sim.SolarChain==1,"solar blast");
        Debug.Log($"FRONTIER solar gray={gray.Hp} ordinary={ordinary.Hp} next={sim.SolarStrikePower(true)}");
        selectedCard=null;
        UpdateSpellPreview();
        run=previous; sim=run.Sim;
        ResetBoard(true);
    }

    IEnumerator CheckContaminatedParts()
    {
        var previous=run;
        var end=new WaitForEndOfFrame();
        run=CampaignRun.Start("chaos",false,42,new Deployment {site=0,serial=1,research=new[]{"coolant"}});
        sim=run.Sim;
        sim.Energy=5000; sim.PrionTimer=500; sim.Warehouse.Clear();
        void Deploy(string card,int r,int c) =>
            Require(run.Issue(CampaignRun.Action.Deploy,r,c,card:card),card+" "+sim.LastError);
        Deploy("sym_amp",1,0); Deploy("ark_oil",0,0); Deploy("ark_infantry",1,4);
        foreach(var part in new[]{"nerve","coolant"})
        {
            sim.Warehouse.Add(part);
            Require(run.Issue(CampaignRun.Action.Equip,1,4,card:part),"equip "+part);
        }
        sim.UnitAtCell(1,4).Hp=0;
        run.Step();
        var body=sim.Remains(1,4);
        sim.Cells[1,4].Prion=true; sim.PrionTotal++;
        var virus=sim.SpawnEnemyAt("biter",1,4.13);
        ResetBoard(true);
        for(int i=0;i<18;i++) board.Refresh(.05f);
        yield return null; yield return end;
        OpenDesk(true,2);
        yield return null; yield return end;
        string key="Remains"+body.Id;
        var row=deskBody.Q(key);
        Require(row!=null && row.Query<Label>().ToList().Exists(l=>l.text.Contains("病毒可继承")) &&
            row.Query<Button>().ToList().TrueForAll(b=>!b.enabledSelf),"warn before salvage");
        deskBody.ScrollTo(row);
        yield return null; yield return end;
        Capture("Contaminated");
        CloseDesk();
        run.Step();
        for(int i=0;i<5;i++) board.Refresh(.05f);
        yield return null; yield return end;
        Require(PinAt(FrontierPoint(virus.PosRow,virus.ColF,.40f)) && selectedEnemy==virus,"inspect carrier");
        nextInspectorUpdate=0; RefreshInspector();
        Require(effectsText.text.Contains("可再继承 0 件") && effectsText.text.Contains("击杀可入库    "+Workshop.Name("nerve")) &&
            virus.Inherited.Contains("nerve") &&
            body.Mods.Count==1 && body.Mods[0]=="coolant","carrier inventory");
        yield return null; yield return end; Capture("Carrier");
        while(sim.Warehouse.Count<sim.WarehouseCap) sim.Warehouse.Add("root_lock");
        nextInspectorUpdate=0; RefreshInspector();
        Require(effectsText.text.Contains("击杀可入库    无（满仓）"),"no room for an inherited part");
        sim.Warehouse.Clear();
        ClearSelection();
        Deploy("purge_spore",1,4);
        while(sim.Warehouse.Count<sim.WarehouseCap) sim.Warehouse.Add("root_lock");
        OpenDesk(true,2);
        yield return null; yield return end;
        row=deskBody.Q(key);
        Require(!row.Query<Button>().ToList().Find(b=>b.text=="回收").enabledSelf &&
            row.Query<Label>().ToList().Exists(l=>l.text.Contains("仓库空间不足")),"over-capacity remains stay intact");
        sim.Warehouse.Clear();
        var other=new Corpse { Id=sim.NextEntityId++,Row=1,Col=4,Name="测试残骸",Card="sprout",Sample=true,Hand=-1,Life=20,MaxLife=28 };
        sim.Corpses.Add(other);
        sim.Cells[1,4].OutpostUntil=sim.Time+10;
        DrawDesk(true);
        yield return null; yield return end;
        var otherRow=deskBody.Q("Remains"+other.Id);
        Require(otherRow.Query<Label>().ToList().Exists(l=>l.text.Contains("左旋芽孢射手样本")),"hand and sample preview");
        deskBody.ScrollTo(otherRow);
        yield return null; yield return end;
        Capture("StackedRemains");
        double before=sim.Energy;
        Press(otherRow.Query<Button>().ToList().Find(b=>b.text=="切除"));
        yield return null; yield return end;
        Require(sim.Energy==before-18 && !sim.Corpses.Contains(other) && sim.Corpses.Contains(body) &&
            sim.Cells[1,4].OutpostUntil>sim.Time && run.commands[run.commands.Count-1].id==other.Id,"target corpse not workshop");
        row=deskBody.Q(key);
        var take=row.Query<Button>().ToList().Find(b=>b.text=="回收");
        Require(take!=null && take.enabledSelf && !row.Query<Label>().ToList().Exists(l=>l.text.Contains("病毒可继承")),
            "cleaned tile can be salvaged");
        Press(take);
        yield return null; yield return end; CloseDesk();
        Require(sim.Warehouse.Count==1 && sim.Warehouse.Contains("coolant") && run.commands[run.commands.Count-1].id==body.Id,"remaining component only");
        virus.Hp=0;
        run.Step();
        Require(sim.Warehouse.Count==2 && sim.Warehouse.Contains("nerve") && sim.Cargo.recovered==1,"one carrier drop");
        Debug.Log($"FRONTIER remains transfer={virus.Inherited.Count} salvage={sim.Cargo.recovered} warehouse={sim.Warehouse.Count}");
        run=previous; sim=run.Sim;
        ResetBoard(true);
    }

    IEnumerator CheckArchiveSeal()
    {
        var previous=run;
        int oldFocus=focusUnit;
        bool wasDirty=dirty;
        var end=new WaitForEndOfFrame();
        run=CampaignRun.Start("chaos",false,42,new Deployment { site=7,serial=1,
            research=new[]{Workshop.GeneShop,"frame_g"} });
        sim=run.Sim;
        sim.Energy=5000; sim.PrionTimer=500; sim.Warehouse.Clear();
        CanonicalUnit Place(string card,int r,int c)
        {
            Require(run.Issue(CampaignRun.Action.Deploy,r,c,card:card),card+" "+sim.LastError);
            return sim.UnitAtCell(r,c);
        }
        var shop=Place(Workshop.GeneShop,0,0);
        var supply=Place("ark_oil",1,0);
        var gun=Place("ark_infantry",1,2);
        foreach(var u in new[]{supply,gun})
        {
            sim.Warehouse.Add("nerve");
            Require(run.Issue(CampaignRun.Action.Equip,u.Row,u.Col,card:"nerve"),"fit "+u.CardId);
        }
        sim.Warehouse.AddRange(new[]{"nerve","root_lock","nerve","root_lock"});
        Require(run.Issue(CampaignRun.Action.Fabricate,id:shop.Id,card:"frame_g"),"start test order");
        double output=sim.EnergyPerSecond();
        sim.WaveIndex=2;
        Require(run.Issue(CampaignRun.Action.EarlyStart) && sim.Embargo,"start archive wave three");
        double sealedOutput=sim.EnergyPerSecond();
        Require(output>sealedOutput && shop.DormantUntil==25 && gun.DormantUntil==25 &&
            supply.DormantUntil==25,"archive production and host seals");
        double cost=shop.Jobs[0].Remaining;
        ResetBoard(true);
        for(int i=0;i<18;i++) board.Refresh(.05f);
        yield return null; yield return end;
        Button Unlock()=>deskBody.Query<Button>().ToList().Find(b=>b.text=="解除查封");
        bool HasLabel(string token)=>deskBody.Query<Label>().ToList().Exists(x=>x.text.Contains(token));
        sim.Energy=29; focusUnit=shop.Id;
        OpenDesk(true,1);
        yield return null; yield return end;
        Require(energyValue.text=="29" && Unlock()!=null && !Unlock().enabledSelf && HasLabel("已暂停") && HasLabel("换齿权查封中") &&
            !deskBody.Q<Button>("Make_frame_g").enabledSelf,"insufficient energy must disable release");
        Capture("SealedShop");
        sim.Energy=300; DrawDesk(true);
        yield return null; yield return end;
        Press(Unlock());
        yield return null; yield return end;
        Require(Unlock()==null && sim.Energy==270 && sim.StatUnsealed==1 && energyValue.text=="270" && deskStock.text.Contains("270") &&
            shop.DormantUntil==0 && gun.DormantUntil==25 && sim.EnergyPerSecond()==sealedOutput &&
            HasLabel("制备中") && shop.Jobs[0].Remaining==cost,"unseal only the selected shop on pause");
        Capture("ReleasedShop");
        focusUnit=gun.Id;
        yield return Tab(0);
        var remove=deskBody.Q<Button>("Remove_nerve");
        Require(remove!=null && !remove.enabledSelf && !deskBody.Q<Button>("Install_root_lock").enabledSelf &&
            HasLabel("换齿权查封中"),"no fitting or removal on a sealed host");
        Capture("SealedHost");
        Press(Unlock());
        yield return null; yield return end;
        yield return Hit("Remove_nerve");
        Require(gun.Parts.Count==0 && sim.Energy==240 && sim.StatUnsealed==2 && energyValue.text=="240" &&
            inventory.text=="装配 "+sim.Warehouse.Count &&
            supply.DormantUntil==25,"independent unsealing and removal");
        CloseDesk();
        for(int i=0;i<10;i++) run.Step();
        Require(shop.Jobs[0].Remaining<cost,"resume original order");
        for(int i=10;i<501;i++) run.Step();
        Require(supply.DormantUntil<=sim.Time && sim.StatUnsealed==2,"remaining seal times out for free");
        Debug.Log($"FRONTIER embargo paid={sim.StatUnsealed} power={output:0.00}/{sealedOutput:0.00} timeout={sim.Time:0.00}");
        run=previous; sim=run.Sim; focusUnit=oldFocus; dirty=wasDirty;
        ResetBoard(true);
    }

    IEnumerator CheckMarker()
    {
        var previous=run;
        var end=new WaitForEndOfFrame();
        run=CampaignRun.Start("chaos",false,42,new Deployment {site=0,serial=1});
        sim=run.Sim;
        sim.Energy=1500; sim.PrionTimer=500;
        sim.Warehouse.Add("nerve");
        Require(run.Issue(CampaignRun.Action.Deploy,3,0,card:"space_accumulator") &&
            run.Issue(CampaignRun.Action.Deploy,3,1,card:"protocol_tower") &&
            run.Issue(CampaignRun.Action.Deploy,1,0,card:"observer") &&
            run.Issue(CampaignRun.Action.Deploy,0,0,card:"ark_oil") &&
            run.Issue(CampaignRun.Action.Deploy,1,2,card:"ark_infantry") &&
            run.Issue(CampaignRun.Action.Equip,1,2,card:"nerve"),"mark setup "+sim.LastError);
        var host=sim.UnitAtCell(1,2);
        var marker=sim.UnitAtCell(1,0);
        host.Exposure=48;
        sim.StartWave(); sim.SpawnQueue.Clear();
        var virus=sim.SpawnEnemyAt("biter",1,2.42,1800);
        marker.Cooldown=0;
        ResetBoard(true);
        for(int i=0;i<18;i++) board.Refresh(.05f);
        for(int i=0;i<5;i++) { run.Step(); board.Refresh(.05f); }
        Require(virus.MarkSource==marker.Id && sim.MarkedContact(virus,out double _) ==host,"marked target in contact");
        yield return null; yield return end;
        Require(PinAt(FrontierPoint(1,2.58,.32f)) && selectedEnemy==virus,"pin marked virus");
        nextInspectorUpdate=0; RefreshInspector();
        Require(effectsText.text.Contains("宿主灰腐") && effectsText.text.Contains("接触 +10 / 秒"),"read active contact");
        yield return null; yield return end; Capture("MarkedVirus");
        virus.StunTimer=1;
        nextInspectorUpdate=0; RefreshInspector();
        Require(effectsText.text.Contains("接触 +0 / 秒"),"stun halts transmission");
        virus.Hp=0; host.Exposure=100; marker.Cooldown=0;
        for(int i=0;i<6;i++) { run.Step(); board.Refresh(.05f); }
        var gray=sim.Enemies.Find(e=>e.Gray);
        Require(gray!=null && gray.MarkSource==marker.Id,"observer marked converted host");
        yield return null; yield return end;
        Require(PinAt(FrontierPoint(gray.PosRow,gray.ColF,.60f)) && selectedEnemy==gray,"pin converted host");
        nextInspectorUpdate=0; RefreshInspector();
        Require(effectsText.text.Contains("灰腐完成 100%") && effectsText.text.Contains("左旋"),"marked conversion readout");
        yield return null; yield return end; Capture("MarkedGray");
        gray.MarkTimer=0;
        nextInspectorUpdate=0; RefreshInspector();
        Require(!effectsText.text.Contains("灰腐完成"),"mark expiry");
        Debug.Log($"FRONTIER mark source={marker.Id} virus={virus.Id} converted={gray.Id} hand={gray.Hand}");
        run=previous; sim=run.Sim;
        ResetBoard(true);
    }

    IEnumerator CheckCorrosion()
    {
        var previous=run;
        var end=new WaitForEndOfFrame();
        run=CampaignRun.Start("chaos",false,42,new Deployment {site=0,serial=1,
            locks=new[]{"ark_infantry-","ark_infantry+"}});
        sim=run.Sim;
        sim.Energy=1500;
        sim.Warehouse.Add("nerve");
        Require(run.Issue(CampaignRun.Action.Deploy,0,0,card:"ark_oil") &&
            run.Issue(CampaignRun.Action.Deploy,0,1,card:"ark_infantry") &&
            run.Issue(CampaignRun.Action.Equip,0,1,card:"nerve"),"corrosion setup");
        var gun=sim.UnitAtCell(0,1);
        gun.Exposure=100;
        run.Step();
        sim.StartWave(); sim.SpawnQueue.Clear();
        var first=sim.SpawnEnemyAt("crawler",0,2.8,2000);
        var next=sim.SpawnEnemyAt("crawler",1,2.8,1500);
        first.Speed=next.Speed=0;
        gun.Cooldown=0;
        if (!sim.Cells[1,3].Prion) { sim.Cells[1,3].Prion=true; sim.PrionTotal++; }
        ResetBoard(true);
        for(int f=0;f<18;f++) board.Refresh(.05f);
        for(int i=0;i<25 && next.Corrosion<=0;i++) {run.Step(); board.Refresh(.05f);}
        gun.Cooldown=30;
        for(int i=0;i<7;i++) {run.Step(); board.Refresh(.05f);}
        Require(first.CorrosionSource==gun.Id && next.CorrosionSource==gun.Id &&
            next.Corrosion>0 && next.Hp<1500,"corrosion links");
        yield return null; yield return end;
        Require(PinAt(FrontierPoint(1,2.8,.26f)) && selectedEnemy==next,"select spread target");
        nextInspectorUpdate=0; RefreshInspector();
        Require(effectsText.text.Contains("腐蚀    基础 "+Number(next.Corrosion)) &&
            effectsText.text.Contains("动员步兵  1 行 2 列"),"dose and owner in inspector");
        yield return null; yield return end;
        Capture("Corrosion");
        next.Hp=.01;
        run.Step(); board.Refresh(.05f);
        Require(!next.Alive && next.LastUnit==gun.Id && !sim.Cells[1,3].Prion,"splash kill cleansed");
        for(int i=0;i<70;i++) {run.Step(); board.Refresh(.05f);}
        Require(PinAt(FrontierPoint(0,2.8,.26f)) && selectedEnemy==first,"select first target");
        nextInspectorUpdate=0; RefreshInspector();
        Require(first.CorrosionEnd<sim.Time && !effectsText.text.Contains("腐蚀    基础") &&
            !effectsText.text.Contains("施加者"),"expired readout");
        yield return null; yield return end;
        Capture("AfterCorrosion");
        Debug.Log($"FRONTIER corrosion={first.Corrosion:F4}/{next.Corrosion:F4} source={gun.Id} kill={next.LastUnit}");
        run=previous; sim=run.Sim;
        ResetBoard(true);
    }

    IEnumerator CheckAcidAdvance()
    {
        var previous=run;
        var end=new WaitForEndOfFrame();
        run=CampaignRun.Start("chaos",true,44,new Deployment());
        sim=run.Sim;
        for(int r=1;r<=3;r++)
        {
            var plant=CanonicalSimulation.CreateSandbox("sym_amp").SandboxUnit;
            plant.Id=sim.NextEntityId++; plant.Row=r; plant.Col=0;
            sim.Units.Add(plant);
        }
        var wall=sim.UnitAtCell(2,0);
        wall.Parts.Add("photoskin");
        wall.Parts.Add("quarantine");
        sim.StartWave(); sim.SpawnQueue.Clear();
        var e=sim.SpawnEnemyAt("acid_spitter",2,2.99);
        e.AttackCooldown=0;
        ResetBoard(true);
        void Advance(int ticks)
        {
            for (int i=0;i<ticks;i++)
            {
                run.Step();
                if (i>=ticks-12) board.Refresh(.05f);
            }
            nextInspectorUpdate=0;
            RefreshInspector();
        }
        Advance(225);
        yield return null; yield return end;
        Require(PinAt(FrontierPoint(2,e.ColF,.35f)) && selectedEnemy==e,"select acid spitter");
        nextInspectorUpdate=0; RefreshInspector();
        Require(e.StalledShots==7 && effectsText.text.Contains("7 / 8") &&
            attributes.text.Contains("预计落点"),"warn before advancing fire");
        yield return null; yield return end;
        Capture("AcidStalled");
        Advance(52);
        Require(e.AdvancingFire && e.ColF<2.99 && effectsText.text.Contains("边射边推进") &&
            !effectsText.text.Contains("酸液落空"),"closing on a repaired target");
        yield return null; yield return end;
        Capture("AcidAdvance");
        double from=e.ColF;
        Advance(680);
        Require(!e.AdvancingFire && e.BlockedTime>12 && wall.Alive &&
            effectsText.text.Contains("近战 ×") && !effectsText.text.Contains("边射边推进") &&
            !attributes.text.Contains("预计落点"),"ranged guidance ends in melee");
        yield return null; yield return end;
        Capture("AcidMelee");
        Debug.Log($"FRONTIER acid 7/8 advanced={from:F3} contact={e.ColF:F3} melee={CanonicalSimulation.BlockedPower(e):F2}");
        run=previous; sim=run.Sim;
        ResetBoard(true);
    }

    IEnumerator CheckDualShooter()
    {
        var previous=run;
        var end=new WaitForEndOfFrame();
        run=CampaignRun.Start("chaos",false,42,new Deployment {site=0,serial=1,
            locks=new[]{"multi_shooter-","multi_shooter+"}});
        sim=run.Sim;
        CanonicalUnit Plant(string id,int r,int c)
        {
            var actor=CanonicalSimulation.CreateSandbox(id).SandboxUnit;
            actor.Id=sim.NextEntityId++; actor.Row=r; actor.Col=c;
            sim.Units.Add(actor);
            return actor;
        }
        var shooter=Plant("multi_shooter",2,3);
        for(int n=0;n<9;n++) if (n!=4) Plant("sym_rooter",1+n/3,2+n%3);
        sim.Warehouse.Add("photoskin");
        Require(run.Issue(CampaignRun.Action.Equip,2,3,card:"photoskin"),"gene on shooter");
        run.Step();
        ResetBoard(true);
        for(int f=0;f<20;f++) board.Refresh(.05f);
        yield return null; yield return end;
        var body=board.transform.Find("Unit3D_multi_shooter");
        var skin=body.GetComponent<SkinnedMeshRenderer>();
        var rig=body.GetComponent<ModelRig3D>();
        var mesh=skin.sharedMesh; var buds=skin.bones;
        Require(!shooter.Fused && shooter.HeadCount==7 && rig.HeadCount==7,"normal before binding");
        Require(PinAt(FrontierPoint(2,3,.86f)) && selectedUnit==shooter,"select seven heads");
        var cam=Camera.main;
        var focus=body.position+Vector3.up*.76f;
        var normal=cam.transform.position;
        for(int form=0;form<2;form++)
        {
            if (form==1)
            {
                Require(run.Issue(CampaignRun.Action.AdvanceBlight,id:shooter.Id),"begin binding");
                shooter.Exposure=99.95;
                for(int t=0;t<22;t++) { run.Step(); board.Refresh(.05f); }
                Require(shooter.Fused && shooter.Lock==2 && shooter.HeadCount==7 && rig.HeadCount==7 &&
                    skin.sharedMesh!=mesh && skin.bones.Length==buds.Length,"dual model");
                var after=skin.bones;
                for(int i=0;i<buds.Length;i++) Require(after[i]==buds[i],"binding replaced bone "+i);
            }
            nextInspectorUpdate=0; RefreshInspector();
            Require(effectsText.text.Contains("双锁齿环")==shooter.Fused,"dual readout");
            status.text=form==0 ? "多头射手    /    融合前" : "多头射手    /    双锁融合";
            cam.transform.position=focus-cam.transform.forward*3.75f;
            yield return null; yield return end;
            Capture(form==0 ? "NormalShooter" : "DualShooter");
        }
        shooter.ShieldMax=100; shooter.ShieldHp=70;
        board.Refresh(0);
        nextInspectorUpdate=0; RefreshInspector();
        yield return null; yield return end; Capture("DualShield");
        var bars=board.transform.Find("Health bars").GetComponent<MeshFilter>();
        var meshBars=bars.sharedMesh;
        int gauge=System.Array.FindIndex(meshBars.colors32,c=>c.r==215 && c.g==139 && c.b==252)-4;
        var points=meshBars.vertices;
        Require(gauge>=16 && Vector3.Distance(points[1],points[8])<.0001f &&
            Vector3.Distance(points[2],points[11])<.0001f,"compact shield and HP align");
        float Clearance()
        {
            if (gauge<0) return float.NegativeInfinity;
            float lower=cam.WorldToScreenPoint(bars.transform.TransformPoint(points[gauge])).y;
            float top=0;
            for(int i=0;i<rig.HeadCount;i++)
            {
                var muzzle=rig.Emitter("multi_shooter",i);
                top=Mathf.Max(top,cam.WorldToScreenPoint(muzzle+cam.transform.up*.07f).y);
            }
            return lower-top;
        }
        float close=Clearance();
        cam.transform.position=normal;
        yield return null; yield return end; Capture("DualDistance");
        float far=Clearance();
        Debug.Log($"FRONTIER gauge gap={close:F2}/{far:F2} px");
        Require(close>0 && far>0,"gauge above top bud");
        Debug.Log("FRONTIER dual heads="+rig.HeadCount+" bones="+skin.bones.Length+" vertices="+mesh.vertexCount+"/"+skin.sharedMesh.vertexCount);
        run=previous; sim=run.Sim;
        ResetBoard(true);
    }

    IEnumerator CheckPullOnVine()
    {
        var previous=run;
        var end=new WaitForEndOfFrame();
        run=CampaignRun.Start("chaos",true,128,new Deployment());
        sim=run.Sim;
        sim.Energy=5000;
        Require(run.Issue(CampaignRun.Action.Deploy,0,0,card:"sym_amp") &&
            run.Issue(CampaignRun.Action.Deploy,0,1,card:"sym_rooter") &&
            run.Issue(CampaignRun.Action.Deploy,1,3,card:"wood_wall"),"tether scene");
        var host=sim.UnitAtCell(1,3);
        var vine=sim.SpawnVariant("parasite",Strain.Base,1,3.1);
        sim.GravityLensFields.Add(new GravityLensField{Row=3,Col=3,NextTick=99,ExpiresAt=99});
        ResetBoard(true);
        for(int i=0;i<39;i++) { run.Step(); board.Refresh(.05f); }
        yield return null; yield return end;
        Require(vine.Captive==host.Id && vine.Mass==2,"mass while attached");
        Require(PinAt(FrontierPoint(vine.PosRow,vine.ColF,.32f)) && selectedEnemy==vine,"select parasite");
        nextInspectorUpdate=0; RefreshInspector();
        Require(effectsText.text.Contains("实木壁垒") && effectsText.text.Contains("含宿主质量"),"parasite details");
        Require(attributes.text.Contains("吸血威力") &&
            attributes.text.Contains("下次吸血    "+Number(System.Math.Max(0,vine.SkillAt-sim.Time))+" 秒") &&
            !attributes.text.Contains("近战间隔"),"live drain instead of idle attack clock");
        yield return null; yield return end;
        Capture("Tether");
        Require(PinAt(FrontierPoint(1,3,.4f)) && selectedUnit==host,"select host");
        nextInspectorUpdate=0; RefreshInspector();
        Require(effectsText.text.Contains("合计质量 2"),"host details");
        for(int i=0;i<21;i++) { run.Step(); board.Refresh(.05f); }
        nextInspectorUpdate=0; RefreshInspector();
        Require(!effectsText.text.Contains("合计质量") && vine.Captive==0 &&
            vine.Mass==1 && sim.UnitAtCell(1,3)==host,"vine detached");
        yield return null; yield return end;
        Capture("Detached");
        Debug.Log("FRONTIER tether=detached mass="+vine.Mass+" host="+host.Row+","+host.Col);
        run=previous; sim=run.Sim;
        ResetBoard(true);
    }

    // Inspect the three outcomes with the same layout. The scene is frozen outside manual steps.
    IEnumerator CheckGateExplosion()
    {
        var previous=run;
        var end=new WaitForEndOfFrame();
        for(int scenario=0;scenario<3;scenario++)
        {
            bool open=scenario!=1, mirror=scenario==2;
            run=CampaignRun.Start("chaos",true,42,new Deployment());
            sim=run.Sim;
            sim.Energy=5000;
            Require(run.Issue(CampaignRun.Action.Deploy,0,0,card:"space_accumulator") &&
                run.Issue(CampaignRun.Action.Deploy,1,4,card:"protocol_tower"),"gate scene");
            sim.Slot("protocol_tower").Cooldown=0;
            Require(run.Issue(CampaignRun.Action.Deploy,3,1,card:"protocol_tower"),"deploy exit");
            var a=sim.UnitAtCell(1,4);
            var b=sim.UnitAtCell(3,1);
            Require(run.Issue(CampaignRun.Action.GateEntrance,2,0,a.Id) &&
                run.Issue(CampaignRun.Action.GateExit,2,0,b.Id),"assign fuse route");
            CanonicalUnit secondary=null;
            if (mirror)
            {
                sim.Slot("protocol_tower").Cooldown=0;
                Require(run.Issue(CampaignRun.Action.Deploy,1,2,card:"protocol_tower"),"secondary target");
                secondary=sim.UnitAtCell(1,2);
                sim.Cells[2,2].Shard=2;
            }
            if (!open) sim.Cells[1,4].JamUntil=sim.Time+8;
            for(int i=0;i<24;i++) run.Step();
            var e=sim.SpawnVariant("capacitor",Strain.Space,1,5.4);
            ResetBoard(true);
            board.Refresh(.35f);
            int pulses=0,echoes=0; BattleCue burst=default,echo=default;
            sim.Presented+=x=>{
                if (x.BlastRadius==0) return;
                if (x.FromImage) { echoes++; echo=x; }
                else { pulses++; burst=x; }
            };
            for(int i=0;i<18;i++) { run.Step(); board.Refresh(.05f); }
            yield return null; yield return end;
            Require(PinAt(FrontierPoint(e.PosRow,e.ColF,.38f)) && selectedEnemy==e,"pick capacitor");
            nextInspectorUpdate=0;
            RefreshInspector();
            Require(attributes.text.Contains(open ? "4 行 3 列" : "引爆倒计时") &&
                attributes.text.Contains("自爆") && !attributes.text.Contains("近战间隔"),"blast readout "+attributes.text);
            yield return null; yield return end;
            Require(attributes.text.Contains("投影自爆")==mirror &&
                (!mirror || attributes.text.Contains("33.75") && attributes.text.Contains("3 行 3 列")),
                "reflected readout "+attributes.text);
            string name=mirror ? "MirrorBlast" : open ? "GateBlast" : "LocalBlast";
            Capture(name+"Warning");
            var charge=board.transform.Find("Enemy3D_capacitor");
            Require(charge,"expected a visible capacitor before detonation");
            ClearSelection();
            for(int i=0;i<60 && !e.Detonated;i++) { run.Step(); board.Refresh(.05f); }
            Require(e.Transited==open && e.Detonated && pulses==1 && burst.Hostile &&
                burst.Z==(open ? -1 : 1) && (a.Hp<a.MaxHp)!=open && (b.Hp<b.MaxHp)==open,"blast point "+name);
            Require(echoes==(mirror ? 1 : 0) && (!mirror ||
                echo.Hostile && echo.Z==0 && echo.X==-1 && secondary.Hp==266.25 && b.Hp==165),"mirror endpoint "+name);
            board.Refresh(.074f);
            yield return null; yield return end;
            Vector3 point=new Vector3((float)burst.X,0,(float)burst.Z);
            Require(charge && (charge.position-point).sqrMagnitude<.00001f &&
                charge.GetComponent<ModelRig3D>().Current.Death>0,"death pose at blast point "+name);
            Capture(name+"Hit");
            Debug.Log("FRONTIER blast="+name+" point="+burst.X+","+burst.Z+" HP="+a.Hp+"/"+b.Hp+
                (mirror ? "/"+secondary.Hp : ""));
        }
        run=previous; sim=run.Sim;
        ResetBoard(true);
    }

    // A controlled rendering fixture. Leave the real journal, pending mission and tape untouched.
    IEnumerator LookThroughMirror()
    {
        var previous=run;
        int site=System.Array.FindIndex(Site.All,x=>x.Mission==Mission.Cone);
        run=CampaignRun.Start("chaos",false,88,new Deployment{site=site,serial=1});
        sim=run.Sim;
        sim.Energy=6000;
        Require(run.Issue(CampaignRun.Action.Deploy,0,0,card:"ark_oil") &&
            run.Issue(CampaignRun.Action.Deploy,1,5,card:"ark_accel") &&
            run.Issue(CampaignRun.Action.Deploy,2,1,card:"ark_sniper"),"deploy sniper");
        var gun=sim.UnitAtCell(2,1);
        sim.Warehouse.Add("nerve");
        Require(run.Issue(CampaignRun.Action.Equip,2,1,card:"nerve"),"left-handed equipment");
        sim.Cells[2,1].Shard=1+(int)CellEdge.South;
        run.Step();
        ResetBoard(true);
        tool=CampaignRun.Action.Deploy;
        selectedCard=null;
        status.text=sim.Plan.Site.Name;
        board.Refresh(.35f);
        var end=new WaitForEndOfFrame();
        yield return null; yield return end;
        Require(gun.Hand==-1 && sim.ImageOf(gun.Id)?.Hand==1,"opposing hands");
        float Green(int r) => board.transform.Find("Tile_"+r+"_3").GetComponent<Renderer>().sharedMaterial.GetColor("_EmissionColor").g;
        for (int side=0;side<2;side++)
        {
            Require(PinAt(FrontierPoint(2+side,1,.41f)) && selectedUnit==gun && inspectedImage==(side==1),"sniper side "+side);
            nextInspectorUpdate=0; previewRefresh=0;
            RefreshInspector(); UpdateSpellPreview(); board.Refresh(0);
            Require(attributes.text.Contains(side==0 ? "向上偏" : "向下偏"),"handed inspector "+side);
            Require(Green(side==0 ? 1 : 4)>.18f && Green(side==0 ? 3 : 2)<.18f,"highlighted wing "+side);
            yield return null; yield return end;
            Capture(side==0 ? "SniperBody" : "SniperImage");
        }
        var ghost=board.transform.Find("Projection_"+gun.Id);
        var body=ViewState.CellToWorld(2,1,sim.Rows,sim.Cols)+Vector3.up*.36f;
        var direction=(body-Camera.main.transform.position).normalized;
        ghost.position+=body+direction*2-ghost.TransformPoint(ghost.GetComponent<ModelRig3D>().PickBounds.center);
        Require(PinAt(Camera.main.WorldToScreenPoint(body)) && selectedUnit==gun && !inspectedImage,"body in front");
        ghost.position-=direction*4;
        Require(PinAt(Camera.main.WorldToScreenPoint(body)) && selectedUnit==gun && inspectedImage,"image in front");
        run=previous; sim=run.Sim;
        ResetBoard(true);
    }
}
