using UnityEngine;
using UnityEngine.UI;

namespace CommandBrowser;

internal sealed class ToolbarLockIcon : MonoBehaviour
{
    private readonly Image[] bars = new Image[4];

    internal void Refresh()
    {
        bool locked = Plugin.ToolbarLocked.Value;
        Color tint = locked ? Color.white : BrowserStyle.Accent;
        float right = locked ? 5 : 9;
        SetBar(0, -7, -7, 7, 2, tint);
        SetBar(1, right - 10, 7, right, 9, tint);
        SetBar(2, right - 10, 2, right - 8, 7, tint);
        SetBar(3, right - 2, locked ? 2 : 4, right, 7, tint);
    }

    private void SetBar(int index, float left, float bottom, float right, float top, Color tint)
    {
        if (!bars[index])
        {
            var bar = new GameObject("Lock detail", typeof(RectTransform));
            bar.transform.SetParent(transform, false);
            bars[index] = bar.AddComponent<Image>();
            bars[index].raycastTarget = false;
            bars[index].rectTransform.anchorMin = bars[index].rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        }
        bars[index].rectTransform.anchoredPosition = new Vector2((left + right) / 2, (bottom + top) / 2);
        bars[index].rectTransform.sizeDelta = new Vector2(right - left, top - bottom);
        bars[index].color = tint;
    }
}
