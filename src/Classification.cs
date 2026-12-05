using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using RoR2;

namespace CommandBrowser;

/// <summary>Register at startup; keys are ItemDef.name or EquipmentDef.name, never translated names.</summary>
public static class Classification
{
    private static readonly Dictionary<string, Category> Rules = new Dictionary<string, Category>(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Overrides = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public static void Register(string internalName, Category categories)
    {
        if (string.IsNullOrWhiteSpace(internalName)) throw new ArgumentException("An internal catalog name is required.");
        Rules[internalName] = categories;
        Overrides.Add(internalName);
    }

    internal static void Initialize()
    {
        Add(Category.Critical | Category.Damage, "CritGlasses", "CritDamage", "CritGlassesVoid", "ConvertCritChanceToCritDamage");
        Add(Category.Critical | Category.AttackSpeed, "AttackSpeedOnCrit");
        Add(Category.Critical | Category.Healing, "HealOnCrit");
        Add(Category.AttackSpeed, "Syringe", "WarCryOnMultiKill");
        Add(Category.AttackSpeed | Category.Mobility, "AttackSpeedAndMoveSpeed");
        Add(Category.Damage, "LunarDagger");
        Add(Category.Mobility, "Hoof", "SprintBonus", "Feather", "JumpBoost", "SprintOutOfCombat", "MoveSpeedOnKill");
        Add(Category.Defense, "ArmorPlate", "Bear", "BearVoid", "PersonalShield", "BarrierOnKill", "BarrierOnOverHeal", "ShieldOnly", "SprintArmor", "ExtraLife", "ExtraLifeVoid", "FlatHealth");
        Add(Category.Healing, "Mushroom", "MushroomVoid", "Medkit", "Tooth", "Seed", "HealWhileSafe", "IncreaseHealing", "RepeatHeal", "NovaOnHeal");
        Add(Category.OnHitProc | Category.Damage, "Missile", "MissileVoid", "ChainLightning", "ChainLightningVoid", "BleedOnHit", "BleedOnHitVoid", "StickyBomb", "BounceNearby", "FireballsOnHit", "LightningStrikeOnHit", "Behemoth", "IceRing", "FireRing", "ElementalRingVoid");
        string path = System.IO.Path.Combine(Paths.ConfigPath, "CommandBrowser.categories.tsv");
        if (!File.Exists(path)) return;
        int line = 0;
        foreach (string raw in File.ReadLines(path))
        {
            line++;
            string text = raw.Trim();
            if (text.Length == 0 || text.StartsWith("#")) continue;
            string[] pair = text.Split('\t');
            if (pair.Length == 2 && Enum.TryParse(pair[1], true, out Category category) && ((int)category & ~255) == 0)
                Register(pair[0].Trim(), category);
            else Plugin.Log.LogWarning($"Ignored invalid category rule at line {line} in {path}.");
        }
    }

    private static void Add(Category category, params string[] names)
    {
        foreach (string name in names) Rules[name] = category;
    }

    internal static Category For(PickupDef pickup, out string internalName, out string description)
        => For(pickup, out internalName, out description, out _, out _);

    internal static Category For(PickupDef pickup, out string internalName, out string description,
        out bool explicitCategories, out string baseName)
    {
        ItemDef item = ItemCatalog.GetItemDef(pickup.itemIndex);
        ItemDef baseItem = QualityMetadata.BaseItem(item);
        EquipmentDef equipment = EquipmentCatalog.GetEquipmentDef(pickup.equipmentIndex);
        internalName = item ? item.name : equipment ? equipment.name : pickup.nameToken;
        baseName = baseItem ? baseItem.name : internalName;
        explicitCategories = Overrides.Contains(internalName);
        if (!explicitCategories && baseName != internalName) explicitCategories = Overrides.Contains(baseName);
        description = Language.GetString(item ? item.descriptionToken : equipment ? equipment.descriptionToken : pickup.pickupToken);
        if (baseItem && baseItem != item)
        {
            string baseDescription = Language.GetString(baseItem.descriptionToken);
            if (baseDescription != description) description = baseDescription + " " + description;
        }
        if (Overrides.Contains(internalName)) return Rules[internalName];
        if (Overrides.Contains(baseName)) return Rules[baseName];
        if (Rules.TryGetValue(internalName, out Category rule)) return rule;
        if (Rules.TryGetValue(baseName, out rule)) return rule;
        Category result = Category.None;
        if (item && item.tags != null)
        {
            // Names, not enum constants: missing/version-specific tags never break plugin loading.
            foreach (ItemTag tag in item.tags)
                switch (tag.ToString())
                {
                    case "Damage": result |= Category.Damage; break;
                    case "Healing": result |= Category.Healing; break;
                    case "Utility": result |= Category.Utility; break;
                    case "Defense": result |= Category.Defense; break;
                    case "Mobility": result |= Category.Mobility; break;
                    case "AttackSpeed": result |= Category.AttackSpeed; break;
                    case "Critical": result |= Category.Critical; break;
                    case "OnHitEffect": result |= Category.OnHitProc; break;
                }
        }
        return result == Category.None ? Category.Utility : result;
    }
}
