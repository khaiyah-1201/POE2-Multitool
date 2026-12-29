using System.Text.Json;
using System.Text.RegularExpressions;

namespace Poe2Multitool;

/// <summary>What the game's data says about crafting: which mods each base can get, and the item level their best tiers need.</summary>
public sealed class CraftBook
{
    sealed record Affix(string Kind, int Level, List<(string Tag, bool Can)> Tags);
    readonly Dictionary<string, HashSet<string>> bases = new();
    readonly List<Affix> affixes = new();
    readonly Dictionary<string, char> ranks = new();
    readonly Dictionary<string, List<int>> levels = new();

    public IReadOnlyCollection<string> Bases => bases.Keys;
    public bool HasRanks => ranks.Count > 0;

    /// <summary>Keeps the few parts of the game's data that are needed, one line each, so it loads quickly.</summary>
    public static string Compact(JsonElement baseItems, JsonElement mods)
    {
        var lines = new List<string>();
        foreach (var b in baseItems.EnumerateObject().Select(p => p.Value))
        {
            string name = Text(b, "name"), kind = Text(b, "item_class");
            // Jewels are "misc": their mods have no tiers.
            if (name == "" || name.StartsWith('[') || kind is "" or "HiddenItem" || Text(b, "domain") != "item") continue;
            lines.Add($"B\t{name}\t{string.Join(',', b.GetProperty("tags").EnumerateArray().Select(t => t.GetString()))}");
        }
        foreach (var m in mods.EnumerateObject().Select(p => p.Value))
        {
            if (Text(m, "domain") != "item" || Text(m, "generation_type") is not ("prefix" or "suffix") || m.GetProperty("groups").GetArrayLength() == 0) continue;
            var tags = m.GetProperty("spawn_weights").EnumerateArray().Select(w => (Tag: Text(w, "tag"), Can: w.GetProperty("weight").GetInt32() > 0)).ToList();
            if (tags.Any(t => t.Can))
                lines.Add($"M\t{Text(m, "generation_type")} {m.GetProperty("groups")[0].GetString()}\t{m.GetProperty("required_level").GetInt32()}\t{string.Join(',', tags.Select(t => (t.Can ? "+" : "-") + t.Tag))}");
        }
        lines.AddRange(RegexBook.Compact(mods));
        return string.Join('\n', lines);
    }

    static string Text(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

    static readonly Regex Ranked = new(@"^ut->rare (?:gear|j)5([abc])$");

    /// <param name="rules">The filter's rules. NeverSink's rank the bases for rares as A, B and C.</param>
    public CraftBook(string data, IEnumerable<FilterRule> rules)
    {
        foreach (var f in data.Split('\n').Select(l => l.Split('\t')))
            if (f[0] == "B" && f.Length == 3) bases.TryAdd(f[1], f[2].Split(',').ToHashSet());
            else if (f[0] == "M" && f.Length == 4) affixes.Add(new(f[1], int.Parse(f[2]), f[3].Split(',').Select(t => (t[1..], t[0] == '+')).ToList()));
        foreach (var r in rules)
            if (Ranked.Match(r.Key) is { Success: true } m)
                foreach (var item in r.Items ?? Array.Empty<string>()) ranks.TryAdd(item, char.ToUpperInvariant(m.Groups[1].Value[0]));
    }

    /// <summary>What the base defends with: "str" armour, "dex" evasion, "int" energy shield, or a mix such as "dex_int". Empty for other gear.</summary>
    public string Defences(string item) => bases.GetValueOrDefault(item)?.Select(t => Defence.Match(t)).FirstOrDefault(m => m.Success)?.Groups[1].Value ?? "";
    static readonly Regex Defence = new("^((?:str|dex|int)(?:_(?:dex|int))*)_armour$");

    public bool Knows(string item) => bases.ContainsKey(item);

    /// <summary>A, B or C. Null when the filter does not rank it.</summary>
    public char? Rank(string item)
    {
        foreach (var made in new[] { "Runeforged ", "Runemastered " }) if (item.StartsWith(made)) item = item[made.Length..];
        return ranks.TryGetValue(item, out var r) ? r : null;
    }

    /// <summary>The item level the best tier needs, for each kind of mod the base can get.</summary>
    public IReadOnlyList<int> TopLevels(string item)
    {
        if (levels.TryGetValue(item, out var known)) return known;
        var tags = bases.GetValueOrDefault(item) ?? new();
        // The first tag the base has decides whether it can get the mod.
        return levels[item] = affixes.Where(a => a.Tags.FirstOrDefault(t => tags.Contains(t.Tag)).Can).GroupBy(a => a.Kind).Select(g => g.Max(a => a.Level)).ToList();
    }
}
