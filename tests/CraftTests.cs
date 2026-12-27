using System.Text.Json;
using Poe2Multitool;
using Xunit;

public class CraftTests
{
    const string Filter = "Show # %D7 $type->ut->rare $tier->j5a !x\n\tRarity Rare\n\tBaseType == \"Prismatic Ring\"\n\tSetFontSize 45\n\n#Show # %D5 $type->ut->rare $tier->j5b !x\n#\tRarity Rare\n#\tBaseType == \"Sapphire Ring\"\n\nShow # %D5 $type->ut->rare $tier->j5c !x\n\tRarity Rare\n\tBaseType == \"Iron Ring\"\n";
    static string Base(string id, string name, string kind = "Ring", string domain = "item") => $"\"{id}\":{{\"name\":\"{name}\",\"item_class\":\"{kind}\",\"domain\":\"{domain}\",\"tags\":[\"ring\",\"default\"]}}";
    static string Mod(string id, string group, int level, string weights, string type = "prefix") => $"\"{id}\":{{\"domain\":\"item\",\"generation_type\":\"{type}\",\"groups\":[\"{group}\"],\"required_level\":{level},\"spawn_weights\":[{weights}]}}";
    const string Yes = "{\"tag\":\"ring\",\"weight\":1},{\"tag\":\"default\",\"weight\":0}", No = "{\"tag\":\"ring\",\"weight\":0},{\"tag\":\"default\",\"weight\":1}";

    static CraftBook Book(string filter = Filter)
    {
        var bases = "{" + string.Join(',', Base("a", "Prismatic Ring"), Base("b", "Sapphire Ring"), Base("c", "Iron Ring"), Base("d", "Ruby", "Jewel", "misc"), Base("e", "Random Ring", "HiddenItem"), Base("f", "Runeforged Prismatic Ring"), Base("g", "Plain Gloves", "Gloves"), Base("h", "Plain Boots", "Boots"), Base("i", "Plain Bow", "Bow"), Base("j", "Plain Wand", "Wand")) + "}";
        var mods = "{" + string.Join(',', Mod("1", "Life", 10, Yes), Mod("2", "Life", 60, Yes), Mod("3", "Fire", 82, Yes, "suffix"), Mod("4", "Mana", 50, Yes), Mod("5", "Bow", 90, No)) + "}";
        return new(CraftBook.Compact(JsonDocument.Parse(bases).RootElement, JsonDocument.Parse(mods).RootElement), FilterEditor.Read(filter));
    }

    // P for prefixes and S for suffixes, then the tier.
    static readonly Dictionary<string, string> Texts = new()
    {
        ["life"] = "P+119(100-119) to maximum Life", ["mana"] = "P+80(80-89) to maximum Mana", ["armour"] = "P40(40-45)% increased Armour", ["move"] = "P35% increased Movement Speed",
        ["phys"] = "PAdds 9(8-10) to 15(13-16) Physical Damage to Attacks", ["fire"] = "PAdds 19(17-20) to 30(28-33) Fire damage to Attacks", ["cold"] = "PAdds 15(14-17) to 25(23-26) Cold damage to Attacks",
        ["fr"] = "S+45(41-45)% to Fire Resistance", ["cr"] = "S+45(41-45)% to Cold Resistance", ["lr"] = "S+45(41-45)% to Lightning Resistance", ["as"] = "S16(14-16)% increased Attack Speed",
        ["acc"] = "P+300(236-346) to Accuracy Rating", ["light"] = "S15% increased Light Radius", ["req"] = "S35% reduced Attribute Requirements", ["kill"] = "SGain 20 Life per enemy killed", ["stun"] = "S+200 to Stun Threshold",
        ["localphys"] = "P170(155-169)% increased Physical Damage", ["spell"] = "P90% more Spell Damage"
    };

    static CraftAdvice? For(string rarity, string item, int level, string mods = "", string end = "", string details = "", string kind = "Rings", string made = "")
    {
        var lines = mods.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(m => m.Split(':')).Select(m => (Text: Texts[m[0]], Tier: m[1], Made: m.Length > 2 ? m[2] + " " : ""))
            .Select(m => $"{{ {m.Made}{(m.Text[0] == 'P' ? "Prefix" : "Suffix")} Modifier \"X\" (Tier: {m.Tier}) \u2014 Life }}\n{m.Text[1..]}");
        var name = rarity == "Rare" ? "Doom Loop\n" + item : item;
        var text = $"Item Class: {kind}\nRarity: {rarity}\n{name}\n--------\n{details}Item Level: {level}\n--------\n{string.Join('\n', lines)}" + (end == "" ? "" : "\n--------\n" + end);
        var book = Book(Filter.Replace("\"Prismatic Ring\"", "\"Prismatic Ring\" \"Plain Gloves\" \"Plain Boots\" \"Plain Bow\" \"Plain Wand\""));
        return CraftAdvice.For(CopiedItem.Read(text.Replace("\n", "\r\n"), book.Bases)!, book);
    }

