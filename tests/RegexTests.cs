using System.Text.Json;
using System.Text.RegularExpressions;
using Poe2Multitool;
using Xunit;

public class RegexTests
{
    const string Mods = """
        {"a":{"domain":"area","generation_type":"prefix","name":"Profane","text":"Monsters deal (15-19)% of [Damage|Damage] as Extra Chaos\n15% more Waystones found in Area\n15% more Rarity of Items found in this Area","spawn_weights":[{"tag":"map_key_high","weight":1}]},
         "b":{"domain":"area","generation_type":"prefix","name":"Burning","text":"Monsters deal (15-19)% of Damage as Extra Fire\n15% more Waystones found in Area\nMonsters have 13% more Effectiveness","spawn_weights":[{"tag":"default","weight":1}]},
         "c":{"domain":"area","generation_type":"suffix","name":"of Exposure","text":"-(4-3)% maximum Player Resistances\n25% more Waystones found in Area\n10% more Pack size","spawn_weights":[{"tag":"default","weight":1}]},
         "d":{"domain":"area","generation_type":"prefix","name":"Old","text":"Monsters fire 2 additional Projectiles\n9% more Pack size","spawn_weights":[{"tag":"low_tier_map","weight":0}]},
         "e":{"domain":"tablet","generation_type":"prefix","name":"Strong","text":"Monsters have (10-15)% increased Effectiveness","spawn_weights":[{"tag":"default","weight":1}]},
         "f":{"domain":"tablet","generation_type":"suffix","name":"Pits","text":"Abyssal Monsters have 5% increased Effectiveness for each closed Pit, up to 20%","spawn_weights":[{"tag":"tower_augment_abyss","weight":1},{"tag":"default","weight":0}]},
         "g":{"domain":"item","generation_type":"suffix","name":"of Life","text":"+5 to maximum Life","spawn_weights":[]}}
        """;

    static RegexBook Book() => new(string.Join('\n', RegexBook.Compact(JsonDocument.Parse(Mods).RootElement)));

    const string Chaos = "Monsters deal #% of Damage as Extra Chaos", Fire = "Monsters deal #% of Damage as Extra Fire", Res = "-#% maximum Player Resistances";

    static string Waystone(int tier, int rarity, params string[] mods) =>
        $"Rarity: Rare\nTwisted Vector\nWaystone (Tier {tier})\nMonster Level: 78\nRevives Available: 2\nItem Rarity: +{rarity}%\nPack Size: +9%\nMonster Rarity: +23%\nWaystone Drop Chance: +95%\nItem Level: 82\n{string.Join('\n', mods)}\nCan be used in a Map Device, allowing you to enter a Map. Waystones can only be used once.";

    /// <summary>Searches as the game does: every quoted part has to match, and ! turns a part around.</summary>
    public static bool Finds(string search, string item) => Regex.Matches(search, "\"([^\"]+)\"").Select(m => m.Groups[1].Value)
        .All(p => p[0] == '!' ? !Matches(p[1..], item) : Matches(p, item));
    static bool Matches(string pattern, string item) => item.Split('\n').Any(l => Regex.IsMatch(l, pattern, RegexOptions.IgnoreCase));

    [Fact]
    public void AtLeastMatchesExactlyThoseNumbers()
    {
        for (var least = 1; least <= 130; least++)
        {
            var r = new Regex($"tier {RegexBook.AtLeast(least)}\\)");
            for (var n = 0; n <= 999; n++)
                if (n < Math.Pow(10, least.ToString().Length + 1)) Assert.True(r.IsMatch($"tier {n})") == n >= least, $"{n} for at least {least}: {r}");
        }
    }

    [Fact]
    public void OffersWhatCanDropWithoutItsRewards()
    {
        var names = Book().Options(RegexBook.Waystones).Where(o => !o.IsProperty).Select(o => o.Name).ToList();
        Assert.Equal(new[] { Res, Chaos, Fire }.OrderBy(x => x), names.OrderBy(x => x));
        Assert.False(new RegexBook().HasMods);
        Assert.NotEmpty(new RegexBook().Options(RegexBook.Gear));
    }

