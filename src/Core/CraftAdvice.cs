using System.Text.RegularExpressions;

namespace Poe2Multitool;

public enum CraftVerdict { Craft, Maybe, Skip }

/// <summary>
/// Whether an item is worth crafting on, why, and the orb that fits next. It goes by what the item shows: its open
/// slots, mod tiers, item level and base. The odds of each mod are not public, and neither is what a build needs.
/// </summary>
/// <param name="Next">The orb and what it would do. Empty when nothing is worth using.</param>
public sealed record CraftAdvice(CraftVerdict Verdict, List<string> Reasons, string Orb, string Next)
{
    /// <summary>These end up on nobody's wish list, whatever their tier.</summary>
    static readonly string[] Unwanted = { "Light Radius", "Attribute Requirements" };
    static readonly Regex Slots = new(@"^([+-]\d+) (Prefix|Suffix) Modifiers? allowed");
    static readonly HashSet<string> TwoSockets = new() { "Body Armours", "Bows", "Crossbows", "Quarterstaves", "Staves", "Talismans", "Traps", "Two Hand Maces", "Two Hand Swords", "Two Hand Axes" };

    public static bool IsGood(CopiedMod m) => m.Tier <= 2 && !Unwanted.Any(m.Text.Contains);

    static CraftAdvice Stop(string why) => new(CraftVerdict.Skip, new() { why }, "", "");

    /// <summary>Null when it is not gear that can be crafted.</summary>
    public static CraftAdvice? For(CopiedItem item, CraftBook book)
    {
        if (item.Class == "Jewels" && item.Rarity != "Unique") return new(CraftVerdict.Maybe, new() { "Jewel mods have no tiers, so it can't be judged from its text." }, "", "");
        if (!book.Knows(item.Base)) return null;
        bool Is(string state) => item.Lines.Contains(state);
        if (item.Rarity == "Unique") return Stop("Uniques have fixed mods.");
        if (Is("Corrupted") || Is("Twice Corrupted")) return Stop("It is corrupted, so orbs no longer work on it.");
        if (Is("Mirrored")) return Stop("It is mirrored, so it can't be changed.");
        if (Is("Sanctified")) return Stop("It is sanctified, so it can't be changed.");
        if (Is("Unidentified")) return new(CraftVerdict.Maybe, new() { "Its mods are still hidden." }, "Scroll of Wisdom", "Identify it, then copy it again.");
        if (item.Rarity is not ("Normal" or "Magic" or "Rare")) return null;
        if (item.Rarity != "Normal" && item.Mods.Count == 0) return new(CraftVerdict.Maybe, new() { "The game left out the mod tiers. Try Ctrl+Alt+C." }, "", "");

        var reasons = new List<string>();
        int all = item.Mods.Count, good = item.Mods.Count(IsGood), open = 0;
        if (item.Rarity != "Normal")
        {
            int Open(bool prefix)
            {
                var room = item.Rarity == "Rare" ? 3 : 1;
                foreach (var m in item.Lines.Select(l => Slots.Match(l)).Where(m => m.Success && m.Groups[2].Value == "Prefix" == prefix)) room += int.Parse(m.Groups[1].Value);
                return Math.Max(0, room - item.Mods.Count(m => m.IsPrefix == prefix));
            }
            int prefixes = Open(true), suffixes = Open(false);
            open = prefixes + suffixes;
            reasons.Add($"{good} of {Count(all, "mod")} {(good == 1 ? "is" : "are")} tier 1 or 2");
            reasons.Add(open == 0 ? "No open slots left" : "Open: " + string.Join(" and ", new[] { (prefixes, "prefix"), (suffixes, "suffix") }.Where(s => s.Item1 > 0).Select(s => Count(s.Item1, s.Item2))));
        }

        // 1 when nearly every mod can still reach its best tier, -1 when most can't.
        var height = 0;
        if (item.Level is { } level && book.TopLevels(item.Base) is { Count: > 0 } tops)
        {
            var reach = tops.Count(t => t <= level);
            height = reach >= tops.Count * 0.8 ? 1 : reach < tops.Count * 0.5 ? -1 : 0;
            reasons.Add(reach == tops.Count ? $"Item level {level}: every mod can reach its best tier" : $"Item level {level}: {reach} of {tops.Count} kinds of mod can reach their best tier (all from {tops.Max()})");
        }

        var rank = book.Rank(item.Base);
        var worth = rank switch { 'A' => 2, 'B' => 1, 'C' => 0, _ => book.HasRanks ? 0 : 1 };
        if (book.HasRanks) reasons.Add(rank is null ? "Your filter doesn't rank this base" : $"Your filter ranks this base {rank}");
        var usual = TwoSockets.Contains(item.Class) ? 2 : 1;
        var sockets = item.Details.GetValueOrDefault("Sockets", "").Count(c => c == 'S');
        if (sockets > usual) { worth++; reasons.Add($"{sockets} sockets, more than the usual {usual}"); }
        if (Regex.Match(item.Details.GetValueOrDefault("Quality", ""), @"\d+") is { Success: true } q && int.Parse(q.Value) > 20) { worth++; reasons.Add($"{q.Value}% quality, above the usual 20%"); }

        CraftAdvice Say(CraftVerdict v, string orb, string next) => v == CraftVerdict.Skip ? new(v, reasons, "", "") : new(v, reasons, orb, next);
        const CraftVerdict yes = CraftVerdict.Craft, maybe = CraftVerdict.Maybe, no = CraftVerdict.Skip;
        switch (item.Rarity)
        {
            case "Normal":
                return Say(height < 0 || worth == 0 ? no : worth >= 2 && height > 0 ? yes : maybe, "Orb of Transmutation", "Makes it magic with 1 mod. Then an Orb of Augmentation adds a second.");
            case "Magic" when open > 0:
                return Say(good > 0 ? height > 0 && worth > 0 ? yes : maybe : height >= 0 && worth > 0 ? maybe : no, "Orb of Augmentation", "Adds a mod to the open slot.");
            case "Magic" when good == 0:
                return Say(height >= 0 && worth >= 2 ? maybe : no, "Orb of Alchemy", $"Makes it rare with 4 new mods. The {Count(all, "mod")} it has now {(all == 1 ? "is" : "are")} lost.");
            case "Magic":
                return Say(good == all && height >= 0 ? yes : height < 0 && worth == 0 ? no : maybe, "Regal Orb", $"Makes it rare: keeps {(all == 1 ? "its mod" : "its mods")} and adds one.");
        }
        if (open > 0)
        {
            // A mod that is not good takes up a slot, so it needs a good one to make up for it.
            var v = good >= 2 ? good * 2 >= all && height >= 0 && (worth > 0 || good > 2) ? yes : maybe : good == 1 && all <= 2 ? maybe : no;
            return Say(v, "Exalted Orb", open == 1 ? "Adds a random mod to the last open slot." : "Adds a random mod to an open slot.");
        }
        if (good == all) return Say(maybe, "Divine Orb", "Every mod is already good. This only rerolls their numbers.");
        return Say(good >= 3 ? maybe : no, "Chaos Orb", $"Risky: it swaps a random mod, and {good} of the {all} are good ones.");
    }

    static string Count(int n, string what) => $"{n} {what}{(n == 1 ? "" : what.EndsWith('x') ? "es" : "s")}";
}