    [Theory]
    // Normal: the base and the item level are all there is.
    [InlineData("Normal", "Prismatic Ring", 82, "", CraftVerdict.Craft, "Orb of Transmutation")]
    [InlineData("Normal", "Superior Prismatic Ring", 82, "", CraftVerdict.Craft, "Orb of Transmutation")]
    [InlineData("Normal", "Runeforged Prismatic Ring", 82, "", CraftVerdict.Craft, "Orb of Transmutation")]
    [InlineData("Normal", "Sapphire Ring", 82, "", CraftVerdict.Maybe, "Orb of Transmutation")]
    [InlineData("Normal", "Iron Ring", 82, "", CraftVerdict.Skip, "")]
    [InlineData("Normal", "Prismatic Ring", 20, "", CraftVerdict.Skip, "")]
    // Magic: fill the slot, keep good mods with an essence or a Regal, start over with an Alchemy.
    [InlineData("Magic", "Glowing Sapphire Ring of Fire", 82, "life:1", CraftVerdict.Craft, "Orb of Augmentation")]
    [InlineData("Magic", "Sapphire Ring", 82, "life:7", CraftVerdict.Maybe, "Orb of Augmentation")]
    [InlineData("Magic", "Sapphire Ring", 82, "life:1 fr:2", CraftVerdict.Craft, "Greater Essence of Thawing")]
    [InlineData("Magic", "Sapphire Ring", 82, "life:1 light:1", CraftVerdict.Maybe, "Greater Essence of Insulation")]
    [InlineData("Magic", "Prismatic Ring", 82, "life:9 light:1", CraftVerdict.Maybe, "Orb of Alchemy")]
    [InlineData("Magic", "Sapphire Ring", 82, "life:9 light:1", CraftVerdict.Skip, "")]
    // Rare with room: a bone. High tiers that do nothing for each other are not worth it.
    [InlineData("Rare", "Sapphire Ring", 82, "life:1 fr:2 light:1", CraftVerdict.Craft, "Preserved Collarbone")]
    [InlineData("Rare", "Sapphire Ring", 20, "life:1 fr:2 light:1", CraftVerdict.Maybe, "Gnawed Collarbone")]
    [InlineData("Rare", "Prismatic Ring", 82, "life:1 fr:1:Desecrated", CraftVerdict.Craft, "Exalted Orb")]
    [InlineData("Rare", "Prismatic Ring", 82, "light:1 req:1 kill:1", CraftVerdict.Skip, "")]
    // Rare and full: swap a mod that does not fit, on the side where it is safest.
    [InlineData("Rare", "Prismatic Ring", 82, "life:1 mana:1 acc:9 fr:1 cr:1 light:1", CraftVerdict.Maybe, "Chaos Orb")]
    [InlineData("Rare", "Prismatic Ring", 82, "life:1 mana:1 armour:1 fr:1 cr:1 lr:1", CraftVerdict.Maybe, "Divine Orb")]
    public void JudgesAnItem(string rarity, string item, int level, string mods, CraftVerdict verdict, string orb)
    {
        var a = For(rarity, item, level, mods)!;
        Assert.Equal((verdict, orb), (a.Verdict, a.Use));
        Assert.Equal(orb == "", a.Next == "");
    }

    static CraftAdvice Gear(string kind, string mods, int level = 82) => For("Rare", "Plain " + kind, level, mods, kind: kind + (kind.EndsWith('s') ? "" : "s"))!;

    [Fact]
    public void ThreeAddedDamagesMakeAttackGloves()
    {
        var a = Gear("Gloves", "phys:2 fire:2 cold:3 fr:4");
        Assert.Equal((CraftVerdict.Craft, "Preserved Rib"), (a.Verdict, a.Use));
        Assert.Equal("Best as attack gloves: added attack damage x3", a.Reasons[0]);
        Assert.Equal(3, a.Fits.Count);
        Assert.StartsWith("Exalted Orb", a.Or);
    }

