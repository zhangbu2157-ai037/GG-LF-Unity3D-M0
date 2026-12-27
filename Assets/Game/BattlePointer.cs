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
