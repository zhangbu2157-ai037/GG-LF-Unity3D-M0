using GeneGearSim.Canonical;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class GameBootstrap
{
    CampaignRun.Playback watching;
    VisualElement playbackLayer;
    Label playbackState;
    Button playbackHold, playbackRate;
    bool returnToArchive, holding;
    int playbackSpeed;
    float finishPose;
    int lastReplaySecond=-1;

    void BuildPlayback(VisualElement root)
    {
        // Intercept input over the old controls, even at the end of a recording.
        playbackLayer=new VisualElement {name="Playback"};
        playbackLayer.style.position=Position.Absolute;
        playbackLayer.style.left=playbackLayer.style.top=playbackLayer.style.right=playbackLayer.style.bottom=0;
        playbackLayer.style.display=DisplayStyle.None;
        playbackLayer.style.justifyContent=Justify.FlexEnd;
        root.Add(playbackLayer);
        var bar=DeskRow(playbackLayer);
        Inset(bar,18,5);
        bar.style.backgroundColor=Ink;
        bar.style.borderTopColor=PortalInk; bar.style.borderTopWidth=2;
        playbackState=TextBlock(bar,"",18,PortalInk);
        playbackState.style.flexGrow=1;
        playbackHold=DeskButton(bar,"暂停",HoldReplay,false,102);
        playbackRate=DeskButton(bar,"× 1",SpeedReplay,false,88);
        DeskButton(bar,"回到档案    Esc",ExitPlayback,true,168).name="StopPlayback";
    }

    void Watch(string mode)
    {
        if (!archiveOpen || profileId!=selectedProfile || transitioning || !SaveRun() || !FinishSave()) return;
        var tape=Defender(profileId)[mode].OpenRecording();
        if (tape==null) { ShowArchiveError("回放与当前规则不兼容或记录不完整，原档案已保留。"); return; }
        CloseArchives();
        battleStarted=false;
        watching=tape;
        AttachRun(tape.Battle);
        ResetBoard(false);
        holding=false; playbackSpeed=1; finishPose=0;
        playbackRate.text="× 1";
        playbackHold.text="暂停";
        lastReplaySecond=-1;
        screen=UiScreen.Battle;
        playbackLayer.style.display=DisplayStyle.Flex;
        playbackLayer.BringToFront();
        transitionVeil.BringToFront();
        ShowTime();
        board.BattleCameraPose(out var pos,out var rot);
        UpdateHud(); BeginTransition(pos,rot);
    }

    void HoldReplay()
    {
        if (watching==null || watching.Done || watching.Diverged) return;
        holding=!holding;
        playbackHold.text=holding ? "继续" : "暂停";
    }
    void SpeedReplay()
    {
        playbackSpeed=playbackSpeed>=8 ? 1 : playbackSpeed*2;
        playbackRate.text="× "+playbackSpeed;
    }
    void ExitPlayback()
    {
        if (watching==null || transitioning) return;
        playbackLayer.style.display=DisplayStyle.None;
        EnterSelect();
        ApplyReadOnly(false);
        watching=null;
        returnToArchive=true;
    }
    static string DisplayTime(int seconds) => $"{seconds/60:00}:{seconds%60:00}";
    void ShowTime()
    {
        int sec=(int)((run.ticks-watching.StartTick)*CanonicalSimulation.DefaultStep);
        int len=Mathf.CeilToInt((float)((watching.EndTick-watching.StartTick)*CanonicalSimulation.DefaultStep));
        bool finished=watching.Done || watching.Diverged;
        if (watching.Done && !watching.Diverged) sec=len;
        if (lastReplaySecond==(finished ? int.MaxValue : sec)) return;
        lastReplaySecond=finished ? int.MaxValue : sec;
        string text=watching.Diverged ? "回放中断 · 命令不匹配" : !finished ? run.endless ? "末波回放" : "只读回放" :
            run.Active ? "已撤离" : sim.Phase==SimPhase.Won ? "防守成功" : "核心失守";
        playbackState.text=text+"    "+BattleTitle+"    "+DisplayTime(sec)+"  /  "+DisplayTime(len);
        playbackHold.SetEnabled(!finished); playbackRate.SetEnabled(!finished);
    }
    void ApplyReadOnly(bool readOnly)
    {
        var pause=hud.Q<Button>(className:"pause-key");
        if (pause!=null) pause.style.display=readOnly ? DisplayStyle.None : DisplayStyle.Flex;
        if (readOnly) phaseKey.text="回放中";
    }
    void PlaybackFrame()
    {
        UpdateTransition(Time.deltaTime);
        if (transitioning)
        {
            if (board.gameObject.activeSelf) board.Refresh(0,acc);
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape)) { ExitPlayback(); return; }
        if (Input.GetKeyDown(KeyCode.Space)) HoldReplay();
        bool running=!holding && !watching.Done && !watching.Diverged;
        float dt=running ? Time.deltaTime : 0;
        if (running && !board.IsExpanding)
        {
            acc+=Mathf.Min(dt,.15f)*playbackSpeed;
            while(acc>=CanonicalSimulation.DefaultStep && !watching.Done)
            {
                int rows=sim.Rows,cols=sim.Cols;
                if (!watching.Advance()) break;
                acc-=(float)CanonicalSimulation.DefaultStep;
                if (sim.Rows!=rows || sim.Cols!=cols) { acc=0; break; }
            }
            if (watching.Done || watching.Diverged) { acc=0; hudTimer=1; }
        }
        // Complete short spawn and hit animations when the last input comes just
        // before extraction. A manual pause freezes the current stance immediately.
        if (watching.Done || watching.Diverged)
        {
            if (finishPose<.65f || board.IsExpanding) { dt=Time.deltaTime; finishPose+=dt; }
        }
        board.Refresh(dt,acc);
        bool refresh=hudTimer+Time.deltaTime>=.25f || phaseKey.text!="回放中";
        ShowTime(); UpdateHud();
        if (refresh) ApplyReadOnly(true);
    }
}
