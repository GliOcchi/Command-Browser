using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using BepInEx.Bootstrap;
using HarmonyLib;
using RoR2.UI;

namespace CommandBrowser;

internal static class SevenUiCommandLayout
{
    internal const string Guid = "sevenstack.SevenUI";
    private const string AuditedHash = "164FE45C897D0F84A899AA56FBD540D909311D60F15FB38B709CA58EC8585ACB";
    private static readonly ConditionalWeakTable<object, PanelMeasure> Measurements = new();
    private static FieldInfo panelField;

    private sealed class PanelMeasure
    {
        internal int HoverDepth;
        internal bool HasHeight;
        internal float Height;
    }

    internal static void Initialize(Harmony harmony)
    {
        if (!Chainloader.PluginInfos.TryGetValue(Guid, out var plugin) ||
            plugin.Metadata.Version.ToString() != "1.3.0") return;

        try
        {
            using var hash = SHA256.Create();
            using var stream = File.OpenRead(plugin.Location);
            if (BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "") != AuditedHash)
            {
                Plugin.Log.LogInfo("SevenUI Command layout patch skipped for an unaudited DLL.");
                return;
            }

            var type = plugin.Instance.GetType().Assembly.GetType("SevenUI.PickerPanel", true);
            panelField = AccessTools.Field(type, "panel") ?? throw new MissingFieldException(type.FullName, "panel");
            var layout = AccessTools.Method(type, "Layout", Type.EmptyTypes) ?? throw new MissingMethodException(type.FullName, "Layout");
            var details = AccessTools.Method(type, "ShowDetails", new[] { typeof(int) }) ?? throw new MissingMethodException(type.FullName, "ShowDetails");
            var restore = AccessTools.Method(type, "Restore", Type.EmptyTypes) ?? throw new MissingMethodException(type.FullName, "Restore");

            harmony.Patch(restore, prefix: Hook(nameof(Forget)));
            harmony.Patch(details, prefix: Hook(nameof(BeginHover)), finalizer: Hook(nameof(EndHover)));
            harmony.Patch(layout, prefix: Hook(nameof(BeginLayout)), transpiler: Hook(nameof(ReuseGridHeight)));
            Plugin.Log.LogInfo("SevenUI Command layout optimization enabled (instant item details).");
        }
        catch (Exception error)
        {
            Plugin.Log.LogWarning($"SevenUI Command layout optimization unavailable. {error}");
        }
    }

    private static HarmonyMethod Hook(string name) => new(typeof(SevenUiCommandLayout), name);

    private static void Forget(object __instance) => Measurements.Remove(__instance);

    private static void BeginHover(object __instance, out PanelMeasure __state)
    {
        Measurements.TryGetValue(__instance, out __state);
        if (__state != null) __state.HoverDepth++;
    }

    private static void EndHover(PanelMeasure __state)
    {
        if (__state != null) __state.HoverDepth--;
    }

    private static void BeginLayout(object __instance)
    {
        if (Measurements.TryGetValue(__instance, out var state) && state.HoverDepth == 0)
            state.HasHeight = false;
    }

    private static bool TryReadHeight(object picker, out float height)
    {
        height = 0;
        if (!Measurements.TryGetValue(picker, out var state) || !state.HasHeight || state.HoverDepth == 0)
            return false;
        height = state.Height;
        return true;
    }

    private static void RememberHeight(object picker, float height)
    {
        if (!Measurements.TryGetValue(picker, out var state))
        {
            if (panelField.GetValue(picker) is not PickupPickerPanel panel || !panel || !Plugin.IsCommand(panel))
                return;
            state = Measurements.GetValue(picker, _ => new PanelMeasure());
        }
        state.Height = height;
        state.HasHeight = true;
    }

    // Replace only the repeated full-grid measurement. Keep SevenUI's selected-item layout.
    private static IEnumerable<CodeInstruction> ReuseGridHeight(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var code = instructions.ToList();
        int set = code.FindIndex(i => i.operand is MethodInfo m &&
            m.DeclaringType?.FullName == "SevenUI.StatsSection" && m.Name == "Set");
        if (set < 0) throw new InvalidOperationException("SevenUI grid measurement was not found.");
        int enumerator = code.FindLastIndex(set, i => i.operand is MethodInfo m && m.Name == "GetEnumerator");
        int start = enumerator - 2;
        int leave = code.FindIndex(set, i => i.opcode == OpCodes.Leave || i.opcode == OpCodes.Leave_S);
        int max = code.FindIndex(set, i => i.operand is MethodInfo m && m.DeclaringType == typeof(UnityEngine.Mathf) && m.Name == "Max");
        if (start < 0 || leave < 0 || max < 0 || max + 1 >= leave ||
            code[start].opcode != OpCodes.Ldarg_0 ||
            code[start + 1].operand is not FieldInfo list || list.Name != "buttons" ||
            code[max + 1].opcode != OpCodes.Stloc_S ||
            code[max + 1].operand is not LocalBuilder height ||
            height.LocalType != typeof(float) ||
            code[leave].operand is not Label leaveTarget)
            throw new InvalidOperationException("Unexpected SevenUI grid measurement layout.");

        int end = code.FindIndex(leave + 1, i => i.labels.Contains(leaveTarget));
        if (end < 0) throw new InvalidOperationException("SevenUI grid measurement exit was not found.");

        var resume = generator.DefineLabel();
        var save = new CodeInstruction(OpCodes.Ldarg_0);
        save.labels.AddRange(code[end].labels);
        save.blocks.AddRange(code[end].blocks);
        code[end].labels.Clear();
        code[end].blocks.Clear();
        code[end].labels.Add(resume);
        code.InsertRange(end, new[]
        {
            save, new CodeInstruction(OpCodes.Ldloc, height),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SevenUiCommandLayout), nameof(RememberHeight)))
        });

        var read = new CodeInstruction(OpCodes.Ldarg_0);
        read.labels.AddRange(code[start].labels);
        code[start].labels.Clear();
        code.InsertRange(start, new[]
        {
            read, new CodeInstruction(OpCodes.Ldloca, height),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SevenUiCommandLayout), nameof(TryReadHeight))),
            new CodeInstruction(OpCodes.Brtrue, resume)
        });
        return code;
    }
}

