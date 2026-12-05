using UnityEngine;
using UnityEngine.UI;

namespace CommandBrowser;

internal static class BrowserStyle
{
    internal static readonly Color Surface = new Color(0.065f, 0.075f, 0.075f, 0.94f);
    internal static readonly Color Control = new Color(0.15f, 0.17f, 0.17f);
    internal static readonly Color Accent = new Color(0.79f, 0.91f, 0.88f);
    internal static readonly Color Selected = new Color(0.24f, 0.35f, 0.33f);
    internal static readonly Color Muted = new Color(0.67f, 0.70f, 0.75f);

    internal static void Outline(GameObject target)
    {
        var outline = target.AddComponent<UnityEngine.UI.Outline>();
        outline.effectColor = new Color(0.78f, 0.86f, 0.85f, 0.48f);
        outline.effectDistance = new Vector2(1, -1);
    }

    internal static void Configure(Button button)
    {
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.4f, 1.4f, 1.4f);
        colors.selectedColor = new Color(1.25f, 1.25f, 1.25f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }
}
