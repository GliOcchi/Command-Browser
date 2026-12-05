using System;
using System.Collections.Generic;
using System.Text;

namespace CommandBrowser;

public sealed class SearchQuery
{
    private sealed class Clause { internal bool Has, Exclude; internal string[] Values; }
    private readonly List<Clause> clauses = new List<Clause>();
    public string Error { get; private set; }
    public bool IsEmpty => clauses.Count == 0 && Error == null;

    public static SearchQuery Parse(string input)
    {
        var query = new SearchQuery();
        var token = new StringBuilder();
        bool quoted = false;
        foreach (char c in Filter.Normalize(input))
        {
            if (c == '"') { quoted = !quoted; continue; }
            if (char.IsWhiteSpace(c) && !quoted)
            {
                query.Add(token.ToString()); token.Clear();
            }
            else token.Append(c);
        }
        query.Add(token.ToString());
        if (quoted) query.Error = "Close the quotation mark";
        return query;
    }

    private void Add(string token)
    {
        if (token.Length == 0) return;
        bool exclude = token[0] == '-';
        if (exclude) token = token.Substring(1);
        bool has = token.StartsWith("has:", StringComparison.Ordinal);
        if (has) token = token.Substring(4);
        string[] values = has ? token.Split(',') : new[] { token };
        foreach (string value in values)
            if (string.IsNullOrWhiteSpace(value)) { Error = "Try has:bleed or has:crit"; return; }
        clauses.Add(new Clause { Has = has, Exclude = exclude, Values = values });
    }

    public bool Matches(string normalizedText, Category categories, HashSet<string> effects)
        => Matches(normalizedText, categories, effects, false);

    internal bool Matches(string normalizedText, Category categories, HashSet<string> effects, bool explicitCategories)
    {
        if (Error != null) return false;
        foreach (var clause in clauses)
        {
            bool match = false;
            foreach (string value in clause.Values)
                if (clause.Has ? Effects.Has(value, categories, effects, normalizedText, explicitCategories)
                    : normalizedText.IndexOf(value, StringComparison.Ordinal) >= 0) { match = true; break; }
            if (clause.Exclude == match) return false;
        }
        return true;
    }
}
