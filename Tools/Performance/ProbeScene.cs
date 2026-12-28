// Only in isolated performance players. Follow the real visibility and camera
// code without counting the main-menu animation in the frame measurements.
using System;
using UnityEngine.UIElements;

public sealed partial class GameBootstrap
{
    void EnterBenchmarkScene()
    {
        enabled=false;
        screen=UiScreen.Battle;
        board.BattleCameraPose(out var pos,out var rot);
        BeginTransition(pos,rot);
        for(int frame=0;transitioning && frame<300;frame++) UpdateTransition(1f/30f);
        if (transitioning || !board.gameObject.activeInHierarchy || factionWall.gameObject.activeSelf ||
            titleLockup.style.display!=DisplayStyle.None || transitionVeil.style.display!=DisplayStyle.None ||
            selectHint.style.opacity.value!=0 || selectHint.pickingMode!=PickingMode.Ignore ||
            profileButton.style.display!=DisplayStyle.None ||
            labButton.style.display!=DisplayStyle.None || deskEntry.style.display!=DisplayStyle.None)
            throw new InvalidOperationException("Incomplete battle transition before measuring");
        UnityEngine.Debug.Log($"BENCHMARK version={UnityEngine.Application.version} title=hidden");
    }
}
