using System;
using System.Reflection;
using System.Diagnostics;
using HarmonyLib;
using RoR2.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CommandBrowser;

internal static class TooltipStabilizer
{
    private static MethodInfo request;
    internal static bool Active { get; private set; }

    internal static void Initialize(Harmony harmony)
    {
        try
        {
            request = AccessTools.Method(typeof(TooltipProvider), "SetTooltip", new[] { typeof(EventSystem) })
                ?? throw new MissingMethodException("TooltipProvider.SetTooltip");
            harmony.Patch(request, prefix: new HarmonyMethod(typeof(TooltipStabilizer), nameof(BeforeRequest)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(TooltipController), "SetTooltipProvider"),
                prefix: new HarmonyMethod(typeof(TooltipStabilizer), nameof(BeforeBuild)),
                postfix: new HarmonyMethod(typeof(TooltipStabilizer), nameof(AfterBuild)));
            Active = true;
        }
        catch (Exception error)
        {
            Active = false; // A partial optional hook remains inert and lets native requests through.
            Plugin.Log.LogWarning($"Tooltip stabilization unavailable; native tooltips retained. {error}");
        }
    }

    private static BrowserPanel FindOwner(TooltipProvider provider)
    {
        if (!provider) return null;
        foreach (var browser in InputGuard.Panels)
            if (browser && browser.OwnsTooltip(provider)) return browser;
        return null;
    }

    private static bool BeforeRequest(TooltipProvider __instance, EventSystem __0)
    {
        if (!Active || !(__0 is MPEventSystem)) return true;
        var owner = FindOwner(__instance);
        return !owner || owner.AllowTooltip(__instance, __0);
    }

    internal static void Retry(TooltipProvider provider, EventSystem eventSystem)
    {
        if (!Active) return;
        try { request.Invoke(provider, new object[] { eventSystem }); }
        catch (Exception error)
        {
            Active = false;
            Plugin.Log.LogWarning($"Tooltip delay disabled after retry failure; returning to native behavior. {error}");
        }
    }

    private static void BeforeBuild(TooltipProvider __0, out long __state)
        => __state = Active && FindOwner(__0) ? Stopwatch.GetTimestamp() : 0;

    private static void AfterBuild(TooltipProvider __0, long __state)
    {
        if (__state == 0) return;
        var owner = FindOwner(__0);
        if (owner) owner.RecordTooltipBuild((Stopwatch.GetTimestamp() - __state) * 1000.0 / Stopwatch.Frequency);
    }
}
