using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using RoR2;
using RoR2.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CommandBrowser;

public sealed class BrowserPanel : MonoBehaviour
{
    private static Font sharedFont;
    private static bool loggedFirstOpening;
    private static Font SharedFont => sharedFont ? sharedFont : (sharedFont = Resources.GetBuiltinResource<Font>("Arial.ttf"));
    private sealed class Slot
    {
        internal MPButton Button;
        internal string Text;
        internal Category Categories;
        internal HashSet<string> Effects;
        internal bool ExplicitCategories;
        internal Navigation Navigation;
        internal bool Hidden;
    }

    private readonly List<Slot> slots = new List<Slot>();
    private readonly HashSet<GameObject> tooltipTargets = new HashSet<GameObject>();
    private readonly List<Text> filterLabels = new List<Text>();
    private readonly string[] labels = { "Critical", "Attack Speed", "Healing", "Defense", "Mobility", "On-Hit / Proc", "Damage", "Utility" };
    private RectTransform toolbar;
    private ToolbarDrag toolbarDrag, resizeDrag;
    private GameObject hiddenCancel;
    internal float ToolbarWidth { get; private set; }
    private float widthInCanvasUnits;
    private Vector2 toolbarPosition;
    internal Vector2 ToolbarTop { get; private set; }
    private CompletionInputField search;
    private Text counter, modeText, helpText, filtersText;
    private RectTransform categoryGroup, modeRect, counterRect, helpRect, completionGroup;
    private readonly List<Text> completionLabels = new List<Text>();
    private readonly List<Image> completionRails = new List<Image>();
    private readonly List<CompletionName> completionNames = new List<CompletionName>();
    private List<Completion> completions = new List<Completion>();
    private readonly Vector3[] windowCorners = new Vector3[4];
    private bool buttonsVisible, completionAccepted;
    private int completionIndex, handledFrame = -1, lastCaret = -1;
    private int completionRevision, displayedRevision = -1, displayedIndex = -1;
    private bool displayedShow, displayedButtons;
    private Category selected;
    private bool all, dirty;
    private PickupPickerPanel panel;
    private NetworkUIPromptController prompt;
    private bool displayReady;
    private int lastTickFrame = -10;
    private Transform nativeWindow;
    private Canvas nativeCanvas;
    private RectTransform mainWindow;
    private CanvasGroup[] visibilityGroups = Array.Empty<CanvasGroup>();
    private int measuredTicks, filterApplications;
    private double totalTickMs, maxTickMs;
    private readonly HoverDelayPolicy hoverDelay = new HoverDelayPolicy();
    private TooltipProvider pendingTooltip;
    private EventSystem pendingTooltipEventSystem;
    private int tooltipBuilds, tooltipRetries;
    private double tooltipBuildTotalMs, tooltipBuildMaxMs;
    public bool Ready { get; private set; }
    internal bool CapturesInput => Ready && displayReady && toolbar && toolbar.gameObject.activeInHierarchy
        && InputPolicy.Captures(NativeVisible, lastTickFrame >= Time.frameCount - 1, search.isFocused, PointerPressedOnToolbar());
    internal bool SuppressesRawKeyClose => Ready && isActiveAndEnabled;
    internal void Refresh() => dirty = true;
    internal void DisplayReady() => displayReady = true;

    internal void ReleaseTextFocus()
    {
        ClearPendingTooltip();
        if (toolbarDrag) toolbarDrag.Cancel();
        if (resizeDrag) resizeDrag.Cancel();
        if (search) search.DeactivateInputField();
        InputGuard.Release(Owner);
    }

    internal bool OwnsTooltip(TooltipProvider provider)
        => Ready && isActiveAndEnabled && provider && tooltipTargets.Contains(provider.gameObject);

    internal bool AllowTooltip(TooltipProvider provider, EventSystem eventSystem)
    {
        bool allow = hoverDelay.Allow(provider, Time.realtimeSinceStartup, Plugin.TooltipSettleDelay.Value);
        pendingTooltip = allow ? null : provider;
        pendingTooltipEventSystem = allow ? null : eventSystem;
        return allow;
    }

