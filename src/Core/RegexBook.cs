using System.Text.Json;
using System.Text.RegularExpressions;

namespace Poe2Multitool;

/// <summary>What the user ticked on one tab of the Regex page.</summary>
public sealed class RegexPick
{
    /// <summary>An item needs every wanted mod instead of any one of them.</summary>
    public bool All { get; set; }
    public bool HideCorrupted { get; set; }
    public List<string> Want { get; set; } = new();
    public List<string> Avoid { get; set; } = new();
    public Dictionary<string, int> AtLeast { get; set; } = new();
}

/// <summary>A line to search for.</summary>
/// <param name="Pattern">The search text, with # for the number. Null when it is worked out from the lines.</param>
/// <param name="IsProperty">Every item of the kind has it, so only its number says something.</param>
/// <param name="IsShared">Not only this kind of tablet can have it.</param>
public sealed record RegexOption(string Name, string? Pattern, bool IsProperty, IReadOnlyList<string> Lines, bool IsShared = false)
{
    public bool HasNumber => Pattern?.Contains('#') == true;
}

/// <summary>Turns ticked mods into text for the game's search box, which highlights the items that match it.</summary>
public sealed class RegexBook
{
    /// <summary>The search box cuts off anything longer.</summary>
    public const int MaxLength = 250;
    public const string Waystones = "Waystones", Tablets = "Tablets", Gear = "Gear";
    public static readonly string[] Kinds = { Waystones, Tablets, Gear };

    // The tag in the game's data of the mods only this tablet can have, and what the tablet itself does.
    static readonly Dictionary<string, (string Tag, string Adds)> Contents = new()
    {
        ["Abyss"] = ("tower_augment_abyss", "adds abysses to a map"), ["Breach"] = ("tower_augment_breach", "adds an otherworldy breach to a map"),
        ["Delirium"] = ("tower_augment_delirium", "adds a mirror of delirium to a map"), ["Expedition"] = ("tower_augment_expedition", "adds a kalguuran expedition to a map"),
        ["Irradiated"] = ("tower_augment_generic", "adds irradiated to a map"), ["Overseer"] = ("tower_augment_map_boss", "empowers the map boss of a map"),
        ["Ritual"] = ("tower_augment_ritual", "adds ritual altars to a map"), ["Temple"] = ("tower_augment_incursion", "adds vaal beacons to a map")
    };
    /// <summary>The tablets by content. Each is a kind of its own, with its own mods and those any tablet can have.</summary>
    public static readonly string[] TabletKinds = Contents.Keys.ToArray();

    // Pieces this long are unlikely to be in an item's random name. Shorter ones are used only when space runs out.
    const int Safe = 6, Shortest = 3;

    static readonly RegexOption[] WaystoneNumbers =
    {
        Property("Waystone tier", @"tier #\)"), Property("Item rarity %", "m rarity: .#%"), Property("Pack size %", "size: .#%"),
        Property("Monster rarity %", "r rarity: .#%"), Property("Monster effectiveness %", "ness: .#%"),
        Property("Waystone drop chance %", "chance: .#%"), Property("Revives available", "able: #")
    };

    static readonly RegexOption[] GearMods =
    {
        Mod("Movement speed %", "#% increased movement"), Mod("Maximum life", "# to maximum life"), Mod("Maximum mana", "# to maximum mana"),
        Mod("Maximum energy shield", "# to maximum energy"), Mod("Spirit", "# to spirit"),
        Mod("Fire resistance %", "#% to fire res"), Mod("Cold resistance %", "#% to cold res"), Mod("Lightning resistance %", "#% to lightning res"),
        Mod("Chaos resistance %", "#% to chaos res"), Mod("All elemental resistances %", "#% to all ele"),
        Mod("Rarity of items %", "#% increased rarity"), Mod("Strength", "# to strength"), Mod("Dexterity", "# to dexterity"), Mod("Intelligence", "# to intelligence"),
        Mod("All attributes", "# to all attributes"), Mod("Attack speed %", "#% increased attack speed"), Mod("Cast speed %", "#% increased cast speed"),
        Mod("Physical damage %", "#% increased physical"), Mod("Spell damage %", "#% increased spell damage"), Mod("Critical hit chance %", "#% increased critical hit"),
        Mod("Added damage", @"adds \d"), Mod("Spell skill levels", "# to level of all spell"), Mod("Minion skill levels", "# to level of all minion"),
        Mod("Melee skill levels", "# to level of all melee"), Mod("Projectile skill levels", "# to level of all projectile")
    };

    static RegexOption Property(string name, string pattern) => new(name, pattern, true, Array.Empty<string>());
    static RegexOption Mod(string name, string pattern) => new(name, pattern, false, Array.Empty<string>());

