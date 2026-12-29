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
    static void CheckSpace()
    {
        if (!Application.productName.StartsWith("RailQA-")) { Application.Quit(9); return; }
        Application.runInBackground = true;
        var game = FindAnyObjectByType<GameBootstrap>();
        game.StartCoroutine(game.ExerciseSpace());
    }

    bool spaceOk = true;
    Texture2D buffer;
    void Require(bool value,string item)
    {
        if (value) return;
        spaceOk = false;
        Debug.LogError("SPACE fail "+item);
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

    Vector2 SpacePoint(double row,double col,float y=0) =>
        Camera.main.WorldToScreenPoint(ViewState.CellToWorld(row,col,sim.Rows,sim.Cols)+Vector3.up*y);

    void CheckGateBadge(string name,string resolution)
    {
        var label=board.transform.Find(name);
        Require(label && label.gameObject.activeInHierarchy && !string.IsNullOrEmpty(label.GetComponent<TextMesh>()?.text),
            resolution+" missing "+name);
        if (!label) return;
        var camera=Camera.main;
        float clearance=float.PositiveInfinity;
        var bounds=label.GetComponent<MeshRenderer>().localBounds;
        // Cover both the rendered glyphs and the plate with its coloured underline.
        bounds.Encapsulate(new Vector3(-.34f,-.16f,0));
        bounds.Encapsulate(new Vector3(.34f,.14f,0));
        var bottom=RuntimePanelUtils.ScreenToPanel(status.panel,new Vector2(0,Screen.height));
        float scale=Screen.height/bottom.y;
        foreach (float x in new[]{bounds.min.x,bounds.max.x})
        foreach (float y in new[]{bounds.min.y,bounds.max.y})
        {
            var p=camera.WorldToScreenPoint(label.TransformPoint(new Vector3(x,y,0)));
            clearance=Mathf.Min(clearance,p.x-areaA.worldBound.xMax*scale,Screen.width-p.x,
                Screen.height-p.y-labStrip.worldBound.yMax*scale,p.y-Screen.height+status.worldBound.yMin*scale);
            Require(p.z>0 && OnBattleField(p),resolution+" covered "+name+" at "+p);
        }
        Debug.Log($"SPACE badge {resolution} {name} clearance={clearance:F1}px");
        Require(clearance>=4,resolution+" margin "+name);
    }

    // The recorder only exists in this isolated probe. Feed each RGB frame straight
    // to the encoder, instead of staging about 6 GB of uncompressed pixels.
    static System.Diagnostics.Process SpaceRecorder()
    {
        string[] args=System.Environment.GetCommandLineArgs();
        int flag=System.Array.IndexOf(args,"-space-encoder");
        if (flag<0) return null;
        if (!Application.productName.StartsWith("RailQA-",System.StringComparison.Ordinal) ||
            flag+1>=args.Length || !Path.IsPathRooted(args[flag+1]) ||
            !string.Equals(Path.GetFileName(args[flag+1]),"ffmpeg.exe",System.StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid capture environment");
        return System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName=args[flag+1], UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true,
            WorkingDirectory=Directory.GetCurrentDirectory(),
            Arguments="-n -loglevel error -f rawvideo -pixel_format rgb24 -video_size 1280x720 -framerate 30 "+
                "-i pipe:0 -vf vflip -c:v libx264 -threads 4 -preset veryfast -pix_fmt yuv420p -crf 16 -movflags +faststart Space.mp4"
        });
    }

    IEnumerator ExerciseSpace()
    {
        var eof = new WaitForEndOfFrame();
        while (!UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
        yield return new WaitForSeconds(.6f);
        Press(labButton);
        yield return null;
        while (transitioning) yield return null;
        yield return null;
        Require(sim.Lab != null && !NextEndless("third") && !SaveFor("third",false).HasRun,"lab entry or protocol isolation");
        if (sim.Lab == null) { Application.Quit(8); yield break; }
        var lab = sim.Lab;
        foreach (var size in new[]{new Vector2Int(1024,768),new Vector2Int(1440,600),new Vector2Int(1280,720)})
        {
            for (int retry=0;retry<3;retry++)
            {
                Screen.SetResolution(size.x,size.y,FullScreenMode.Windowed);
                for (int i=0;i<90 && (size.x != Screen.width || size.y != Screen.height);i++) yield return null;
                yield return new WaitForSeconds(.3f);
                if (size.x == Screen.width && size.y == Screen.height) break;
            }
            yield return eof;
            string resolution = Screen.width+"x"+Screen.height;
            Capture("Layout"+resolution);
            Require(size.x == Screen.width && size.y == Screen.height,"resolution "+resolution);
            CheckGateBadge("Gate A",resolution);
            CheckGateBadge("Gate B",resolution);
            foreach (var key in new[]{gateA,gateB,edgeA,edgeB,gatePower,startLab})
                Require(Reachable(key),resolution+" "+key.name);
            foreach (int row in new[]{0,sim.Rows-1})
                foreach (int col in new[]{0,sim.Cols-1})
                    Require(OnBattleField(SpacePoint(row,col)),resolution+" corner "+row+" "+col+" "+SpacePoint(row,col));
            Debug.Log("SPACE layout "+resolution+" "+spaceOk);
        }

        Press(gateA);
        yield return null;
        Require(lab.State == LinkState.Unpaired && lab.Load == 0,"unpaired");
        yield return eof;
        Capture("Unpaired");
        Press(gateB);
        yield return null;
        Require(lab.Linked && lab.A.Number == 2 && lab.B.Number == 2,"pair");
        Press(edgeA);
        yield return null;
        Require(lab.A.Edge == CellEdge.South,"rotation");
        for (int i=0;i<2;i++) { Press(edgeA); yield return null; }
        Require(lab.A.Edge == CellEdge.East,"outward edge skip");
        Press(gatePower);
        yield return null;
        Require(lab.State == LinkState.Off,"gate off");
        Press(gatePower);
        yield return null;
        Require(lab.Linked,"gate on");
        SetPaused(true);
        yield return eof;
        Capture("Pause");
        Require(CurrentSave.TryResume(out var restored,out _) && restored != null &&
            restored.spatialLab && restored.Sim.Lab.A.Number == 2 && restored.Sim.Lab.Linked,"settings resume");
        SetPaused(false);
        yield return null;
        Require(PinAt(SpacePoint(0,6,.34f)) && selectedUnit == lab.A.Node,"inspect node");
        yield return eof;
        var left=inspector.Q<Button>("InspectorEdge2");
        var right=inspector.Q<Button>("InspectorEdge0");
        Require(!inspector.Q<Button>("InspectorEdge3").enabledInHierarchy,"lab north edge blocked");
        Require(inspector.Q("InspectorGateTabs").resolvedStyle.display==DisplayStyle.None &&
            inspector.Q("InspectorNumber5").resolvedStyle.display==DisplayStyle.None,"only four lab numbers");
        Press(inspector.Q<Button>("InspectorNumber4"));
        yield return null; yield return eof;
        Require(lab.A.Number==4 && lab.A.Edge==CellEdge.East && !lab.Linked && gateA.text.Contains("#4"),
            "lab inspector changes just A's number and updates the top strip");
        Press(inspector.Q<Button>("InspectorNumber2"));
        yield return null; yield return eof;
        Require(lab.Linked && lab.B.Number==2 && pinned,"restore A pairing without leaving the inspector");
        Press(left);
        yield return null;
        Require(lab.A.Edge==CellEdge.West && lab.A.Number==2 && lab.Linked && pinned,"turn A from inspector");
        Press(right);
        yield return null; yield return eof;
        Require(lab.A.Edge==CellEdge.East && lab.Linked && right.ClassListContains("current"),"restore A from inspector");
        Capture("GateDetails");
        ClearSelection();
        Time.captureFramerate = 30;
        // Do not let the desktop cursor collect motes in a fixed-input recording.
        StartCoroutine(SuppressProbeMouse());
        yield return null;
        bool picked = false, closed = false;
        int frames = 0;
        using var encoder=SpaceRecorder();
        using (var stream=encoder?.StandardInput.BaseStream)
        {
            for (int wave=1;wave<=3 && run.Active;wave++)
            {
                Require(sim.ActiveWaveId == wave && sim.Phase == SimPhase.Prep,"prep "+wave);
                yield return new WaitForSeconds(.3f);
                if (wave == 2)
                {
                    Press(mirrorPower); yield return null;
                    Require(!lab.Reflecting && lab.Images.Count == 0,"deactivate mirror");
                    Press(mirrorPower); yield return null;
                    Require(lab.Reflecting && lab.Images.Count == 1,"activate mirror");
                    var projection = lab.Images[0];
                    Require(PinAt(SpacePoint(projection.Row,projection.Col,.4f)) && inspectedImage &&
                        selectedUnit == projection.Friend,"pick projection");
                    Require(attributes.text.StartsWith("投影") && attributes.text.Contains("水平镜面") &&
                        attributes.text.IndexOf("投影",System.StringComparison.Ordinal)==attributes.text.LastIndexOf("投影",System.StringComparison.Ordinal) &&
                        attributes.text.Contains("来源") && badge.text.Contains("独立开火"),"one set of projection coordinates");
                    yield return eof;
                    Capture("MirrorDetails");
                    ClearSelection();
                }
                if (wave == 3)
                {
                    Press(gravityPower); yield return null;
                    Require(!lab.Pulling,"gravity off");
                    Press(gravityPower); yield return null;
                    Require(lab.Pulling,"gravity on");
                    Press(cardButtons["observer"].Btn); yield return null;
                    BoardClick(SpacePoint(2,1));
                    Require(sim.UnitCount("observer") == 2,"deploy first");
                }
                for (int i=0;i<30;i++) { yield return eof; Capture(i == 15 ? "Prep"+wave : null,stream); frames++; }
                Debug.Log("SPACE wave "+wave+" start frame "+frames);
                Press(startLab);
                yield return null;
                Require(sim.Phase == SimPhase.Wave,"start "+wave);
                bool teleported = false, reflected = false, linked = false;
                for (int i=0;i<3600 && sim.Phase == SimPhase.Wave;i++)
                {
                    if (wave == 3 && sim.UnitCount("observer") == 2 && sim.GetCardAvailability("observer").Available)
                    {
                        BoardClick(SpacePoint(2,2));
                        Require(sim.UnitCount("observer") == 3,"deploy second");
                    }
                    yield return eof;
                    string image = null;
                    if (wave == 1 && lab.Wave.Crossings > 0 && !teleported) { teleported=true; image="Crossing"; }
                    if (wave == 2 && lab.Wave.MirrorShots > 0 && !reflected) { reflected=true; image="MirrorShot"; }
                    if (wave == 2 && lab.Wave.LinkedKills > 0 && !linked) { linked=true; image="Linked"; }
                    if (wave == 3 && (i == 90 || i == 149 || i == 222 || i == 545 || i == 693)) image="Mass"+i;
                    if (wave == 3 && lab.LinkTripped && !closed) { closed=true; image="Closure"; }
                    if (wave == 2 && lab.Wave.EnemyCopies > 0 && !picked)
                        foreach (var copy in lab.Images)
                        {
                            if (!copy.Hostile || !copy.Alive) continue;
                            picked = board.PickEntity(SpacePoint(copy.Row,copy.Col,.33f),out var id,out var foe,out var ghost) &&
                                id == copy.SourceId && foe && ghost;
                            if (picked) break;
                        }
                    Capture(image,stream);
                    frames++;
                }
                Debug.Log($"SPACE wave {wave} end frame {frames} kills {sim.StatKills} core {sim.Core} energy {sim.Energy:0.00}");
                if (sim.Phase == SimPhase.Wave) break;
            }
            for (int i=0;i<45;i++) { yield return eof; Capture(i == 26 ? "Result" : null,stream); frames++; }
        }
        if (encoder!=null && (!encoder.WaitForExit(60000) || encoder.ExitCode!=0))
            throw new IOException("Space video encoding failed");
        Time.captureFramerate = 0;
        Require(sim.Phase == SimPhase.Won && sim.Reports.Count == 3 && picked && closed,"outcomes "+sim.Phase+" pick="+picked+" closure="+closed);
        Require(FinishSave() && !CurrentSave.HasRun && CurrentSave.History.Count == 1,"settlement");
        if (sim.Reports.Count == 3)
        {
            var first = sim.Reports[0].Spatial;
            var second = sim.Reports[1].Spatial;
            var last = sim.Reports[2].Spatial;
            Require(first.Crossings == 3 && second.LinkedKills > 0 && last.LightCount > 0 && last.HeavyCount > 0 &&
                last.LightShift/last.LightCount > last.HeavyShift/last.HeavyCount,"wave metrics");
            OpenReview();
            yield return new WaitForSeconds(.25f);
            yield return eof;
            Capture("Review");
            CloseReview();
            yield return null;
            Press(again); yield return null;
            Require(run.spatialLab && run.Active && sim.ActiveWaveId == 1 && sim.Lab.A.Number == 1,"restart");
            SetPaused(true);
            EnterSelect();
            while (transitioning) yield return null;
            yield return null;
            yield return eof;
            Capture("Entry");
            Press(profileButton);
            yield return new WaitForSeconds(.2f);
            yield return eof;
            Capture("Profiles");
            Require(archiveOpen && !NextEndless("third") && SaveFor("third",false,true).HasRun,"profile");
            OpenHistory(CampaignSave.LabMode);
            yield return eof;
            Capture("History");
            Require(reviewWaves?.Count == 3 && reviewWaves[1].Spatial.LinkedKills == second.LinkedKills,"archive");
            CloseReview(); CloseArchives();
            yield return null;
            EnterBattle("third");
            while (transitioning) yield return null;
            yield return null;
            Require(!run.spatialLab && sim.Lab == null && sim.TotalWaves == 6 &&
                labStrip.style.display == DisplayStyle.None && SaveFor("third",false,true).HasRun,"regular battle");
            yield return eof;
            Capture("Normal");
        }
        Debug.Log($"SPACE ok={spaceOk} frames={frames} pick={picked} closure={closed}");
        Application.Quit(spaceOk ? 0 : 4);
    }

    IEnumerator SuppressProbeMouse()
    {
        var end = new WaitForEndOfFrame();
        while (Time.captureFramerate == 30)
        {
            yield return end;
            blockPointerFrame = Time.frameCount+1;
        }
    }
}