    internal void FlushTooltip()
    {
        if (!pendingTooltip) return;
        if (!Ready || !NativeVisible || !pendingTooltip.isActiveAndEnabled || !pendingTooltipEventSystem)
        { ClearPendingTooltip(); return; }
        if (!hoverDelay.Allow(pendingTooltip, Time.realtimeSinceStartup, Plugin.TooltipSettleDelay.Value)) return;
        var provider = pendingTooltip;
        var system = pendingTooltipEventSystem;
        pendingTooltip = null;
        pendingTooltipEventSystem = null;
        var selectedObject = system.currentSelectedGameObject;
        bool selectedProvider = selectedObject && selectedObject.transform.IsChildOf(provider.transform);
        var rect = provider.transform as RectTransform;
        Camera camera = nativeCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : nativeCanvas.worldCamera;
        bool underMouse = rect && RectTransformUtility.RectangleContainsScreenPoint(rect, Input.mousePosition, camera);
        if (selectedProvider || underMouse) { tooltipRetries++; TooltipStabilizer.Retry(provider, system); }
    }

    private void ClearPendingTooltip()
    {
        pendingTooltip = null;
        pendingTooltipEventSystem = null;
        hoverDelay.Reset();
    }

    internal void RecordTooltipBuild(double elapsed)
    {
        tooltipBuilds++;
        tooltipBuildTotalMs += elapsed;
        tooltipBuildMaxMs = Math.Max(tooltipBuildMaxMs, elapsed);
    }

    internal static void PrepareUi()
    {
        // Only our detached, inactive controls: never instantiate a native picker,
        // register an input owner, request focus, or change prompt/pause state.
        var root = new GameObject("CommandBrowser UI preparation", typeof(RectTransform));
        root.SetActive(false);
        try
        {
            root.AddComponent<BrowserPanel>().BuildToolbar();
            const string glyphs = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 !?.,:/+-_()[]'\"%×−↑↓↔›·•…ÁÉÍÓÚÀÂÊÔÃÕÇáéíóúàâêôãõç";
            foreach (int size in new[] { 12, 13, 14, 15, 17, 20 }) SharedFont.RequestCharactersInTexture(glyphs, size, FontStyle.Normal);
            SharedFont.RequestCharactersInTexture(glyphs, 14, FontStyle.Bold);
        }
        finally { Destroy(root); }
    }

    private bool NativeVisible
    {
        get
        {
            if (!panel || !panel.gameObject.activeInHierarchy || !nativeWindow || !nativeWindow.gameObject.activeInHierarchy
                || !nativeCanvas || !nativeCanvas.isActiveAndEnabled) return false;
            Vector3 scale = nativeWindow.lossyScale;
            if (Mathf.Abs(scale.x) < 0.001f || Mathf.Abs(scale.y) < 0.001f) return false;
            foreach (var group in visibilityGroups)
                if (group && group.alpha < 0.01f) return false;
            return true;
        }
    }

    private bool PointerPressedOnToolbar()
    {
        if (!Input.GetMouseButton(0)) return false;
        if ((toolbarDrag && toolbarDrag.Active) || (resizeDrag && resizeDrag.Active)) return true;
        Camera camera = nativeCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : nativeCanvas.worldCamera;
        return RectTransformUtility.RectangleContainsScreenPoint(toolbar, Input.mousePosition, camera);
    }
    internal LocalUser Owner
    {
        get
        {
            var master = prompt ? prompt.currentParticipantMaster : null;
            var controller = master ? master.playerCharacterMasterController : null;
            return controller && controller.networkUser ? controller.networkUser.localUser : null;
        }
    }

