using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CommandBrowser;

[Flags]
public enum Category
{
    None = 0, Critical = 1, AttackSpeed = 2, Healing = 4, Defense = 8,
    Mobility = 16, OnHitProc = 32, Damage = 64, Utility = 128
}

public static class Filter
{
    // Avoid runtime code generation on Mono's first query; semantics stay unchanged.
    private static readonly Regex Markup = new Regex("<[^>]*>");
    public static string PlainText(string text) => Markup.Replace(text ?? "", " ");
    public static string Normalize(string text)
    {
        var result = new StringBuilder();
        foreach (char c in PlainText(text).Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                result.Append(char.ToLowerInvariant(c));
        return result.ToString().Normalize(NormalizationForm.FormC);
    }

    public static bool Matches(string normalizedText, string[] words, Category categories, Category selected, bool all)
    {
        foreach (string word in words)
            if (normalizedText.IndexOf(word, StringComparison.Ordinal) < 0) return false;
        return selected == Category.None || (all ? (categories & selected) == selected : (categories & selected) != 0);
    }

    public static string[] Words(string query) => Normalize(query).Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
}