    // Everything else that is written on these items.
    static readonly Dictionary<string, string[]> Fixed = new()
    {
        [Waystones] = new[]
        {
            "item class: waystones", "rarity: normal", "rarity: magic", "rarity: rare", "waystone (tier #)", "monster level: #", "revives available: # (augmented)",
            "item rarity: +#% (augmented)", "pack size: +#% (augmented)", "magic monsters: +#% (augmented)", "rare monsters: +#% (augmented)", "monster rarity: +#% (augmented)",
            "monster effectiveness: +#% (augmented)", "waystone drop chance: +#% (augmented)", "item level: #", "corrupted", "unidentified", "unscalable value",
            "can be used in a map device, allowing you to enter a map. waystones can only be used once."
        },
        [Tablets] = new[]
        {
            "item class: tablet", "rarity: normal", "rarity: magic", "rarity: rare", "precursor tablet", "item level: #", "corrupted", "unidentified", "# uses remaining",
            "can be used in a personal map device to add modifiers to a map."
        }
    };

    readonly Dictionary<string, List<RegexOption>> options = new() { [Waystones] = new(WaystoneNumbers), [Tablets] = new(), [Gear] = new(GearMods) };
    readonly Dictionary<string, List<string>> written = Fixed.ToDictionary(f => f.Key, f => f.Value.ToList());

    public IReadOnlyList<RegexOption> Options(string kind) => options[kind];
    /// <summary>Whether the mods of waystones and tablets are known.</summary>
    public bool HasMods => options[Tablets].Count > 0;

    static readonly Regex Link = new(@"\[(?:[^\]|]*\|)?([^\]]*)\]"), Rolled = new(@"\(?\d[\d.]*(?:-[\d.]+\))?"),
        // A waystone adds these up and shows them above its mods.
        Reward = new("(?:more Waystones found in Area|more Rarity of Items found in this Area|more Pack size|more Magic and Rare Monsters|more chance of Monster Modifiers|Monsters have #% more Effectiveness)$");

    /// <summary>The mods of waystones and tablets from the game's data, one line each.</summary>
    public static IEnumerable<string> Compact(JsonElement mods)
    {
        foreach (var m in mods.EnumerateObject().Select(p => p.Value))
        {
            var kind = Text(m, "domain") switch { "area" => Waystones, "tablet" => Content(m), _ => null };
            if (kind is null || Text(m, "generation_type") is not ("prefix" or "suffix")) continue;
            var lines = Rolled.Replace(Link.Replace(Text(m, "text"), "$1"), "#").Split('\n').Select(l => l.Trim()).Where(l => l != "" && !Reward.IsMatch(l)).ToList();
            if (lines.Count == 0) continue;
            var can = m.GetProperty("spawn_weights").EnumerateArray().Any(w => w.GetProperty("weight").GetInt32() > 0);
            yield return $"R\t{kind}\t{(can ? "+" : "-")}\t{Text(m, "name")}\t{string.Join(" / ", lines)}";
        }
    }

    /// <summary>The tablet a mod is for, by the tags in the game's data. Tablets when any can have it.</summary>
    static string Content(JsonElement mod)
    {
        var tags = mod.GetProperty("spawn_weights").EnumerateArray().Select(w => Text(w, "tag")).ToList();
        return Contents.FirstOrDefault(c => tags.Contains(c.Value.Tag)).Key ?? Tablets;
    }

