using System;
using System.Collections.Generic;

namespace CommandBrowser;

/// <summary>Optional exact rules override description inference. Call before opening a picker.</summary>
public static class Effects
{
    private static readonly Dictionary<string, string[]> Rules = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["BleedOnHit"] = new[] { "bleed" }, ["BleedOnHitVoid"] = new[] { "collapse" },
        ["IgniteOnKill"] = new[] { "burn" }, ["BurnNearby"] = new[] { "burn" },
        ["StrengthenBurn"] = new[] { "burn" }, ["FireballsOnHit"] = new[] { "burn" },
        ["BarrierOnKill"] = new[] { "barrier" }, ["BarrierOnOverHeal"] = new[] { "barrier" },
        ["PersonalShield"] = new[] { "shield" }, ["ShieldOnly"] = new[] { "shield" }
    };
    private static readonly HashSet<string> Overrides = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string[]> Synonyms = new Dictionary<string, string[]>
    {
        ["critical"] = new[] { "critical", "crit", "critico", "criticos" },
        ["attackspeed"] = new[] { "attack speed", "velocidade de ataque" },
        ["healing"] = new[] { "heal", "heals", "healing", "cura", "curar" },
        ["defense"] = new[] { "armor", "armour", "armadura", "damage reduction", "reducao de dano" },
        ["mobility"] = new[] { "movement speed", "move speed", "velocidade de movimento", "extra jump" },
        ["onhit"] = new[] { "on hit", "on-hit", "ao acertar", "ao atingir" },
        ["damage"] = new[] { "damage", "dano" },
        ["bleed"] = new[] { "bleed", "bleeding", "sangramento", "sangrar" },
        ["burn"] = new[] { "burn", "burning", "ignite", "igniting", "queimadura", "queimar", "incendiar" },
        ["collapse"] = new[] { "collapse", "collapsing", "colapso" },
        ["poison"] = new[] { "poison", "poisoning", "veneno", "envenenar" },
        ["freeze"] = new[] { "freeze", "freezing", "frozen", "congelar", "congelamento" },
        ["shock"] = new[] { "shock", "shocking", "choque" },
        ["barrier"] = new[] { "barrier", "barreira" }, ["shield"] = new[] { "shield", "shields", "escudo", "escudos" },
        ["armor"] = new[] { "armor", "armour", "armadura" }, ["cooldown"] = new[] { "cooldown", "cooldowns", "recarga" },
        ["lifesteal"] = new[] { "lifesteal", "life steal", "roubo de vida" },
        ["luck"] = new[] { "luck", "lucky", "sorte" }, ["gold"] = new[] { "gold", "money", "ouro", "dinheiro" },
        ["sprint"] = new[] { "sprint", "sprinting", "correr", "corrida" }
    };

    public static void Register(string internalName, params string[] effects)
    {
        if (string.IsNullOrWhiteSpace(internalName)) throw new ArgumentException("A catalog internal name is required.");
        var tags = new List<string>();
        foreach (var effect in effects ?? Array.Empty<string>())
            if (!string.IsNullOrWhiteSpace(effect)) tags.Add(Canonical(effect));
        Rules[internalName] = tags.ToArray();
        Overrides.Add(internalName);
    }

    internal static IEnumerable<KeyValuePair<string, string>> CompletionTerms()
    {
        var terms = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in Synonyms) terms[pair.Key] = pair.Key + " " + string.Join(" ", pair.Value);
        foreach (string key in new[] { "critical", "attackspeed", "healing", "defense", "mobility", "onhit", "damage", "utility" })
            if (!terms.ContainsKey(key)) terms[key] = key;
        foreach (var tags in Rules.Values)
            foreach (string tag in tags) if (!terms.ContainsKey(tag)) terms[tag] = tag;
        return terms;
    }

    public static string Canonical(string value)
    {
        string normalized = Filter.Normalize(value).Trim();
        if (Synonyms.ContainsKey(normalized)) return normalized;
        if (normalized == "armour" || normalized == "armadura") return "armor";
        foreach (var pair in Synonyms)
            foreach (string alias in pair.Value)
                if (normalized == alias) return pair.Key;
        switch (normalized.Replace("-", "").Replace("_", "").Replace(" ", ""))
        {
            case "crit": case "critical": case "critico": return "critical";
            case "attackspeed": case "velocidadedeataque": return "attackspeed";
            case "heal": case "healing": case "cura": return "healing";
            case "defense": case "defence": case "defesa": return "defense";
            case "move": case "speed": case "mobility": case "mobilidade": return "mobility";
            case "onhit": case "proc": case "onhitproc": return "onhit";
            case "damage": case "dano": return "damage";
            case "utility": case "utilidade": return "utility";
            default: return normalized;
        }
    }

    public static HashSet<string> For(string internalName, string description)
        => For(internalName, description, internalName);

    public static HashSet<string> For(string internalName, string description, string baseName)
    {
        if (Rules.TryGetValue(internalName ?? "", out var exact)) return new HashSet<string>(exact, StringComparer.Ordinal);
        if (Rules.TryGetValue(baseName ?? "", out exact) && Overrides.Contains(baseName ?? "")) return new HashSet<string>(exact, StringComparer.Ordinal);
        string normalized = Filter.Normalize(description);
        var tags = new HashSet<string>(StringComparer.Ordinal);
        if (exact != null) tags.UnionWith(exact); // Stock base effects plus quality-variant additions.
        foreach (var pair in Synonyms)
            foreach (string alias in pair.Value)
                if (ContainsPhrase(normalized, alias)) { tags.Add(pair.Key); break; }
        return tags;
    }

    private static Category CategoryFor(string canonical)
    {
        Category category = Category.None;
        switch (canonical)
        {
            case "critical": category = Category.Critical; break;
            case "attackspeed": category = Category.AttackSpeed; break;
            case "healing": category = Category.Healing; break;
            case "defense": category = Category.Defense; break;
            case "mobility": category = Category.Mobility; break;
            case "onhit": category = Category.OnHitProc; break;
            case "damage": category = Category.Damage; break;
            case "utility": category = Category.Utility; break;
        }
        return category;
    }

    public static Category ResolveCategories(Category categories, HashSet<string> effects, bool explicitOverride = false)
    {
        if (!explicitOverride && effects != null)
            foreach (string effect in effects) categories |= CategoryFor(effect);
        return categories;
    }

    internal static bool Has(string value, Category categories, HashSet<string> effects, string normalizedText, bool explicitCategories = false)
    {
        string canonical = Canonical(value);
        Category category = CategoryFor(canonical);
        if (category != Category.None) return (categories & category) != 0 || (!explicitCategories && effects != null && effects.Contains(canonical));
        if (effects != null && effects.Contains(canonical)) return true;
        // Known effects use curated/inferred metadata; no accidental BleedOnHitVoid substring match.
        if (Synonyms.ContainsKey(canonical)) return false;
        return ContainsPhrase(normalizedText, Filter.Normalize(value));
    }

    private static bool ContainsPhrase(string text, string phrase)
    {
        int start = 0;
        while (phrase.Length > 0 && start <= text.Length - phrase.Length)
        {
            int index = text.IndexOf(phrase, start, StringComparison.Ordinal);
            if (index < 0) return false;
            int end = index + phrase.Length;
            if ((index == 0 || !char.IsLetterOrDigit(text[index - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end]))) return true;
            start = index + 1;
        }
        return false;
    }
}