    internal void Capture(PickupPickerPanel picker, ReadOnlyCollection<MPButton> buttons, PickupPickerController.Option[] options)
    {
        long started = Stopwatch.GetTimestamp();
        ClearPendingTooltip();
        Restore();
        Ready = false;
        slots.Clear();
        tooltipTargets.Clear();
        completionNames.Clear();
        if (options == null || buttons == null || buttons.Count != options.Length)
            throw new InvalidOperationException("Option/button counts differ; refusing to filter.");
        panel = picker;
        mainWindow = picker.transform.Find("MainPanel") as RectTransform;
        nativeWindow = picker.transform.Find("MainPanel/Juice") ?? picker.transform.Find("MainPanel") ?? picker.transform;
        nativeCanvas = nativeWindow.GetComponentInParent<Canvas>();
        visibilityGroups = nativeWindow.GetComponentsInParent<CanvasGroup>(true);
        prompt = picker.pickerController.GetComponent<NetworkUIPromptController>();
        // Without an owner the input gate cannot be scoped safely. Leave vanilla untouched.
        if (Owner == null)
            throw new InvalidOperationException("No local prompt owner; refusing to enable browser without its input gate.");
        for (int i = 0; i < options.Length; i++)
        {
            MPButton button = buttons[i];
            if (!button || !button.transform.IsChildOf(picker.buttonContainer))
                throw new InvalidOperationException("Unexpected button allocator layout.");
            tooltipTargets.Add(button.gameObject);
            PickupDef pickup = PickupCatalog.GetPickupDef(options[i].pickup.pickupIndex);
            Category categories = Category.Utility;
            bool explicitCategories = false;
            string text = "Unknown pickup";
            var effects = new HashSet<string>();
            if (pickup != null)
            {
                categories = Classification.For(pickup, out string name, out string description, out explicitCategories, out string baseName);
                text = Language.GetString(pickup.nameToken) + " " + name + " " + description;
                effects = Effects.For(name, description, baseName);
                categories = Effects.ResolveCategories(categories, effects, explicitCategories);
                completionNames.Add(new CompletionName { Name = Filter.PlainText(Language.GetString(pickup.nameToken)).Trim(), InternalName = name });
            }
            slots.Add(new Slot { Button = button, Text = Filter.Normalize(text), Categories = categories, Effects = effects, ExplicitCategories = explicitCategories, Navigation = button.navigation });
        }
        long metadataDone = Stopwatch.GetTimestamp();
        if (!toolbar) BuildToolbar();
        long uiDone = Stopwatch.GetTimestamp();
        toolbar.gameObject.SetActive(false);
        Ready = true;
        InputGuard.Panels.Add(this);
        Apply(); // Initialize count even before the first per-frame UI update.
        dirty = true; // Reapply after outer hooks finish native setup.
        long finished = Stopwatch.GetTimestamp();
        double ms = 1000.0 / Stopwatch.Frequency;
        if (!loggedFirstOpening || (finished - started) * ms >= 50)
        {
            Plugin.Log.LogInfo($"Browser opening: own_total={(finished - started) * ms:F1}ms; metadata={(metadataDone - started) * ms:F1}ms; ui={(uiDone - metadataDone) * ms:F1}ms; filter={(finished - uiDone) * ms:F1}ms; options={options.Length}; first={!loggedFirstOpening}.");
            loggedFirstOpening = true;
        }
    }

    // Driven by the persistent plugin, not a component inside an animated pickup prefab.
    internal void Tick()
    {
        long started = Stopwatch.GetTimestamp();
        try { TickCore(); }
        finally
        {
            double elapsed = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            if (Ready && Application.isFocused)
            {
                measuredTicks++;
                totalTickMs += elapsed;
                maxTickMs = Math.Max(maxTickMs, elapsed);
            }
        }
    }