    [Fact]
    public void WantsAvoidsAndNumbersWorkTogether()
    {
        var pick = new RegexPick { Want = { Chaos }, Avoid = { Res }, AtLeast = { ["Waystone tier"] = 15, ["Item rarity %"] = 30 } };
        var s = Book().Build(RegexBook.Waystones, pick);
        const string chaos = "Monsters deal 17% of Damage as Extra Chaos", res = "-3% maximum Player Resistances";
        Assert.True(Finds(s, Waystone(15, 52, chaos)), s);
        Assert.False(Finds(s, Waystone(15, 52, chaos, res)));
        Assert.False(Finds(s, Waystone(14, 52, chaos)));
        Assert.False(Finds(s, Waystone(15, 29, chaos)));
        Assert.False(Finds(s, Waystone(15, 52, "Monsters deal 17% of Damage as Extra Fire")));
        pick.HideCorrupted = true;
        Assert.False(Finds(Book().Build(RegexBook.Waystones, pick), Waystone(15, 52, chaos) + "\nCorrupted"));
    }

    [Fact]
    public void AnyOrAll()
    {
        var item = Waystone(15, 20, "Monsters deal 17% of Damage as Extra Fire");
        Assert.True(Finds(Book().Build(RegexBook.Waystones, new() { Want = { Chaos, Fire } }), item));
        Assert.False(Finds(Book().Build(RegexBook.Waystones, new() { Want = { Chaos, Fire }, All = true }), item));
        Assert.Equal("", Book().Build(RegexBook.Waystones, new()));
    }

    [Fact]
    public void AModInsideALongerOneIsStillToldApart()
    {
        var s = Book().Build(RegexBook.Tablets, new() { Want = { "Monsters have #% increased Effectiveness" } });
        Assert.True(Finds(s, "Monsters have 12% increased Effectiveness"), s);
        Assert.False(Finds(s, "Abyssal Monsters have 5% increased Effectiveness for each closed Pit, up to 20%"), s);
    }

    [Fact]
    public void TabletsAreSplitByContent()
    {
        const string own = "Abyssal Monsters have #% increased Effectiveness for each closed Pit, up to #%", general = "Monsters have #% increased Effectiveness";
        var b = Book();
        Assert.Equal(new[] { (own, false), (general, true) }, b.Options("Abyss").Select(o => (o.Name, o.IsShared)));
        Assert.Equal(new[] { general }, b.Options("Irradiated").Select(o => o.Name));
        Assert.Equal(new[] { general }, b.Options(RegexBook.Tablets).Select(o => o.Name));

        var s = b.Build("Abyss", new() { Want = { general } });
        const string mods = "\nMonsters have 12% increased Effectiveness";
        Assert.True(Finds(s, "Abyss Tablet\nAdds Abysses to a Map" + mods), s);
        Assert.False(Finds(s, "Ritual Tablet\nAdds Ritual Altars to a Map" + mods), s);
        Assert.False(Finds(s, "Abyss Tablet\nAdds Abysses to a Map"), s);
        Assert.Equal("\"ritual tablet\"", b.Build("Ritual", new()));
    }

    [Fact]
    public void DataFromBeforeTheSplitIsReadAgain()
    {
        Assert.False(RegexBook.IsIn("B\tx\ty\nR\tTablets\t+\tPits\tAbyssal Monsters"));
        Assert.True(RegexBook.IsIn("B\tx\ty\nR\tAbyss\t+\tPits\tAbyssal Monsters"));
    }

    [Fact]
    public void GearNumbersAreOptional()
    {
        var b = new RegexBook();
        var s = b.Build(RegexBook.Gear, new() { Want = { "Movement speed %", "Fire resistance %" }, AtLeast = { ["Movement speed %"] = 25 } });
        Assert.True(Finds(s, "30% increased Movement Speed"), s);
        Assert.False(Finds(s, "20% increased Movement Speed"), s);
        Assert.True(Finds(s, "+8% to Fire Resistance"), s);
    }
}