    static string Text(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

    /// <summary>Whether the data has these mods, sorted by tablet. A copy downloaded by an older version does not.</summary>
    public static bool IsIn(string data) => TabletKinds.Any(k => data.Contains($"\nR\t{k}\t"));

    public RegexBook(string data = "")
    {
        foreach (var (kind, content) in Contents)
        {
            options[kind] = new();
            written[kind] = new() { $"{kind.ToLowerInvariant()} tablet", content.Adds };
            written[Tablets].AddRange(written[kind]);
        }
        var mods = data.Split('\n').Select(l => l.Split('\t')).Where(f => f[0] == "R" && f.Length == 5 && written.ContainsKey(f[1])).ToList();
        foreach (var kind in mods.GroupBy(f => f[1]))
        {
            // Magic items carry the names of their mods. Mods that no longer drop can still be on old items.
            written[kind.Key].AddRange(kind.Select(f => f[3].ToLowerInvariant()).Where(n => n != "").Distinct());
            foreach (var same in kind.GroupBy(f => f[4]))
            {
                var lines = same.Key.ToLowerInvariant().Split(" / ");
                written[kind.Key].AddRange(lines);
                if (same.Any(f => f[2] == "+")) options[kind.Key].Add(new(same.Key.Replace(" / ", ", "), null, false, lines));
            }
        }
        foreach (var kind in TabletKinds.Append(Waystones).Append(Tablets))
            options[kind] = options[kind].Where(o => o.IsProperty).Concat(options[kind].Where(o => !o.IsProperty).OrderBy(o => o.Name.TrimStart('+', '-', '#', '%', ' '), StringComparer.OrdinalIgnoreCase)).ToList();
        // A search for one tablet leaves out the others, so only a search for any tablet has to mind the text of them all.
        var (shared, any) = (options[Tablets].Select(o => o with { IsShared = true }).ToList(), written[Tablets].ToList());
        foreach (var kind in TabletKinds)
        {
            written[Tablets].AddRange(written[kind]);
            written[kind].AddRange(any);
            options[kind].AddRange(shared);
        }
        foreach (var k in written.Keys.ToList()) written[k] = written[k].Distinct().ToList();
    }

    /// <summary>The text for the search box. With nothing ticked it is empty, or finds all tablets of the chosen content.</summary>
    public string Build(string kind, RegexPick pick)
    {
        var text = "";
        // Longer pieces are easier to read and safer, so shorten only as far as needed.
        for (var length = Safe; length >= Shortest; length--)
            if ((text = Build(kind, pick, length)).Length <= MaxLength) break;
        return text;
    }

    string Build(string kind, RegexPick pick, int length)
    {
        var groups = new List<string>();
        if (Contents.ContainsKey(kind)) groups.Add($"{kind.ToLowerInvariant()} tablet");
        List<string> want = new(), avoid = new();
        foreach (var o in options[kind])
        {
            var least = o.HasNumber && pick.AtLeast.TryGetValue(o.Name, out var n) && n > 0 ? n : 0;
            if (o.IsProperty) { if (least > 0) groups.Add(Search(kind, o, least, length)); }
            else if (pick.Want.Contains(o.Name)) want.Add(Search(kind, o, least, length));
            else if (pick.Avoid.Contains(o.Name)) avoid.Add(Search(kind, o, 0, length));
        }
        if (pick.HideCorrupted) avoid.Add("corrupted");
        // Quoted parts must all match. Inside one, | means or, and ! at its start turns the whole part around.
        if (pick.All) groups.AddRange(want);
        else if (want.Count > 0) groups.Add(string.Join('|', want));
        if (avoid.Count > 0) groups.Add("!" + string.Join('|', avoid));
        return string.Join(' ', groups.Select(g => $"\"{g}\""));
    }

    string Search(string kind, RegexOption o, int least, int length) =>
        o.Pattern is null ? Piece(o, written[kind], length)
        : !o.HasNumber ? o.Pattern
        : least > 0 ? o.Pattern.Replace("#", AtLeast(least))
        : o.Pattern.TrimStart('#', '%', ' ');

    /// <summary>A short piece of the mod's text that is written nowhere else on this kind of item.</summary>
    static string Piece(RegexOption o, List<string> all, int length)
    {
        var others = all.Except(o.Lines).ToList();
        var most = o.Lines.Max(l => l.Length);
        for (var n = length; n <= most; n++)
            if (Pieces(o, n).Where(p => !others.Any(x => x.Contains(p.Text))).OrderByDescending(p => p.WholeWords).Select(p => p.Text).FirstOrDefault() is { } found) return found;
        // Its text is also part of a longer line. The start or end of the line then tells them apart.
        for (var n = length; n <= most; n++)
            foreach (var part in o.Lines)
            {
                if (part.Length < n) continue;
                string end = part[^n..], start = part[..n];
                if (Plain(end) && !others.Any(x => x.EndsWith(end))) return end + "$";
                if (Plain(start) && !others.Any(x => x.StartsWith(start))) return "^" + start;
            }
        return o.Lines[0].Replace("+", ".").Replace("#", @"\d+");
    }

    static IEnumerable<(string Text, bool WholeWords)> Pieces(RegexOption o, int length)
    {
        foreach (var line in o.Lines)
            for (var i = 0; i + length <= line.Length; i++)
                if (line.Substring(i, length) is var p && Plain(p))
                    yield return (p, (i == 0 || line[i - 1] == ' ') && (i + length == line.Length || line[i + length] == ' '));
    }

    static bool Plain(string p) => p[0] != ' ' && p[^1] != ' ' && p.All(c => char.IsLetter(c) || c is ' ' or ',');

    /// <summary>A pattern for whole numbers of at least this much, up to one digit longer.</summary>
    public static string AtLeast(int least)
    {
        var s = least.ToString();
        var ways = new List<string>();
        // 35 becomes 3[5-9], then [4-9]\d, then \d\d\d.
        for (var i = s.Length - 1; i >= 0; i--)
        {
            var from = s[i] - '0' + (i == s.Length - 1 ? 0 : 1);
            if (from > 9) continue;
            ways.Add(s[..i] + (from == 9 ? "9" : from == 0 ? @"\d" : $"[{from}-9]") + string.Concat(Enumerable.Repeat(@"\d", s.Length - 1 - i)));
        }
        // 30 to 39 and 40 to 99 are one step.
        if (s.Length > 1 && s[1..].All(c => c == '0'))
            ways = new() { (s[0] == '9' ? "9" : $"[{s[0]}-9]") + string.Concat(Enumerable.Repeat(@"\d", s.Length - 1)) };
        ways.Add(string.Concat(Enumerable.Repeat(@"\d", s.Length + 1)));
        return $"({string.Join('|', ways)})";
    }
}