    private void TickCore()
    {
        if (!Ready) return;
        if (!panel || !panel.pickerController || Owner == null) { enabled = false; return; }
        lastTickFrame = Time.frameCount;
        if (!Application.isFocused) return;
        // Escape must remain a way out even if the native window is invisible.
        if (displayReady && Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        bool visible = displayReady && NativeVisible;
        if (toolbar.gameObject.activeSelf != visible) toolbar.gameObject.SetActive(visible);
        if (!visible) return;
        if (!hiddenCancel)
        {
            var cancel = panel.transform.Find("MainPanel/Juice/CancelButton");
            if (cancel && cancel.GetComponent<MPButton>() && cancel.gameObject.activeSelf)
            {
                hiddenCancel = cancel.gameObject;
                hiddenCancel.SetActive(false);
            }
        }
        if (buttonsVisible != Plugin.ShowCategoryButtons.Value) { SetLayoutMode(Plugin.ShowCategoryButtons.Value); dirty = true; }
        if (lastCaret != search.caretPosition) { lastCaret = search.caretPosition; dirty = true; }
        if (dirty)
        {
            try { Apply(); dirty = false; }
            catch (Exception error)
            {
                Plugin.Log.LogError($"Filtering failed; original menu restored. {error}");
                enabled = false;
            }
        }
        UpdateCompletions();
        PositionToolbar();
    }

    private void Close()
    {
        var cancel = panel ? panel.transform.Find("MainPanel/Juice/CancelButton") : null;
        var button = cancel ? cancel.GetComponent<MPButton>() : null;
        // Invoke only the native Cancel button, never any item-selection callback.
        if (button)
        {
            enabled = false;
            button.onClick.Invoke();
        }
        else
        {
            Plugin.Log.LogWarning("Native Cancel unavailable; disabling browser and restoring input.");
            enabled = false;
        }
    }

    private void Apply()
    {
        filterApplications++;
        SearchQuery query = SearchQuery.Parse(search.text);
        int visible = 0, available = 0;
        bool filtering = !query.IsEmpty || selected != Category.None;
        foreach (Slot slot in slots)
        {
            if (!slot.Button) throw new InvalidOperationException("A menu button was replaced without SetPickupOptions.");
            bool show = query.Matches(slot.Text, slot.Categories, slot.Effects, slot.ExplicitCategories)
                && Filter.Matches(slot.Text, Array.Empty<string>(), slot.Categories, selected, all);
            if (show)
            {
                visible++;
                if (slot.Button.interactable) available++;
            }
            if (!show && !slot.Hidden && slot.Button.gameObject.activeSelf)
            {
                var system = EventSystem.current;
                if (system && system.currentSelectedGameObject && system.currentSelectedGameObject.transform.IsChildOf(slot.Button.transform))
                    system.SetSelectedGameObject(null);
                slot.Hidden = true;
                slot.Button.gameObject.SetActive(false);
            }
            else if (show && slot.Hidden)
            {
                slot.Button.gameObject.SetActive(true);
                slot.Hidden = false;
            }
            // Automatic navigation skips inactive/unavailable buttons after the grid compacts.
            Navigation navigation = slot.Navigation;
            if (filtering) navigation.mode = Navigation.Mode.Automatic;
            slot.Button.navigation = navigation;
        }
        counter.text = query.Error ?? (visible == 0 ? $"No matches  ·  0 / {slots.Count}" : $"{visible} / {slots.Count}  ·  {available} available");
        counter.color = query.Error == null ? BrowserStyle.Muted : BrowserStyle.Accent;
        for (int i = 0; i < filterLabels.Count; i++)
        {
            bool active = (selected & (Category)(1 << i)) != 0;
            filterLabels[i].color = active ? BrowserStyle.Accent : Color.white;
            filterLabels[i].transform.parent.GetComponent<Image>().color = active ? BrowserStyle.Selected : BrowserStyle.Control;
        }
        modeText.text = all ? "Match ALL" : "Match ANY";
        if (!completionAccepted) { completions = CompletionEngine.Suggest(search.text, search.caretPosition, completionNames); completionRevision++; }
        completionIndex = Mathf.Clamp(completionIndex, 0, Mathf.Max(0, completions.Count - 1));
        if (panel.buttonContainer) LayoutRebuilder.MarkLayoutForRebuild(panel.buttonContainer);
    }

    internal void Restore()
    {
        foreach (Slot slot in slots)
        {
            if (!slot.Button) continue;
            if (slot.Hidden) { slot.Button.gameObject.SetActive(true); slot.Hidden = false; }
            slot.Button.navigation = slot.Navigation;
        }
    }

    private void OnDisable()
    {
        if (hiddenCancel) hiddenCancel.SetActive(true);
        hiddenCancel = null;
        ClearPendingTooltip();
        if (Ready) InputGuard.Release(Owner);
        Ready = false;
        displayReady = false;
        InputGuard.Panels.Remove(this);
        Restore();
        if (toolbar) toolbar.gameObject.SetActive(false);
        if (measuredTicks > 0)
        {
            Plugin.Log.LogInfo($"Browser frame summary: ticks={measuredTicks}; mean={totalTickMs / measuredTicks:F3}ms; max={maxTickMs:F3}ms; filter_passes={filterApplications}. Browser work only; tooltip/rendering costs excluded.");
            measuredTicks = filterApplications = 0;
            totalTickMs = maxTickMs = 0;
        }
        if (tooltipBuilds > 0 || tooltipRetries > 0)
        {
            Plugin.Log.LogInfo($"Command tooltip summary: binds={tooltipBuilds}; bind_total={tooltipBuildTotalMs:F2}ms; bind_max={tooltipBuildMaxMs:F2}ms; retries={tooltipRetries}; delay={Plugin.TooltipSettleDelay.Value:F3}s. Provider binding body only; root creation/later layout/rendering excluded.");
            tooltipBuilds = tooltipRetries = 0;
            tooltipBuildTotalMs = tooltipBuildMaxMs = 0;
        }
    }

    private void OnDestroy()
    {
        OnDisable();
        if (toolbar) Destroy(toolbar.gameObject);
    }

    private void BuildToolbar()
    {
        toolbar = Rect("CommandBrowserToolbar", transform, 0.5f, 0.5f, 0.5f, 0.5f);
        toolbar.pivot = new Vector2(0.5f, 1f);
        toolbar.gameObject.AddComponent<Image>().color = BrowserStyle.Surface;
        BrowserStyle.Outline(toolbar.gameObject);
        var accent = TopRect("Accent", toolbar, 0, 1, 0, 2).gameObject.AddComponent<Image>();
        accent.color = BrowserStyle.Accent;
        accent.raycastTarget = false;
        ToolbarLockIcon lockIcon = null;
        var lockRect = TopButton("ToolbarLock", toolbar, 0.02f, 0.07f, 10, 46, "", () =>
        {
            Plugin.ToolbarLocked.Value = !Plugin.ToolbarLocked.Value;
            lockIcon.Refresh();
            resizeDrag.gameObject.SetActive(!Plugin.ToolbarLocked.Value);
        }, out _);
        toolbarDrag = lockRect.gameObject.AddComponent<ToolbarDrag>();
        lockIcon = Rect("LockIcon", lockRect, 0, 0, 1, 1).gameObject.AddComponent<ToolbarLockIcon>();
        lockIcon.Refresh();
        toolbarDrag.Panel = this;
        var searchRect = TopRect("Search", toolbar, 0.08f, 0.68f, 10, 46);
        searchRect.gameObject.AddComponent<Image>().color = BrowserStyle.Control;
        search = searchRect.gameObject.AddComponent<CompletionInputField>();
        search.targetGraphic = searchRect.GetComponent<Image>();
        search.textComponent = Text("SearchText", searchRect, "", 17);
        search.textComponent.alignment = TextAnchor.MiddleLeft;
        search.customCaretColor = true;
        search.caretColor = BrowserStyle.Accent;
        search.selectionColor = new Color(0.46f, 0.71f, 0.67f, 0.4f);
        var placeholder = Text("Placeholder", searchRect, "Search items or effects…", 15);
        placeholder.color = BrowserStyle.Muted;
        placeholder.alignment = TextAnchor.MiddleLeft;
        search.placeholder = placeholder;
        search.characterLimit = 240;
        search.lineType = InputField.LineType.SingleLine;
        search.HandleKey = HandleCompletionKey;
        search.onValueChanged.AddListener(_ => { dirty = true; completionAccepted = false; completionIndex = 0; });
        search.onEndEdit.AddListener(_ => InputGuard.Release(Owner));
        TopButton("ToggleFilters", toolbar, 0.70f, 0.825f, 10, 46, "Filters +", () =>
        {
            Plugin.ShowCategoryButtons.Value = !buttonsVisible;
            SetLayoutMode(Plugin.ShowCategoryButtons.Value);
            dirty = true;
        }, out filtersText);
        TopButton("Reset", toolbar, 0.84f, 0.92f, 10, 46, "Reset", () =>
        {
            search.text = ""; selected = Category.None; all = false;
            completionAccepted = true; completions.Clear(); dirty = true;
            completionRevision++;
        }, out _);
        var grip = TopRect("ResizeGrip", toolbar, 0.935f, 0.98f, 10, 46);
        grip.gameObject.AddComponent<Image>().color = BrowserStyle.Control;
        resizeDrag = grip.gameObject.AddComponent<ToolbarDrag>();
        resizeDrag.Panel = this;
        resizeDrag.Resize = true;
        grip.gameObject.SetActive(!Plugin.ToolbarLocked.Value);
        Text("GripIcon", grip, "↔", 20);
        categoryGroup = TopRect("Categories", toolbar, 0.02f, 0.98f, 56, 124);
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            float x = (i % 4) * 0.25f;
            float y = i < 4 ? 0.53f : 0;
            Button("Filter" + i, categoryGroup, x, y, x + 0.242f, y + 0.47f, labels[i], () =>
            { selected ^= (Category)(1 << index); dirty = true; }, out Text label);
            filterLabels.Add(label);
        }
        modeRect = TopButton("Mode", toolbar, 0.02f, 0.22f, 132, 156, "Match ANY", () => { all = !all; dirty = true; }, out modeText);
        counterRect = TopRect("Counter", toolbar, 0.02f, 0.61f, 54, 78);
        counter = Text("CountText", counterRect, "", 13);
        counter.alignment = TextAnchor.MiddleLeft;
        helpRect = TopRect("Help", toolbar, 0.63f, 0.98f, 54, 78);
        helpText = Text("HelpText", helpRect, "Esc to close · has:bleed", 12);
        helpText.alignment = TextAnchor.MiddleRight;
        helpText.color = BrowserStyle.Muted;
        completionGroup = TopRect("Completions", toolbar, 0.02f, 0.98f, 54, 244);
        for (int i = 0; i < 5; i++)
        {
            int index = i;
            TopButton("Suggestion" + i, completionGroup, 0, 1, i * 38, i * 38 + 34, "", () => Complete(index), out Text label);
            label.alignment = TextAnchor.MiddleLeft;
            var rail = Rect("SelectionRail", label.transform.parent, 0, 0.06f, 0.006f, 0.94f).gameObject.AddComponent<Image>();
            rail.color = BrowserStyle.Accent;
            rail.raycastTarget = false;
            completionRails.Add(rail);
            completionLabels.Add(label);
        }
        SetLayoutMode(Plugin.ShowCategoryButtons.Value);
    }

