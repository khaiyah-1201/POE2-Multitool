using System.Globalization;
using System.Text.RegularExpressions;

namespace Poe2Multitool;

/// <summary>An essence or alloy, and the mod it is sure to give on some gear.</summary>
/// <param name="Swaps">Used on a rare item, where it first removes a random mod. The others make a magic item rare.</param>
public sealed record CraftWay(string Name, bool Swaps, bool IsPrefix, string Mod, string[] Classes)
{
    static readonly string[] Shields = { "Shields", "Tower Shields", "Bucklers", "Crest Shields", "Targes" }, Jewellery = { "Rings", "Amulets", "Belts" },
        OneHand = { "One Hand Swords", "One Hand Axes", "One Hand Maces", "Spears", "Daggers", "Bows", "Flails" }, TwoHand = { "Two Hand Swords", "Two Hand Axes", "Two Hand Maces", "Quarterstaves", "Crossbows", "Talismans", "Traps" },
        Attack = OneHand.Concat(TwoHand).ToArray(), Resisting = Shields.Concat(Jewellery).Concat(new[] { "Helmets", "Body Armours", "Gloves", "Boots", "Foci" }).ToArray();

    static CraftWay Greater(string name, bool prefix, string mod, params string[] on) => new("Greater Essence of " + name, false, prefix, mod, on);
    static CraftWay Swap(string name, bool prefix, string mod, params string[] on) => new(name, true, prefix, mod, on);

    /// <summary>
    /// The game's data has these mods but not what gives them. That part is from the tables on poeoverlord.com, December 2026,
    /// and the values were checked against the game's data. Only what a plan can use is listed.
    /// </summary>
    public static readonly CraftWay[] All =
    {
        Greater("the Body", true, "+120-139 to maximum Life", Shields.Concat(new[] { "Belts", "Body Armours", "Helmets" }).ToArray()),
        Greater("the Body", true, "+100-119 to maximum Life", "Amulets", "Boots", "Gloves"),
        Greater("the Mind", true, "+90-104 to maximum Mana", "Rings", "Amulets"),
        Greater("Abrasion", true, "Adds 16-24 to 28-42 Physical Damage", OneHand), Greater("Abrasion", true, "Adds 21-32 to 36-54 Physical Damage", TwoHand),
        Greater("Flames", true, "Adds 35-44 to 56-71 Fire Damage", OneHand), Greater("Flames", true, "Adds 51-64 to 77-98 Fire Damage", TwoHand),
        Greater("Ice", true, "Adds 31-38 to 47-59 Cold Damage", OneHand), Greater("Ice", true, "Adds 42-53 to 64-81 Cold Damage", TwoHand),
        Greater("Electricity", true, "Adds 1-6 to 85-107 Lightning Damage", OneHand), Greater("Electricity", true, "Adds 1-8 to 117-149 Lightning Damage", TwoHand),
        Greater("Sorcery", true, "42-46% more Spell Damage", "Wands"), Greater("Sorcery", true, "18-19% more Spell Damage", "Foci"), Greater("Sorcery", true, "67-76% more Spell Damage", "Staves"),
        Greater("Haste", false, "23-25% increased Attack Speed", Attack.Except(new[] { "Bows", "Crossbows", "Traps" }).ToArray()), Greater("Haste", false, "14-16% increased Attack Speed", "Bows", "Crossbows", "Traps"),
        Greater("Seeking", false, "37-46% increased Critical Hit Chance", Attack), Greater("Seeking", false, "47-53% increased Critical Hit Chance for Spells", "Foci", "Wands"), Greater("Seeking", false, "70-79% increased Critical Hit Chance for Spells", "Staves"),
        Greater("Alacrity", false, "22-24% increased Cast Speed", "Foci", "Wands"), Greater("Alacrity", false, "34-37% increased Cast Speed", "Staves"),
        Greater("Command", true, "Allies in your Presence deal 75-89% increased Damage", "Sceptres"),
        Greater("Insulation", false, "+31-35% to Fire Resistance", Resisting), Greater("Thawing", false, "+31-35% to Cold Resistance", Resisting), Greater("Grounding", false, "+31-35% to Lightning Resistance", Resisting),
        Greater("Ruin", false, "+16-19% to Chaos Resistance", Resisting),

        Swap("Essence of Hysteria", true, "30% increased Movement Speed", "Boots"), Swap("Essence of Hysteria", false, "+1 to Level of all Minion Skills", "Helmets"),
        Swap("Essence of Hysteria", false, "25-29% increased Critical Damage Bonus", "Gloves"), Swap("Essence of Hysteria", true, "20-24% increased Block chance", Shields),
        Swap("Essence of Hysteria", true, "36-40% increased Damage with Bow Skills", "Quivers"),
        Swap("Perfect Essence of the Body", true, "8-10% increased maximum Life", "Body Armours"), Swap("Perfect Essence of the Mind", true, "4-6% increased maximum Mana", "Rings"),
        Swap("Perfect Essence of Enhancement", true, "20-30% increased Global Armour, Evasion and Energy Shield", "Amulets"),
        Swap("Perfect Essence of Battle", false, "+2 to Level of all Attack Skills", OneHand), Swap("Perfect Essence of Battle", false, "+3 to Level of all Attack Skills", TwoHand),
        Swap("Perfect Essence of Sorcery", true, "+2 to Level of all Spell Skills", "Wands"), Swap("Perfect Essence of Sorcery", true, "+3 to Level of all Spell Skills", "Staves"),
        Swap("Perfect Essence of Abrasion", true, "Gain 15-20% of Damage as Extra Physical Damage", OneHand), Swap("Perfect Essence of Abrasion", true, "Gain 25-33% of Damage as Extra Physical Damage", TwoHand),

        Swap("Swift Alloy", false, "7-9% increased Attack Speed", "Rings"), Swap("Prismatic Alloy", true, "Damage Penetrates 9-15% Elemental Resistances", "Gloves"),
        Swap("Mystic Alloy", false, "+10-15 to Spirit", "Boots"), Swap("Mystic Alloy", false, "Projectile Attacks have 25-35% chance to Chain", "Quivers"),
        Swap("Celestial Alloy", true, "+142-188 to maximum Mana and +1 to Level of all Spell Skills", "Staves", "Wands"),
        Swap("Transcendent Alloy", false, "39-47% increased Cast Speed and 11-16% of Elemental Damage as Extra Cold Damage", "Staves"), Swap("Transcendent Alloy", false, "26-31% increased Cast Speed and 7-11% of Elemental Damage as Extra Cold Damage", "Foci", "Wands")
    };

