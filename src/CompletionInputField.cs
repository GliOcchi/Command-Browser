using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CommandBrowser;

public sealed class CompletionInputField : InputField
{
    internal Func<KeyCode, bool> HandleKey;
    private static readonly KeyCode[] CompletionKeys = { KeyCode.Return, KeyCode.KeypadEnter, KeyCode.DownArrow, KeyCode.UpArrow };

    public override void OnUpdateSelected(BaseEventData eventData)
    {
        if (isFocused && HandleKey != null)
            foreach (var key in CompletionKeys)
                if (Input.GetKeyDown(key) && HandleKey(key)) { eventData.Use(); return; }
        base.OnUpdateSelected(eventData);
    }

    public override void OnSubmit(BaseEventData eventData)
    {
        // UI submit is completion only. Never forward Return to native item buttons.
        if (isFocused) { HandleKey?.Invoke(KeyCode.Return); eventData.Use(); return; }
        base.OnSubmit(eventData);
    }
}
