using System.Text.RegularExpressions;

namespace Poe2Multitool;

public enum CraftVerdict { Done, Craft, Maybe, Skip }

/// <summary>
/// Whether an item is worth crafting on, why, and what to use on it next. It goes by how well its mods work together
/// for that kind of gear, its open slots, item level and base. The odds of each mod are not public.
/// </summary>
/// <param name="Use">The orb, essence, bone or alloy. Empty when nothing is worth using.</param>
/// <param name="Next">What it would do.</param>
public sealed record CraftAdvice(CraftVerdict Verdict, List<string> Reasons, string Use, string Next)
{
    /// <summary>Another way to go on, if there is one.</summary>
    public string Or { get; init; } = "";
    /// <summary>The omen that makes the next step safer or more likely to fit, and how. Empty when none helps.</summary>
    public string Omen { get; init; } = "";
    /// <summary>The mods that work together.</summary>
    public IReadOnlyCollection<CopiedMod> Fits { get; init; } = Array.Empty<CopiedMod>();

    static readonly Regex Slots = new(@"^([+-]\d+) (Prefix|Suffix) Modifiers? allowed");
    static readonly HashSet<string> TwoSockets = new() { "Body Armours", "Bows", "Crossbows", "Quarterstaves", "Staves", "Talismans", "Traps", "Two Hand Maces", "Two Hand Swords", "Two Hand Axes" };

    static CraftAdvice Stop(string why) => new(CraftVerdict.Skip, new() { why }, "", "");

    /// <summary>Null when it is not gear that can be crafted.</summary>
    public static CraftAdvice? For(CopiedItem item, CraftBook book)
    {
        var advice = Judge(item, book);
        if (advice is null) return null;
        // These add a mod that can't be chosen freely. Say so beforehand when a useless one would end it.
        var after = advice.Use switch { "Orb of Augmentation" => "Magic", "Regal Orb" or "Exalted Orb" => "Rare", var bone when bone.EndsWith("bone") || bone.EndsWith(" Rib") => "Rare", _ => "" };
        if (after == "") return advice;
        var room = after == "Magic" ? 1 : 3;
        var spoils = new[] { true, false }.Where(side => item.Mods.Count(m => m.IsPrefix == side) < room)
            .Any(side => Judge(item with { Rarity = after, Mods = item.Mods.Append(new(side, "15% increased Light Radius", 9)).ToList() }, book)?.Verdict == CraftVerdict.Skip);
        return spoils ? advice with { Next = advice.Next + " If that one doesn't fit, stop there." } : advice;
    }

