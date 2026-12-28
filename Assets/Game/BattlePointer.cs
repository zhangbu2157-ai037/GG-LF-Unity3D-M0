using System.Collections.Generic;
using GeneGearSim.Canonical;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class GameBootstrap
{
    readonly List<int> squad = new List<int>();
    VisualElement marquee;
    Vector2 mouseStart;
    bool mousePending, dragging, collectedOnPress;
    float inspectorUntil;
    bool panActive, pinching;
    Vector2 panOrigin;

    // Keep scrolling in the deck, inspector and HUD. Only the board owns a camera gesture.
    bool NavigateBoard()
    {
        if (!Application.isFocused)
        {
            panActive=pinching=false;
            return false;
        }
        int fingers=Input.touchCount;
        bool consume=false;
        if (fingers>0)
        {
            panActive=false;
            if (fingers==2)
            {
                var first=Input.GetTouch(0);
                var second=Input.GetTouch(1);
                if (first.phase==TouchPhase.Began || second.phase==TouchPhase.Began)
                    pinching=BoardPoint(first.position) && BoardPoint(second.position);
                if (pinching)
                {
                    MoveFingers(first.position-first.deltaPosition,second.position-second.deltaPosition,
                        first.position,second.position);
                }
            }
            // The last finger lifted after a pinch must never place a card.
            consume=pinching;
        }
        else
        {
            pinching=false;
            var pointer=(Vector2)Input.mousePosition;
            if (Input.GetKeyDown(KeyCode.Home) && !mousePending) board.FitView();
            if (!Input.GetMouseButton(2)) panActive=false;
            if (!mousePending && !Input.GetMouseButton(0))
            {
                float wheel=Input.mouseScrollDelta.y;
                if (ZoomBoard(pointer,wheel))
                {
                    consume=true;
                }
                if (Input.GetMouseButtonDown(2) && BoardPoint(pointer))
                {
                    panActive=true;
                    panOrigin=pointer;
                }
                if (panActive)
                {
                    board.DragView(panOrigin,pointer);
                    panOrigin=pointer;
                    consume=true;
                }
            }
        }
        bool hold=!consume && (mousePending || Input.GetMouseButton(0) || fingers>0);
        board.UpdateView(Time.unscaledDeltaTime,hold);
        if (!consume && (hold || !board.MovingCamera)) return false;
        finger=-1;
        tapPending=false;
        mouseFrame=-2;
        CancelDrag();
        return true;
    }

    bool ZoomBoard(Vector2 screen,float wheel)
    {
        if (wheel==0 || !BoardPoint(screen)) return false;
        board.ZoomAt(screen,wheel);
        return true;
    }

    void MoveFingers(Vector2 oldA,Vector2 oldB,Vector2 a,Vector2 b)
    {
        float factor=9f/Mathf.Max(1,Screen.height);
        float spread=Vector2.Distance(a,b)-Vector2.Distance(oldA,oldB);
        board.ZoomAt((oldA+oldB)*.5f,spread*factor);
        board.DragView((oldA+oldB)*.5f,(a+b)*.5f);
    }

    void BuildMarquee(VisualElement root)
    {
        marquee = new VisualElement { name = "SquadBox", pickingMode = PickingMode.Ignore };
        marquee.style.position = Position.Absolute;
        marquee.style.backgroundColor = new Color(.13f,.92f,.88f,.14f);
        var border = new Color(.32f,1,.95f);
        marquee.style.borderBottomColor = marquee.style.borderTopColor = border;
        marquee.style.borderLeftColor = marquee.style.borderRightColor = border;
        marquee.style.borderBottomWidth = marquee.style.borderTopWidth = 2;
        marquee.style.borderLeftWidth = marquee.style.borderRightWidth = 2;
        marquee.style.display = DisplayStyle.None;
        root.Add(marquee);
    }

    void CancelDrag()
    {
        mousePending = dragging = collectedOnPress = false;
        if (marquee != null) marquee.style.display = DisplayStyle.None;
    }

    static Rect DragBounds(Vector2 a, Vector2 b) => Rect.MinMaxRect(
        Mathf.Min(a.x,b.x), Mathf.Min(a.y,b.y), Mathf.Max(a.x,b.x), Mathf.Max(a.y,b.y));

    void ShowMarquee(Vector2 point)
    {
        var bounds = DragBounds(mouseStart,point);
        Vector2 Panel(float x,float y) => RuntimePanelUtils.ScreenToPanel(marquee.panel,new Vector2(x,Screen.height-y));
        var start = Panel(bounds.xMin,bounds.yMax);
        var end = Panel(bounds.xMax,bounds.yMin);
        marquee.style.left = start.x;
        marquee.style.top = start.y;
        marquee.style.width = end.x-start.x;
        marquee.style.height = end.y-start.y;
        marquee.style.display = DisplayStyle.Flex;
    }

    void BattleMouse(Vector2 point, bool pressed, bool held = false, bool released = false)
    {
        bool inside = BoardPoint(point);
        bool picked = false;
        if (inside)
        {
            Vector2 from = mouseFrame == Time.frameCount-1 ? previousPoint : point;
            mouseFrame = Time.frameCount;
            previousPoint = point;
            picked = CollectAlong(from,point,false);
            HoverTile(point);
        }
        if (pressed && inside)
        {
            mouseStart = point;
            mousePending = true;
            collectedOnPress = picked;
        }
        if (mousePending)
        {
            collectedOnPress |= picked;
            float threshold = Mathf.Max(6,Screen.height*.008f);
            if (!dragging && (point-mouseStart).sqrMagnitude >= threshold*threshold)
            {
                dragging = true;
                HideInspector();
                squad.Clear();
            }
            if (dragging) ShowMarquee(point);
            if (released)
            {
                if (dragging)
                {
                    board.SelectSquad(DragBounds(mouseStart,point),squad);
                    tool = CampaignRun.Action.Deploy;
                    movingId = 0;
                    status.text = squad.Count > 0 ? $"已框选 {squad.Count} 个友军，左键指定一次移动目标，右键取消" :
                        "框内没有可移动的友军";
                    ApplyCardStyles();
                }
                else if (inside && !collectedOnPress) BoardClick(point);
                CancelDrag();
            }
            else if (!held && !pressed) CancelDrag();
            return;
        }
        if (pinned) return;
        if (inside && InspectAt(point))
            inspectorUntil = Time.unscaledTime + .35f;
        else if (HasSelection && Time.unscaledTime >= inspectorUntil)
        {
            // Leave a short bridge to reach the scrollable inspector from a hovered model.
            var panelPoint = RuntimePanelUtils.ScreenToPanel(inspector.panel,new Vector2(point.x,Screen.height-point.y));
            if (!inspector.worldBound.Contains(panelPoint)) HideInspector();
        }
    }
}
