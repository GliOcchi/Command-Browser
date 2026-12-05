using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Configuration;
using HarmonyLib;
using RoR2;
using RoR2.UI;
using UnityEngine;

namespace CommandBrowser;

[BepInPlugin(Id, "Command Browser", "0.2.6")]
[BepInDependency(SevenUiCommandLayout.Guid, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("droppod.lookingglass", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.Gorakh.ItemQualities", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Id = "local.commandbrowser";
    internal static ManualLogSource Log;
    internal static ConfigEntry<bool> ShowCategoryButtons;
    internal static ConfigEntry<float> TooltipSettleDelay;
    internal static ConfigEntry<bool> ToolbarLocked;
    internal static ConfigEntry<float> ToolbarX, ToolbarY, ToolbarWidth;
    private Harmony harmony;
    private readonly List<BrowserPanel> tickPanels = new List<BrowserPanel>();
    private static readonly MenuCloseGuard CloseGuard = new MenuCloseGuard();
    private static readonly System.Reflection.FieldInfo PanelOptions = AccessTools.Field(typeof(PickupPickerPanel), "pickupOptions");
    private static readonly System.Reflection.FieldInfo PanelButtons = AccessTools.Field(typeof(PickupPickerPanel), "buttonAllocator");

    private void Awake()
    {
        Log = Logger;
        if (!Config.Bind("General", "Enabled", true, "Restart the game after changing this setting.").Value) return;
        ShowCategoryButtons = Config.Bind("Interface", "ShowCategoryButtons", false, "Show category buttons below search. Also toggled by the Filters button in the menu.");
        ToolbarLocked = Config.Bind("Interface", "ToolbarLocked", true, "Lock the Command Browser toolbar in place.");
        ToolbarX = Config.Bind("Interface", "ToolbarX", -1f,
            new ConfigDescription("Saved horizontal toolbar position. Set to -1 to restore automatic placement.", new AcceptableValueRange<float>(-1f, 1f)));
        ToolbarY = Config.Bind("Interface", "ToolbarY", 1f,
            new ConfigDescription("Saved vertical toolbar position.", new AcceptableValueRange<float>(0f, 1f)));
        ToolbarWidth = Config.Bind("Interface", "ToolbarWidth", 0f,
            new ConfigDescription("Saved toolbar width in UI units. Set to 0 for automatic sizing.", new AcceptableValueRange<float>(0f, 1200f)));
        TooltipSettleDelay = Config.Bind("Interface", "TooltipSettleDelaySeconds", 0.08f,
            new ConfigDescription("Wait briefly on a Command item before creating its native tooltip. Reduces churn when crossing icons. Set 0 for instant native behavior.", new AcceptableValueRange<float>(0, 0.3f)));
        try
        {
            Classification.Initialize();
            QualityMetadata.Initialize();
            string effectsFile = System.IO.Path.Combine(Paths.ConfigPath, "CommandBrowser.effects.tsv");
            if (System.IO.File.Exists(effectsFile))
                foreach (string raw in System.IO.File.ReadLines(effectsFile))
                {
                    if (string.IsNullOrWhiteSpace(raw) || raw.TrimStart().StartsWith("#")) continue;
                    var pair = raw.Split('\t');
                    if (pair.Length == 2 && !string.IsNullOrWhiteSpace(pair[0])) Effects.Register(pair[0].Trim(), pair[1].Split(','));
                    else Log.LogWarning("Ignored malformed CommandBrowser.effects.tsv line.");
                }
            InputGuard.Initialize();
            harmony = new Harmony(Id);
            harmony.Patch(AccessTools.Method(typeof(PickupPickerPanel), "SetPickupOptions"),
                prefix: new HarmonyMethod(typeof(Plugin), nameof(BeforeOptions)),
                postfix: new HarmonyMethod(typeof(Plugin), nameof(AfterOptions)));
            harmony.Patch(AccessTools.Method(typeof(PickupPickerPanel), "RemovePickupButtonAvailability"),
                postfix: new HarmonyMethod(typeof(Plugin), nameof(AfterAvailability)));
            harmony.Patch(AccessTools.Method(typeof(PickupPickerController), "OnDisplayBegin"),
                prefix: new HarmonyMethod(typeof(Plugin), nameof(BeforeDisplay)),
                postfix: new HarmonyMethod(typeof(Plugin), nameof(AfterDisplay)));
            harmony.Patch(AccessTools.Method(typeof(PlayerCharacterMasterController), "CanSendBodyInput"),
                postfix: new HarmonyMethod(typeof(InputGuard), nameof(InputGuard.CanSend)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(PlayerCharacterMasterController), "PollInputToButtonBuffers"),
                postfix: new HarmonyMethod(typeof(InputGuard), nameof(InputGuard.Buffers)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(PlayerCharacterMasterController), "FixedUpdate"),
                postfix: new HarmonyMethod(typeof(InputGuard), nameof(InputGuard.Clear)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(PlayerCharacterMasterController), "Update"),
                postfix: new HarmonyMethod(typeof(InputGuard), nameof(InputGuard.Clear)) { priority = Priority.Last });
            // Optional integration: only this per-panel closer, never the user's global config.
            Type closer = BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("droppod.lookingglass", out var lookingGlass)
                ? lookingGlass.Instance.GetType().Assembly.GetType("LookingGlass.EscapeToCloseMenu.ClosePickupPicker") : null;
            if (closer != null)
                harmony.Patch(AccessTools.Method(closer, "Update"), prefix: new HarmonyMethod(typeof(Plugin), nameof(BeforeCloser)));
            TooltipStabilizer.Initialize(harmony);
            SevenUiCommandLayout.Initialize(harmony);
            RoR2Application.onLoad += PrepareBrowser;
            Logger.LogInfo("Command Browser 0.2.6 loaded. Resizable search toolbar.");
        }
        catch (Exception error)
        {
            harmony?.UnpatchSelf();
            Logger.LogError($"Command Browser disabled: could not install required safety hooks. {error}");
        }
    }

    private void PrepareBrowser()
    {
        RoR2Application.onLoad -= PrepareBrowser;
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            // Prime text normalization/query/completion code while game content loads,
            // without scanning the catalog or instantiating an interactable/native UI.
            var effects = Effects.For("__CommandBrowserPreparation__", "Critical damage, attack speed and bleeding on hit.");
            string text = Filter.Normalize("<style=cIsDamage>Préparation</style>");
            SearchQuery.Parse("has:bleed -has:burn").Matches(text, Category.Damage, effects);
            CompletionEngine.Suggest("has:ble", 7, Array.Empty<CompletionName>());
            CompletionEngine.Suggest("sam", 3, new[] { new CompletionName { Name = "Sample", InternalName = "Sample" } });
            BrowserPanel.PrepareUi();
            double elapsed = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            Log.LogInfo($"Browser preparation during loading: {elapsed:F1}ms. No native picker/input ownership created.");
        }
        catch (Exception error)
        {
            // Preparation is optional; a failed warm-up must not remove the working browser.
            Log.LogWarning($"Browser preparation skipped; normal menu initialization remains available. {error}");
        }
    }

    private static void BeforeOptions(PickupPickerPanel __instance) => __instance.GetComponent<BrowserPanel>()?.Restore();

    private static void AfterAvailability(PickupPickerPanel __instance) => __instance.GetComponent<BrowserPanel>()?.Refresh();

    private static void BeforeDisplay(out long __state) => __state = System.Diagnostics.Stopwatch.GetTimestamp();

    private static void AfterDisplay(GameObject ___panelInstance, long __state)
    {
        if (!___panelInstance) return;
        var picker = ___panelInstance.GetComponent<PickupPickerPanel>();
        if (!picker) return;
        // Observe the fully created display as well as option refreshes. Reads only the
        // final panel state, never controller order or a newly generated choice array.
        if (!picker.GetComponent<BrowserPanel>())
            AfterOptions(picker, (UIElementAllocator<MPButton>)PanelButtons.GetValue(picker),
                (PickupPickerController.Option[])PanelOptions.GetValue(picker));
        picker.GetComponent<BrowserPanel>()?.DisplayReady();
        if (IsCommand(picker))
        {
            double elapsed = (System.Diagnostics.Stopwatch.GetTimestamp() - __state) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            Log.LogInfo($"Command display callback: {elapsed:F1}ms (native callback body including browser; outer detours/rendering excluded).");
        }
    }

    internal static bool IsCommand(PickupPickerPanel panel)
    {
        if (!panel.pickerController) return false;
        return panel.pickerController.name.StartsWith("CommandCube", StringComparison.Ordinal)
            || panel.name.StartsWith("CommandPickerPanel", StringComparison.Ordinal)
            || (panel.pickerController.panelPrefab && panel.pickerController.panelPrefab.name.StartsWith("CommandPickerPanel", StringComparison.Ordinal));
    }

    private static void AfterOptions(PickupPickerPanel __instance, UIElementAllocator<MPButton> ___buttonAllocator,
        PickupPickerController.Option[] ___pickupOptions)
    {
        // The panel's final array is authoritative for the displayed buttons, including LookingGlass sorting.
        if (!IsCommand(__instance))
        {
            Log.LogDebug($"Skipping non-Command picker '{__instance.name}', controller '{__instance.pickerController?.name}'.");
            return;
        }
        BrowserPanel browser = __instance.GetComponent<BrowserPanel>();
        try
        {
            if (!browser) browser = __instance.gameObject.AddComponent<BrowserPanel>();
            browser.Capture(__instance, ___buttonAllocator.elements, ___pickupOptions);
            Log.LogInfo($"Browser attached to '{__instance.name}' ({___pickupOptions.Length} original options).");
        }
        catch (Exception error)
        {
            if (browser) { browser.Restore(); Destroy(browser); }
            Log.LogError($"Command Browser could not attach; original menu restored. {error}");
        }
    }

    private static bool BeforeCloser(MonoBehaviour __instance)
    {
        var picker = __instance.GetComponent<PickupPickerPanel>();
        if (picker && IsCommand(picker)
            && CloseGuard.Suppress(Application.isFocused,
                Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt),
                Input.GetKeyUp(KeyCode.LeftAlt) || Input.GetKeyUp(KeyCode.RightAlt), Time.frameCount)) return false;
        var browser = __instance.GetComponent<BrowserPanel>();
        return !browser || !browser.SuppressesRawKeyClose;
    }

    private void OnApplicationFocus(bool focused)
    {
        CloseGuard.FocusChanged(Time.frameCount);
        if (focused) return;
        foreach (var panel in new List<BrowserPanel>(InputGuard.Panels))
            if (panel && panel.isActiveAndEnabled) panel.ReleaseTextFocus();
    }

    private void Update()
    {
        tickPanels.Clear();
        tickPanels.AddRange(InputGuard.Panels);
        foreach (var panel in tickPanels)
        {
            if (!panel || !panel.isActiveAndEnabled) continue;
            try { panel.Tick(); }
            catch (Exception error)
            {
                Log.LogError($"Browser update failed; restoring native UI/input. {error}");
                panel.enabled = false;
            }
        }
    }

    private void LateUpdate()
    {
        if (!TooltipStabilizer.Active || !Application.isFocused) return;
        // Native tooltip work runs separately from the browser-only Tick timer.
        foreach (var panel in tickPanels)
            if (panel && panel.isActiveAndEnabled) panel.FlushTooltip();
    }

    private void OnDestroy()
    {
        RoR2Application.onLoad -= PrepareBrowser;
        foreach (BrowserPanel panel in FindObjectsOfType<BrowserPanel>()) Destroy(panel);
        harmony?.UnpatchSelf();
    }
}
