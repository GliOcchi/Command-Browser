using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using RoR2;

namespace CommandBrowser;

internal static class QualityMetadata
{
    private static MethodInfo getBase;
    private static object noQuality;
    private static readonly Dictionary<ItemIndex, ItemIndex> BaseIndices = new Dictionary<ItemIndex, ItemIndex>();

    internal static void Initialize()
    {
        if (!Chainloader.PluginInfos.TryGetValue("com.Gorakh.ItemQualities", out var plugin)) return;
        try
        {
            Assembly assembly = plugin.Instance.GetType().Assembly;
            Type tier = assembly.GetType("ItemQualities.QualityTier", true);
            noQuality = Enum.Parse(tier, "None"); // None is -1 in the inspected version, not 0.
            getBase = assembly.GetType("ItemQualities.QualityCatalog", true).GetMethod("GetItemIndexOfQuality",
                BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(ItemIndex), tier }, null)
                ?? throw new MissingMethodException("QualityCatalog.GetItemIndexOfQuality");
        }
        catch (Exception error)
        {
            getBase = null;
            Plugin.Log.LogWarning($"Quality base-item metadata unavailable; retaining catalog/description fallback. {error}");
        }
    }

    internal static ItemDef BaseItem(ItemDef item)
    {
        if (!item || getBase == null) return item;
        try
        {
            if (!BaseIndices.TryGetValue(item.itemIndex, out ItemIndex index))
            {
                index = (ItemIndex)getBase.Invoke(null, new[] { (object)item.itemIndex, noQuality });
                BaseIndices[item.itemIndex] = index;
            }
            return ItemCatalog.GetItemDef(index) ?? item;
        }
        catch (Exception error)
        {
            getBase = null;
            BaseIndices.Clear();
            Plugin.Log.LogWarning($"Quality metadata lookup disabled after failure; picker choices remain unchanged. {error}");
            return item;
        }
    }
}
