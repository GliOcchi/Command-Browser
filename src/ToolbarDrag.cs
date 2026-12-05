using UnityEngine;
using UnityEngine.EventSystems;

namespace CommandBrowser;

internal sealed class ToolbarDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    internal BrowserPanel Panel;
    internal bool Resize;
    internal float StartWidth, StartX;
    internal bool Active { get; private set; }
    internal Vector2 Offset;
    internal Vector2 Pointer;

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (Plugin.ToolbarLocked.Value || eventData.button != PointerEventData.InputButton.Left) return;
        eventData.eligibleForClick = false;
        Active = true;
        Offset = Panel.ToolbarTop - eventData.pressPosition;
        StartWidth = Panel.ToolbarWidth;
        StartX = eventData.pressPosition.x;
        Pointer = eventData.position;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (Active) Pointer = eventData.position;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!Active) return;
        Pointer = eventData.position;
        if (Resize) Panel.SaveToolbarWidth();
        else Panel.SaveToolbarPosition();
        Active = false;
    }

    internal void Cancel() => Active = false;
    private void OnDisable() => Cancel();
}
