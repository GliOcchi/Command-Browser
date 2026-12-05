using System;
using System.Collections.Generic;

namespace CommandBrowser;

public sealed class CompletionName
{
    public string Name, InternalName;
}

public sealed class Completion
{
    public string Label, Replacement;
    public int Start, Length;
}

public static class CompletionEngine
{
    public static List<Completion> Suggest(string input, int caret, IEnumerable<CompletionName> items, int limit = 5)
    {
        input = input ?? "";
        caret = Math.Max(0, Math.Min(caret, input.Length));
        int start = 0;
        bool quote = false;
        for (int i = 0; i < caret; i++)
        {
            if (input[i] == '"') quote = !quote;
            if (!quote && char.IsWhiteSpace(input[i])) start = i + 1;
        }
        int end = caret;
        for (; end < input.Length; end++)
        {
            if (input[end] == '"') quote = !quote;
            if (!quote && char.IsWhiteSpace(input[end])) break;
        }
        string fragment = input.Substring(start, caret - start);
        string prefix = fragment.StartsWith("-", StringComparison.Ordinal) ? "-" : "";
        string plain = fragment.Substring(prefix.Length);
        bool has = plain.StartsWith("has:", StringComparison.OrdinalIgnoreCase);
        if (has)
        {
            prefix += "has:";
            plain = plain.Substring(4);
            int comma = plain.LastIndexOf(',');
            if (comma >= 0) { prefix += plain.Substring(0, comma + 1); plain = plain.Substring(comma + 1); }
        }
        plain = Filter.Normalize(plain.Trim('"'));
        var ranked = new List<(int Rank, Completion Item)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Add(string label, string replacement, string searchable)
        {
            string normalized = Filter.Normalize(label);
            if (!seen.Add(normalized)) return;
            string haystack = Filter.Normalize(searchable);
            string needle = plain;
            string scoreLabel = normalized;
            if (has)
            {
                needle = needle.Replace("-", "").Replace("_", "").Replace(" ", "");
                haystack = haystack.Replace("-", "").Replace("_", "").Replace(" ", "");
                scoreLabel = normalized.Substring(4);
            }
            int rank = scoreLabel.StartsWith(needle, StringComparison.Ordinal) ? 0
                : haystack.IndexOf(needle, StringComparison.Ordinal) >= 0 ? 1 : 9;
            if (rank == 9 && !has && plain.Length >= 2)
            {
                int cursor = 0;
                foreach (char c in haystack) if (cursor < plain.Length && c == plain[cursor]) cursor++;
                if (cursor == plain.Length) rank = 2;
            }
            if (rank < 9) ranked.Add((rank, new Completion { Label = label, Replacement = replacement, Start = start, Length = end - start }));
        }
        if (has)
        {
            foreach (var term in Effects.CompletionTerms()) Add("has:" + term.Key, prefix + term.Key, term.Value);
        }
        else if (plain.Length > 0)
        {
            foreach (var item in items)
            {
                string name = item.Name ?? "";
                if (name.Length == 0) continue;
                // Quoting prevents spaces and operator-like names becoming query clauses.
                string replacement = prefix + "\"" + name.Replace("\"", " ") + "\"";
                Add(name, replacement, name + " " + item.InternalName);
            }
        }
        ranked.Sort((a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : string.Compare(a.Item.Label, b.Item.Label, StringComparison.OrdinalIgnoreCase));
        var result = new List<Completion>();
        for (int i = 0; i < ranked.Count && i < limit; i++) result.Add(ranked[i].Item);
        return result;
    }

    public static string Apply(string input, Completion completion)
        => input.Substring(0, completion.Start) + completion.Replacement + input.Substring(completion.Start + completion.Length);
}