    private void SetLayoutMode(bool expanded)
    {
        buttonsVisible = expanded;
        if (!expanded) { selected = Category.None; all = false; }
        filtersText.text = expanded ? "Filters −" : "Filters +";
        filtersText.color = expanded ? BrowserStyle.Accent : Color.white;
    }

    private bool HandleCompletionKey(KeyCode key)
    {
        if (key == KeyCode.UpArrow || key == KeyCode.DownArrow)
        {
            if (completions.Count == 0 || completionAccepted) return false;
            completionIndex = (completionIndex + (key == KeyCode.DownArrow ? 1 : completions.Count - 1)) % completions.Count;
            return true;
        }
        if (handledFrame == Time.frameCount) return true;
        handledFrame = Time.frameCount;
        if (completions.Count > 0 && !completionAccepted) Complete(completionIndex);
        return true;
    }

    private void Complete(int index)
    {
        if (index < 0 || index >= completions.Count) return;
        Completion completion = completions[index];
        search.text = CompletionEngine.Apply(search.text, completion);
        completionAccepted = true;
        completions.Clear();
        completionRevision++;
        search.Select();
        search.ActivateInputField();
        search.caretPosition = completion.Start + completion.Replacement.Length;
        dirty = true;
    }

    private bool ShowCompletions => !completionAccepted && completions.Count > 0 && (search.isFocused || PointerPressedOnToolbar());