    static readonly Regex Amount = new(@"\d+(?:\.\d+)?(?:-(\d+(?:\.\d+)?))?");
    static string Shape(string mod) => Amount.Replace(mod, "#").Replace("+", "").ToLowerInvariant();
    static double[] Least(string mod) => Amount.Matches(mod).Select(m => double.Parse(m.Value.Split('-')[0], CultureInfo.InvariantCulture)).ToArray();

    /// <summary>The mod as it would look on the item, with the lowest numbers it can have.</summary>
    public CopiedMod Given() => new(IsPrefix, Amount.Replace(Mod, m => m.Value.Split('-')[0]), null, "Crafted");

    /// <summary>
    /// Whether an essence or alloy put this mod on the item, at least as good as the ones above give it. Some of those are
    /// only tier 4 to 6, but it would make no sense to suggest one and then call its mod too low.
    /// </summary>
    public static bool Gave(string itemClass, CopiedMod mod) => mod.Made == "Crafted" && All.Any(w => w.Classes.Contains(itemClass) && w.IsPrefix == mod.IsPrefix &&
        Shape(w.Mod) == Shape(mod.Text) && Least(mod.Text).Zip(Least(w.Mod)).All(n => n.First >= n.Second));

    /// <summary>The bone that desecrates this gear. Gnawed ones stop at item level 64.</summary>
    public static string Bone(string itemClass, int? level) => (level <= 64 ? "Gnawed " : "Preserved ") +
        (Jewellery.Contains(itemClass) ? "Collarbone" : Resisting.Contains(itemClass) ? "Rib" : "Jawbone");
}