    static CraftAdvice? Judge(CopiedItem item, CraftBook book)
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
        var fit = PlanFit.Best(item.Class, item.Mods, book.Defences(item.Base));
        int all = item.Mods.Count, good = fit.Fits.Count, prefixes = 0, suffixes = 0;
        if (item.Rarity != "Normal")
        {
            int Open(bool prefix)
            {
                var room = item.Rarity == "Rare" ? 3 : 1;
                foreach (var m in item.Lines.Select(l => Slots.Match(l)).Where(m => m.Success && m.Groups[2].Value == "Prefix" == prefix)) room += int.Parse(m.Groups[1].Value);
                return Math.Max(0, room - item.Mods.Count(m => m.IsPrefix == prefix));
            }
            (prefixes, suffixes) = (Open(true), Open(false));
            reasons.Add(fit.Keys == 0 ? "Its mods don't make a useful set yet" : $"Best as {fit.Plan.Name}: {string.Join(", ", fit.Has())}");
            if (fit.Weak.Count > 0) reasons.Add($"{Count(fit.Weak.Count, "mod")} of the right kind, but too low a tier");
            if (fit.Weak.Any(m => m.Made == "Crafted")) reasons.Add("The essence gave a low tier. The Greater one gives a better mod");
            // A high tier that does nothing for the rest is easy to mistake for a good mod.
            if (fit.Keys > 0 && item.Mods.FirstOrDefault(m => m.Tier <= 2 && !fit.Fits.Contains(m)) is { } odd) reasons.Add($"High tier, but not part of the set: {odd.Text}");
            if (!fit.Usable) reasons.Add($"It needs {fit.Plan.MustHave!.Name}");
            else if (fit.Keys > 0 && (good < all || prefixes + suffixes > 0) && fit.Wishes.Take(3).Select(t => t.Name).ToList() is { Count: > 0 } wants) reasons.Add("Would go well with: " + string.Join(", ", wants));
            reasons.Add(prefixes + suffixes == 0 ? "No open slots left" : "Open: " + string.Join(" and ", new[] { (prefixes, "prefix"), (suffixes, "suffix") }.Where(s => s.Item1 > 0).Select(s => Count(s.Item1, s.Item2))));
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

        const CraftVerdict yes = CraftVerdict.Craft, maybe = CraftVerdict.Maybe, no = CraftVerdict.Skip;
        CraftAdvice Say(CraftVerdict v, string use, string next, string or = "", string omen = "") =>
            v == no ? new(v, reasons, "", "") { Fits = fit.Fits } : new(v, reasons, use, next) { Or = or, Omen = omen, Fits = fit.Fits };
        var open = prefixes + suffixes;

        // An item can't have the same mod twice, and holds one mod from an essence or alloy and one desecrated mod.
        bool New(CraftWay w) => w.Classes.Contains(item.Class) && !item.Mods.Any(m => Bare(m.Text) == Bare(w.Mod));
        bool crafted = item.Mods.Any(m => m.Made == "Crafted"), desecrated = item.Mods.Any(m => m.Made == "Desecrated");
        CraftWay? Way(bool swaps, Func<CraftWay, bool> can) => crafted ? null : fit.Missing.Select(t => CraftWay.All.FirstOrDefault(w => w.Swaps == swaps && t.Text.IsMatch(w.Mod) && New(w) && can(w))).FirstOrDefault(w => w is not null);

        static string Side(bool prefix) => prefix ? "Sinistral" : "Dextral";
        // With room on both sides, an omen can point the new mod at the side that matters most.
        string Aim(string omen)
        {
            if (prefixes == 0 || suffixes == 0 || fit.Keys == 0) return "";
            return fit.Wishes.FirstOrDefault(t => t.IsPrefix is not null) is { IsPrefix: { } side } want ? $"Omen of {Side(side)} {omen}: it only adds a {(side ? "prefix" : "suffix")}, the side for {want.Name}." : "";
        }

        switch (item.Rarity)
        {
            case "Normal":
                return Say(height < 0 || worth == 0 ? no : worth >= 2 && height > 0 ? yes : maybe, "Orb of Transmutation", "Makes it magic with 1 mod. Then an Orb of Augmentation adds a second.");
            case "Magic":
                // Its mod can make the item best as something else, where the mods it has no longer count.
                bool Lasts(CraftWay w) => Judge(item with { Rarity = "Rare", Mods = item.Mods.Append(w.Given()).ToList() }, book)?.Verdict != no;
                var essence = good > 0 ? Way(false, Lasts) : null;
                var sure = essence is null ? "" : $"Makes it rare, keeps its mods and always adds {essence.Mod}.";
                if (open > 0)
                    return Say(good > 0 ? height > 0 && worth > 0 && fit.Keys > 0 ? yes : maybe : height >= 0 && worth > 0 ? maybe : no, "Orb of Augmentation", "Adds a mod to the open slot.", essence is null ? "" : $"{essence.Name}: {char.ToLower(sure[0])}{sure[1..]}");
                if (good == 0) return Say(height >= 0 && worth >= 2 ? maybe : no, "Orb of Alchemy", $"Makes it rare with 4 new mods. The {Count(all, "mod")} it has now {(all == 1 ? "is" : "are")} lost.");
                var full = good == all && fit.Keys > 0 && height >= 0 ? yes : height < 0 && worth == 0 ? no : maybe;
                const string regal = "keeps its mods and adds a random one.";
                return essence is null ? Say(full, "Regal Orb", "Makes it rare: " + regal) : Say(full, essence.Name, sure, "Regal Orb: " + regal);
        }

        // An essence or alloy that swaps takes a mod away first. An omen limits that to one side, so it is worth it where the bad mods are.
        (CraftWay Way, bool Prefix, int Bad, int Of)? Swap()
        {
            (CraftWay, bool, int, int)? found = null;
            Way(true, w =>
            {
                var sides = new[] { w.IsPrefix, !w.IsPrefix }.Where(side => side == w.IsPrefix || (w.IsPrefix ? prefixes : suffixes) > 0).Select(side =>
                {
                    var on = item.Mods.Where(m => m.IsPrefix == side && m.Made != "Fractured").ToList();
                    return (Side: side, Bad: on.Count(m => !fit.Fits.Contains(m)), Of: on.Count);
                }).Where(s => s.Bad > 0).ToList();
                if (sides.Count == 0) return false;
                var best = sides.MaxBy(s => (double)s.Bad / s.Of);
                found = (w, best.Side, best.Bad, best.Of);
                return true;
            });
            return found;
        }
        // How a side looks to something that takes one of its mods at random.
        string Only(bool prefix, int bad, int of) => $"it only takes a {(prefix ? "prefix" : "suffix")}" + (bad == of ? ", and none of those are worth keeping." : $", and {bad} of the {of} {(bad == 1 ? "is" : "are")} no loss.");
        var swap = Swap();
        var (swapText, swapOmen) = swap is { } s ? ($"Swaps a mod for {s.Way.Mod}.", $"Omen of {Side(s.Prefix)} Crystallisation: {Only(s.Prefix, s.Bad, s.Of)}") : ("", "");
        var spoiled = item.Mods.Any(m => m.Made == "Desecrated" && !fit.Fits.Contains(m));
        CraftAdvice Clean(CraftVerdict v) => Say(Judge(item with { Mods = item.Mods.Where(m => m.Made != "Desecrated").ToList() }, book)?.Verdict == no ? no : v, "Orb of Annulment", "Only with the omen: it takes off the desecrated mod, which doesn't fit. Then you can desecrate it again.", omen: "Omen of Light: it only removes the desecrated mod.");

        if (open > 0)
        {
            // A mod that does not fit takes up a slot, so it needs a good one to make up for it.
            var v = fit.Keys >= 2 ? good * 2 >= all && height >= 0 && (worth > 0 || good > 2) ? yes : maybe : good >= 2 && good * 2 >= all || good == 1 && all <= 2 ? maybe : no;
            if (!fit.Usable && v == yes) v = maybe;
            const string exalted = "adds a random mod to an open slot.";
            if (!fit.Usable && swap is { } need) return Say(v, need.Way.Name, swapText, "Exalted Orb: " + exalted, swapOmen);
            if (spoiled) return Clean(v);
            var greater = open > 1 && good * 2 >= all ? "Omen of Greater Exaltation: it adds two mods at once." : "";
            if (desecrated) return Say(v, "Exalted Orb", "A" + exalted[1..], swap is { } x ? $"{x.Way.Name}: {char.ToLower(swapText[0])}{swapText[1..]}" : "", Aim("Exaltation") is { Length: > 0 } aim ? aim : greater);
            return Say(v, CraftWay.Bone(item.Class, item.Level), "Adds a desecrated mod to an open slot. You choose it from 3 at the Well of Souls.", "Exalted Orb: " + exalted,
                Aim("Necromancy") is { Length: > 0 } side ? side : "Omen of Abyssal Echoes: you can reroll the 3 choices once.");
        }
        if (good == all) return Say(fit.Keys >= 3 ? CraftVerdict.Done : maybe, "Divine Orb", "Every mod already fits. This only rerolls their numbers.");
        var left = good >= 3 ? maybe : no;
        if (spoiled) return Clean(left);
        if (swap is { } full6) return Say(fit.Keys >= 2 && good >= 4 && full6.Bad * 2 >= full6.Of && height >= 0 ? yes : left, full6.Way.Name, swapText, omen: swapOmen);
        var worst = new[] { true, false }.Select(side => (Side: side, On: item.Mods.Where(m => m.IsPrefix == side && m.Made != "Fractured").ToList())).Select(x => (x.Side, Bad: x.On.Count(m => !fit.Fits.Contains(m)), Of: x.On.Count))
            .Where(x => x.Bad > 0).OrderByDescending(x => (double)x.Bad / x.Of).FirstOrDefault();
        return Say(left, "Chaos Orb", $"Risky: it swaps a random mod, and {good} of the {all} are worth keeping.", omen: worst.Of == 0 ? "" : $"Omen of {Side(worst.Side)} Erasure: {Only(worst.Side, worst.Bad, worst.Of)}");
    }

    static string Bare(string mod) => Regex.Replace(mod, @"[\d.+-]+", "").Trim();
    static string Count(int n, string what) => $"{n} {what}{(n == 1 ? "" : what.EndsWith('x') ? "es" : "s")}";
}