    private void UpdateCompletions()
    {
        bool show = ShowCompletions;
        if (displayedRevision == completionRevision && displayedIndex == completionIndex && displayedShow == show && displayedButtons == buttonsVisible) return;
        displayedRevision = completionRevision; displayedIndex = completionIndex; displayedShow = show; displayedButtons = buttonsVisible;
        completionGroup.gameObject.SetActive(show);
        categoryGroup.gameObject.SetActive(buttonsVisible && !show);
        modeRect.gameObject.SetActive(buttonsVisible && !show);
        for (int i = 0; i < completionLabels.Count; i++)
        {
            completionLabels[i].transform.parent.gameObject.SetActive(show && i < completions.Count);
            completionRails[i].gameObject.SetActive(i == completionIndex);
            if (i < completions.Count)
            {
                completionLabels[i].text = completions[i].Label;
                completionLabels[i].fontStyle = i == completionIndex ? FontStyle.Bold : FontStyle.Normal;
                completionLabels[i].color = i == completionIndex ? BrowserStyle.Accent : Color.white;
                completionLabels[i].transform.parent.GetComponent<Image>().color = i == completionIndex
                    ? BrowserStyle.Selected : BrowserStyle.Control;
            }
        }
        float footer = show ? 54 + completions.Count * 38 : buttonsVisible ? 132 : 54;
        PlaceTop(counterRect, buttonsVisible && !show ? 0.25f : 0.02f, 0.62f, footer, footer + 24);
        PlaceTop(helpRect, 0.64f, 0.98f, footer, footer + 24);
        helpText.text = show ? "↑↓ · Enter to complete" : "Esc to close · has:bleed";
    }