    [Fact]
    public void BootsNeedMovementSpeed()
    {
        var good = Gear("Boots", "move:1 life:2 fr:1 cr:3");
        Assert.Equal((CraftVerdict.Craft, "Best as boots: movement speed, life, resistances x2"), (good.Verdict, good.Reasons[0]));

        // An essence can still add it, and the omen keeps the good suffixes.
        var slow = Gear("Boots", "life:1 armour:1 mana:9 fr:1 cr:1 lr:1");
        Assert.Contains("It needs movement speed", slow.Reasons);
        Assert.Equal("Essence of Hysteria", slow.Use);
        Assert.Contains("30% increased Movement Speed", slow.Next);
        Assert.Equal("Omen of Sinistral Crystallisation: it only takes a prefix, and 1 of the 3 is no loss.", slow.Omen);
        Assert.NotEqual(CraftVerdict.Craft, Gear("Boots", "life:1 armour:1 fr:1 cr:1").Verdict);
    }

    [Fact]
    public void AnAlloyReplacesAModThatDoesNotFit()
    {
        var a = Gear("Gloves", "phys:1 fire:1 life:9 as:1 fr:1 cr:1");
        Assert.Equal("Prismatic Alloy", a.Use);
        // It holds only one mod from an essence or alloy.
        Assert.Equal("Chaos Orb", Gear("Gloves", "phys:1 fire:1 life:9 as:1 fr:1 cr:1:Crafted").Use);
        // A fractured mod can't be the one that goes.
        Assert.NotEqual("Prismatic Alloy", Gear("Gloves", "phys:1 fire:1 life:9:Fractured as:1 fr:1 cr:1").Use);
    }

    [Theory]
    // Room on both sides: point it at the side that is still missing something.
    [InlineData("Gloves", "phys:2 fire:2 fr:2", "Preserved Rib", "Omen of Sinistral Necromancy: it only adds a prefix, the side for added attack damage.")]
    [InlineData("Boots", "move:1 life:2 armour:1 fr:1", "Preserved Rib", "Omen of Abyssal Echoes: you can reroll the 3 choices once.")]
    [InlineData("Gloves", "phys:2 fire:2 fr:2:Desecrated", "Exalted Orb", "Omen of Sinistral Exaltation: it only adds a prefix, the side for added attack damage.")]
    [InlineData("Gloves", "phys:2 fire:2 cold:2 fr:2:Desecrated", "Exalted Orb", "Omen of Greater Exaltation: it adds two mods at once.")]
    // A desecrated mod that does not fit can be taken off for sure.
    [InlineData("Gloves", "phys:2 fire:2 light:1:Desecrated", "Orb of Annulment", "Omen of Light: it only removes the desecrated mod.")]
    [InlineData("Gloves", "phys:1 fire:1 life:9 as:1 fr:1 cr:1:Crafted", "Chaos Orb", "Omen of Sinistral Erasure: it only takes a prefix, and 1 of the 3 is no loss.")]
    [InlineData("Gloves", "phys:1 fire:1 cold:1 as:1 fr:1 cr:1", "Divine Orb", "")]
    public void AnOmenHelpsTheNextStep(string kind, string mods, string use, string omen)
    {
        var a = Gear(kind, mods);
        Assert.Equal((use, omen), (a.Use, a.Omen));
    }

    /// <summary>A mod is only ever aimed for on the side the game has it.</summary>
    [Fact]
    public void EssencesAgreeOnTheSide()
    {
        foreach (var w in CraftWay.All.Where(w => !w.Name.Contains("Alloy")))
            foreach (var t in w.Classes.SelectMany(c => GearPlan.For(c)).SelectMany(p => p.Key.Concat(p.Also)).Where(t => t.IsPrefix is not null && t.Text.IsMatch(w.Mod)))
                Assert.True(t.IsPrefix == w.IsPrefix, $"{w.Name}: {w.Mod} as {t.Name}");
    }

    [Fact]
    public void StepsShowWhatTheyCost()
    {
        PricedItem Of(string name, double price) => new(name, name, "", false, price, 100);
        var items = new[] { Of("Exalted Orb", 1), Of("Chaos Orb", 10), Of("Divine Orb", 250), Of("Preserved Rib", 20), Of("Omen of Light", 500) };
        var costs = new CraftCosts(items, new Coins(250, 10));
        Assert.Equal(("2 Chaos", "2 Divine", "1 Exalted"), (costs.Of("Preserved Rib"), costs.Of("Omen of Light: it only removes the desecrated mod."), costs.Of("Exalted Orb: adds a mod.")));
        Assert.Equal("2.1 Divine", costs.Total("Preserved Rib", "Omen of Light: x"));
        Assert.Equal(("No price", ""), (costs.Of("Swift Alloy"), costs.Total("Swift Alloy", "Omen of Light: x")));
    }

    [Fact]
    public void BonesFollowTheGear()
    {
        Assert.Equal("Preserved Jawbone", CraftWay.Bone("Bows", 80));
        Assert.Equal("Gnawed Rib", CraftWay.Bone("Boots", 64));
        Assert.Equal("Preserved Collarbone", CraftWay.Bone("Belts", null));
    }

