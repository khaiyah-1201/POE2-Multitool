using System.Text.RegularExpressions;

namespace Poe2Multitool;

/// <summary>A prefix or suffix of a copied item. Tier 1 is the best; mods from essences and the like have none.</summary>
/// <param name="Made">"Crafted" (from an essence or alloy), "Desecrated" or "Fractured". Empty for an ordinary mod.</param>
public sealed record CopiedMod(bool IsPrefix, string Text, int? Tier, string Made = "");

/// <summary>An item as the game copies it with Ctrl+C.</summary>
public sealed record CopiedItem(string Class, string Rarity, string Name, string Base, int? Level)
{
    /// <summary>The lines with a name, such as "Quality" or "Sockets".</summary>
    public Dictionary<string, string> Details { get; init; } = new();
    /// <summary>The prefixes and suffixes. Empty when it has none, or when the game copied the item without marking them.</summary>
    public List<CopiedMod> Mods { get; init; } = new();
    /// <summary>All other lines, such as "Corrupted" or "Unidentified".</summary>
    public List<string> Lines { get; init; } = new();

    static readonly Regex Roll = new(@"(?<=\d)\(-?[\d.]+(?:-[\d.]+)?\)"), Kind = new(@" \([a-z ]+\)$"), Tier = new(@"\(Tier: (\d+)\)"), Made = new("Crafted|Desecrated|Fractured");

    /// <summary>Null when the text is not an item.</summary>
    public static CopiedItem? Read(string text, IEnumerable<string> bases)
    {
        var parts = text.Replace("\r\n", "\n").Split("\n--------\n").Select(p => p.Split('\n').Select(l => l.Trim()).Where(l => l != "").ToList()).ToList();
        string Head(string name) => parts[0].FirstOrDefault(l => l.StartsWith(name + ": "))?[(name.Length + 2)..] ?? "";
        var names = parts[0].Where(l => !l.StartsWith("Item Class: ") && !l.StartsWith("Rarity: ")).ToList();
        if (Head("Rarity") == "" || names.Count == 0) return null;

        var rest = parts.Skip(1).SelectMany(p => p).ToList();
        // A magic item has its base somewhere in its name, and quality puts a word before it.
        var type = bases.Where(b => (" " + names[^1] + " ").Contains(" " + b + " ")).MaxBy(b => b.Length) ?? names[^1];
        var details = new Dictionary<string, string>();
        foreach (var line in rest.Where(l => !l.StartsWith('{')))
            if (line.IndexOf(": ") is > 0 and var colon) details.TryAdd(line[..colon], line[(colon + 2)..]);

        // Each affix has a line in braces above its text, and some have two lines of text.
        var mods = new List<CopiedMod>();
        foreach (var part in parts.Skip(1))
            for (var i = 0; i < part.Count; i++)
            {
                var prefix = part[i].Contains("Prefix Modifier");
                if (!part[i].StartsWith('{') || !prefix && !part[i].Contains("Suffix Modifier")) continue;
                var lines = part.Skip(i + 1).TakeWhile(l => !l.StartsWith('{')).Select(l => Roll.Replace(Kind.Replace(l, ""), ""));
                mods.Add(new(prefix, string.Join(", ", lines), Tier.Match(part[i]) is { Success: true } t ? int.Parse(t.Groups[1].Value) : null, Made.Match(part[i].Split('"')[0]).Value));
            }
        int? level = details.TryGetValue("Item Level", out var l) && int.TryParse(l, out var n) ? n : null;
        return new(Head("Item Class"), Head("Rarity"), names[0], type, level) { Details = details, Mods = mods, Lines = rest };
    }
}