    private void PositionToolbar()
    {
        var parent = toolbar.parent as RectTransform;
        var window = mainWindow;
        if (!parent || !window || !nativeCanvas) return;
        Camera camera = nativeCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : nativeCanvas.worldCamera;
        Rect viewport = nativeCanvas.rootCanvas.pixelRect;
        if (viewport.width < 1 || viewport.height < 1) viewport = new Rect(0, 0, Screen.width, Screen.height);
        window.GetWorldCorners(windowCorners);
        Vector2 left = RectTransformUtility.WorldToScreenPoint(camera, windowCorners[0]);
        Vector2 right = RectTransformUtility.WorldToScreenPoint(camera, windowCorners[2]);
        float scale = Mathf.Max(0.1f, nativeCanvas.rootCanvas.scaleFactor);
        float availableWidth = Mathf.Max(1, viewport.width - 24);
        float preferredWidth = Plugin.ToolbarWidth.Value > 0
            ? Plugin.ToolbarWidth.Value * scale
            : Mathf.Clamp(Mathf.Abs(right.x - left.x), 480 * scale, 820 * scale);
        if (resizeDrag.Active) preferredWidth = resizeDrag.StartWidth + 2 * (resizeDrag.Pointer.x - resizeDrag.StartX);
        float width = Mathf.Clamp(preferredWidth, Mathf.Min(440 * scale, availableWidth), Mathf.Min(1200 * scale, availableWidth));
        ToolbarWidth = width;
        widthInCanvasUnits = width / scale;
        float height = (ShowCompletions ? 90 + completions.Count * 38 : buttonsVisible ? 166 : 90) * scale;
        height = Mathf.Min(height, viewport.height - 24);
        float center = Mathf.Clamp((left.x + right.x) / 2, viewport.xMin + 12 + width / 2, viewport.xMax - 12 - width / 2);
        Vector2 top = new Vector2(center, viewport.yMax - 12);
        if (toolbarDrag.Active) top = toolbarDrag.Pointer + toolbarDrag.Offset;
        else if (Plugin.ToolbarX.Value >= 0)
            top = UnityEngine.Rect.NormalizedToPoint(viewport, new Vector2(Plugin.ToolbarX.Value, Plugin.ToolbarY.Value));
        top.x = Mathf.Clamp(top.x, viewport.xMin + 12 + width / 2, viewport.xMax - 12 - width / 2);
        top.y = Mathf.Clamp(top.y, viewport.yMin + 12 + height, viewport.yMax - 12);
        ToolbarTop = top;
        toolbarPosition = UnityEngine.Rect.PointToNormalized(viewport, top);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, top, camera, out Vector2 localTop)
            || !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, top + new Vector2(width, -height), camera, out Vector2 localSize)) return;
        Vector3 position = new Vector3(localTop.x, localTop.y, 0);
        Vector2 size = new Vector2(Mathf.Abs(localSize.x - localTop.x), Mathf.Abs(localSize.y - localTop.y));
        // Hovering native items must not cause redundant canvas/layout invalidations.
        if (toolbar.localPosition != position) toolbar.localPosition = position;
        if (toolbar.sizeDelta != size) toolbar.sizeDelta = size;
    }

    internal void SaveToolbarWidth()
    {
        PositionToolbar();
        Plugin.ToolbarWidth.Value = widthInCanvasUnits;
    }

    internal void SaveToolbarPosition()
    {
        PositionToolbar();
        Plugin.ToolbarX.Value = toolbarPosition.x;
        Plugin.ToolbarY.Value = toolbarPosition.y;
    }

    private static void PlaceTop(RectTransform rect, float x0, float x1, float top, float bottom)
    {
        rect.anchorMin = new Vector2(x0, 1);
        rect.anchorMax = new Vector2(x1, 1);
        rect.offsetMin = new Vector2(0, -bottom);
        rect.offsetMax = new Vector2(0, -top);
    }

    private static RectTransform TopRect(string name, Transform parent, float x0, float x1, float top, float bottom)
    {
        var rect = Rect(name, parent, x0, 1, x1, 1);
        PlaceTop(rect, x0, x1, top, bottom);
        return rect;
    }

    private static RectTransform TopButton(string name, Transform parent, float x0, float x1, float top, float bottom, string value,
        UnityEngine.Events.UnityAction action, out Text label)
    {
        var rect = TopRect(name, parent, x0, x1, top, bottom);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = BrowserStyle.Control;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        BrowserStyle.Configure(button);
        BrowserStyle.Outline(rect.gameObject);
        button.onClick.AddListener(action);
        label = Text("Label", rect, value, 14);
        return rect;
    }
    private static RectTransform Rect(string name, Transform parent, float x0, float y0, float x1, float y1)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        // RoR2's UI camera may cull Default-layer objects, including nested canvases.
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(x0, y0);
        rect.anchorMax = new Vector2(x1, y1);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static Text Text(string name, Transform parent, string value, int size)
    {
        var rect = Rect(name, parent, 0.025f, 0, 0.975f, 1);
        var text = rect.gameObject.AddComponent<Text>();
        text.font = SharedFont;
        text.fontSize = size;
        text.text = value;
        text.supportRichText = false;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    private static void Button(string name, Transform parent, float x0, float y0, float x1, float y1, string value, UnityEngine.Events.UnityAction action)
        => Button(name, parent, x0, y0, x1, y1, value, action, out _);

    private static void Button(string name, Transform parent, float x0, float y0, float x1, float y1, string value, UnityEngine.Events.UnityAction action, out Text label)
    {
        var rect = Rect(name, parent, x0, y0, x1, y1);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = BrowserStyle.Control;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        BrowserStyle.Configure(button);
        BrowserStyle.Outline(rect.gameObject);
        button.onClick.AddListener(action);
        label = Text("Label", rect, value, 15);
    }
}