    /// <summary>Every mod in the table must be one that some plan for that gear wants, or it would never be used.</summary>
    [Fact]
    public void EveryEssenceAndAlloyHasAPlan()
    {
        foreach (var w in CraftWay.All)
            foreach (var c in w.Classes)
                Assert.True(GearPlan.For(c).Any(p => p.Key.Concat(p.Also).Any(t => t.Text.IsMatch(w.Mod))), $"{w.Name} on {c}: {w.Mod}");
    }

    [Fact]
    public void SaysWhy() => Assert.Equal(new[] { "Best as a defensive ring: life, resistances", "Would go well with: resistances, armour, evasion or energy shield, attributes", "Open: 2 prefixes and 1 suffix", "Item level 60: 2 of 3 kinds of mod can reach their best tier (all from 82)", "Your filter ranks this base A" },
        For("Rare", "Prismatic Ring", 60, "life:1 fr:2 light:5")!.Reasons);

    [Theory]
    [InlineData("Corrupted")]
    [InlineData("Mirrored")]
    [InlineData("Sanctified")]
    public void AnItemThatCannotChangeIsSkipped(string state) => Assert.Equal((CraftVerdict.Skip, ""), (For("Rare", "Prismatic Ring", 82, "life:1 fr:1", state)!.Verdict, For("Rare", "Prismatic Ring", 82, "life:1 fr:1", state)!.Use));

    [Fact]
    public void AHiddenOrPlainCopyIsNotJudged()
    {
        Assert.Equal("Scroll of Wisdom", For("Rare", "Prismatic Ring", 82, "", "Unidentified")!.Use);
        Assert.Contains("Ctrl+Alt+C", For("Rare", "Prismatic Ring", 82, "", "+90 to maximum Life")!.Reasons.Single());
        Assert.Equal(CraftVerdict.Skip, For("Unique", "Prismatic Ring", 82)!.Verdict);
        Assert.Null(For("Currency", "Chaos Orb", 0));
    }

    [Fact]
    public void ExtraSocketsAndQualityMakeABaseWorthMore()
    {
        Assert.Equal(CraftVerdict.Maybe, For("Normal", "Iron Ring", 82, details: "Sockets: S S\n")!.Verdict);
        Assert.Equal(CraftVerdict.Skip, For("Normal", "Iron Ring", 82, details: "Sockets: S\nQuality: +20% (augmented)\n")!.Verdict);
        Assert.Equal(CraftVerdict.Craft, For("Normal", "Iron Ring", 82, details: "Quality: +27%\nSockets: S S\n")!.Verdict);
    }

    [Fact]
    public void SomeBasesHaveMoreOrFewerSlots() =>
        Assert.Contains("Open: 3 prefixes and 1 suffix", For("Rare", "Prismatic Ring", 82, "life:1 fr:2", "+1 Prefix Modifier allowed\n-1 Suffix Modifier allowed")!.Reasons);

    [Fact]
    public void ReadsTheDetailedCopy()
    {
        var i = CopiedItem.Read("Item Class: Rings\r\nRarity: Rare\r\nDoom Loop\r\nPrismatic Ring\r\n--------\r\nItem Level: 82\r\n--------\r\n{ Implicit Modifier }\r\n+8(7-10)% to all Elemental Resistances (implicit)\r\n--------\r\n{ Fractured Prefix Modifier \"A\" (Tier: 2) \u2014 Damage }\r\n78(75-79)% increased Physical Damage (fractured)\r\n+175(175-200) to Accuracy Rating (fractured)\r\n{ Suffix Modifier \"of Infamy\" }\r\n25(23-25)% increased Attack Speed", Book().Bases)!;
        Assert.Equal(new CopiedMod[] { new(true, "78% increased Physical Damage, +175 to Accuracy Rating", 2, "Fractured"), new(false, "25% increased Attack Speed", null) }, i.Mods);
        Assert.Null(CopiedItem.Read("hello", Book().Bases));
        Assert.Null(CopiedItem.Read("", Book().Bases));
    }

    [Fact]
    public void WithoutRanksTheBaseDoesNotCountAgainstIt()
    {
        var book = Book("Show\n\tRarity Rare\n");
        var a = CraftAdvice.For(CopiedItem.Read("Item Class: Rings\nRarity: Normal\nIron Ring\n--------\nItem Level: 82", book.Bases)!, book)!;
        Assert.Equal(CraftVerdict.Maybe, a.Verdict);
        Assert.DoesNotContain(a.Reasons, r => r.Contains("filter"));
    }
}
