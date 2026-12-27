using System.Text.Json;
using Poe2Multitool;
using Xunit;

public class CraftTests
{
    const string Filter = "Show # %D7 $type->ut->rare $tier->j5a !x\n\tRarity Rare\n\tBaseType == \"Prismatic Ring\"\n\tSetFontSize 45\n\n#Show # %D5 $type->ut->rare $tier->j5b !x\n#\tRarity Rare\n#\tBaseType == \"Sapphire Ring\"\n\nShow # %D5 $type->ut->rare $tier->j5c !x\n\tRarity Rare\n\tBaseType == \"Iron Ring\"\n";
    static string Base(string id, string name, string kind = "Ring", string domain = "item", string tag = "") => $"\"{id}\":{{\"name\":\"{name}\",\"item_class\":\"{kind}\",\"domain\":\"{domain}\",\"tags\":[{(tag == "" ? "" : $"\"{tag}\",")}\"ring\",\"default\"]}}";
    static string Mod(string id, string group, int level, string weights, string type = "prefix") => $"\"{id}\":{{\"domain\":\"item\",\"generation_type\":\"{type}\",\"groups\":[\"{group}\"],\"required_level\":{level},\"spawn_weights\":[{weights}]}}";
    const string Yes = "{\"tag\":\"ring\",\"weight\":1},{\"tag\":\"default\",\"weight\":0}", No = "{\"tag\":\"ring\",\"weight\":0},{\"tag\":\"default\",\"weight\":1}";

    static CraftBook Book(string filter = Filter)
    {
        var bases = "{" + string.Join(',', Base("a", "Prismatic Ring"), Base("b", "Sapphire Ring"), Base("c", "Iron Ring"), Base("d", "Ruby", "Jewel", "misc"), Base("e", "Random Ring", "HiddenItem"), Base("f", "Runeforged Prismatic Ring"), Base("g", "Plain Gloves", "Gloves"), Base("h", "Plain Boots", "Boots"), Base("i", "Plain Bow", "Bow"), Base("j", "Plain Wand", "Wand"), Base("k", "Silk Robe", "Body Armour", tag: "int_armour"), Base("l", "Silk Boots", "Boots", tag: "int_armour"), Base("m", "Iron Plate", "Body Armour", tag: "str_armour"), Base("n", "Mixed Coat", "Body Armour", tag: "dex_int_armour")) + "}";
        var mods = "{" + string.Join(',', Mod("1", "Life", 10, Yes), Mod("2", "Life", 60, Yes), Mod("3", "Fire", 82, Yes, "suffix"), Mod("4", "Mana", 50, Yes), Mod("5", "Bow", 90, No)) + "}";
        return new(CraftBook.Compact(JsonDocument.Parse(bases).RootElement, JsonDocument.Parse(mods).RootElement), FilterEditor.Read(filter));
    }

    // P for prefixes and S for suffixes, then the tier.
    static readonly Dictionary<string, string> Texts = new()
    {
        ["life"] = "P+119(100-119) to maximum Life", ["mana"] = "P+80(80-89) to maximum Mana", ["armour"] = "P40(40-45)% increased Armour", ["move"] = "P35% increased Movement Speed",
        ["es"] = "P+90(85-91) to maximum Energy Shield", ["es%"] = "P100(92-100)% increased Energy Shield", ["eshyb"] = "P40(39-42)% increased Energy Shield, +25 to maximum Energy Shield", ["phys"] = "PAdds 9(8-10) to 15(13-16) Physical Damage to Attacks", ["fire"] = "PAdds 19(17-20) to 30(28-33) Fire damage to Attacks", ["cold"] = "PAdds 15(14-17) to 25(23-26) Cold damage to Attacks",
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
        var book = Book(Filter.Replace("\"Prismatic Ring\"", "\"Prismatic Ring\" \"Plain Gloves\" \"Plain Boots\" \"Plain Bow\" \"Plain Wand\" \"Silk Robe\" \"Silk Boots\" \"Iron Plate\" \"Mixed Coat\""));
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
    [InlineData("Rare", "Prismatic Ring", 82, "life:1 mana:1 armour:1 fr:1 cr:1 lr:1", CraftVerdict.Done, "Divine Orb")]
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

    static CraftAdvice Worn(string item, string kind, string mods) => For("Rare", item, 82, mods, kind: kind)!;

    [Fact]
    public void EnergyShieldGearWantsItOnEveryPrefix()
    {
        var full = Worn("Silk Robe", "Body Armours", "es:1 es%:1 eshyb:1 fr:1 cr:1 lr:1");
        Assert.Equal(("Best as energy shield body armour: energy shield x3, resistances x3", 6, CraftVerdict.Done), (full.Reasons[0], full.Fits.Count, full.Verdict));
        Assert.DoesNotContain(full.Reasons, r => r.StartsWith("Would go well"));

        // Life is a good mod, but not here.
        var life = Worn("Silk Robe", "Body Armours", "es:1 es%:1 life:1 fr:1 cr:1");
        Assert.Equal(4, life.Fits.Count);
        Assert.Contains("High tier, but not part of the set: +119 to maximum Life", life.Reasons);

        var boots = Worn("Silk Boots", "Boots", "move:1 es:1 es%:1 fr:1 cr:1");
        Assert.Equal("Best as energy shield boots: movement speed, energy shield x2, resistances x2", boots.Reasons[0]);
        Assert.Equal(CraftVerdict.Craft, boots.Verdict);
    }

    [Fact]
    public void TheBaseDecidesBetweenLifeAndEnergyShield()
    {
        Assert.StartsWith("Best as body armour: life", Worn("Iron Plate", "Body Armours", "life:1 fr:1 cr:1").Reasons[0]);
        // A mixed base can go either way, so its mods do.
        Assert.StartsWith("Best as body armour: life", Worn("Mixed Coat", "Body Armours", "life:1 fr:1").Reasons[0]);
        Assert.StartsWith("Best as energy shield body armour", Worn("Mixed Coat", "Body Armours", "es:1 es%:1 fr:1").Reasons[0]);
        Assert.StartsWith("Best as energy shield body armour: resistances x2", Worn("Silk Robe", "Body Armours", "life:1 fr:1 cr:1").Reasons[0]);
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

    /// <summary>
    /// The mods of the items people pay to have copied, as listed in TFT's mirror shop in December 2026. If these don't come
    /// out as good sets, the plans are wrong. The shop had no boots, helmets, belts, shields or foci.
    /// </summary>
    [Theory]
    [InlineData("Wands", "caster weapon", "+3 to Level of all Spell Skills|56% more Spell Damage|72% increased Critical Hit Chance for Spells|38% increased Critical Spell Damage Bonus|+148 to maximum Mana, +1 to Level of all Spell Skills|Gain 10% of Elemental Damage as Extra Cold Damage, 31% increased Cast Speed")]
    [InlineData("Staves", "caster weapon", "97% more Spell Damage|Gain 68% of Damage as Extra Lightning Damage|+6 to Level of all Lightning Spell Skills|57% increased Critical Spell Damage Bonus|109% increased Critical Hit Chance for Spells|20% increased Explicit Lightning Modifier magnitudes|47% increased Cast Speed")]
    [InlineData("Staves", "caster weapon", "+5 to Level of all Chaos Spell Skills|99% more Spell Damage|17% chance for Spell Skills to fire 2 additional Projectiles|48% increased Cast Speed|57% increased Decay inflicted, 33% increased Withered Magnitude|+168 to maximum Mana, +1 to Level of all Spell Skills")]
    [InlineData("Bows", "physical weapon", "Adds 39 to 66 Physical Damage|254% increased Physical Damage|78% increased Physical Damage, +178 to Accuracy Rating|+4 to Level of all Projectile Skills|Bow Attacks have +199% Surpassing chance to fire an additional Projectile|18% increased Attack Speed")]
    [InlineData("Bows", "physical weapon", "205% increased Physical Damage|89% increased Physical Damage, +216 to Accuracy Rating|Adds 44 to 75 Physical Damage|+4 to Level of all Projectile Skills|Bow Attacks have +187% Surpassing chance to fire an additional Projectile|19% increased Attack Speed|15% increased Explicit Physical Modifier magnitudes")]
    [InlineData("Two Hand Swords", "physical weapon", "Adds 45 to 83 Physical Damage|179% increased Physical Damage|78% increased Physical Damage, +184 to Accuracy Rating|+5 to Level of all Melee Skills|+17 to Maximum Rage|28% increased Attack Speed")]
    [InlineData("Quarterstaves", "elemental weapon", "Adds 143 to 216 Fire Damage|Adds 17 to 327 Lightning Damage|Adds 109 to 170 Cold Damage|+5 to Level of all Melee Skills|28% increased Attack Speed|66% increased Critical Hit Chance|+25% to Critical Damage Bonus")]
    [InlineData("Sceptres", "sceptre", "38% increased Spirit, +45 to maximum Mana|Allies in your Presence deal 119% increased Damage|65% increased Spirit|Allies in your Presence have 37% increased Critical Hit Chance|Allies in your Presence have 38% increased Critical Damage Bonus|Aura Skills have 16% increased Magnitudes")]
    [InlineData("Sceptres", "sceptre", "+4 to Level of all Minion Skills|61% increased Spirit|Allies in your Presence deal 119% increased Damage|Allies in your Presence have 16% increased Attack Speed|Allies in your Presence Regenerate 30.8 Life per second|Minions have 49% increased maximum Life")]
    [InlineData("Rings", "attack ring", "Adds 5 to 102 Lightning damage to Attacks|Adds 30 to 53 Cold damage to Attacks|Adds 31 to 47 Fire damage to Attacks|18% increased Rarity of Items found|+16% to all Elemental Resistances|13% increased Attack Speed")]
    [InlineData("Rings", "attack ring", "Adds 4 to 99 Lightning damage to Attacks|Adds 32 to 50 Cold damage to Attacks|Adds 37 to 60 Fire damage to Attacks|Adds 18 to 42 Physical Damage to Attacks|+15% to all Elemental Resistances")]
    [InlineData("Rings", "caster ring", "46% increased Spell Damage|40% increased Cold Damage|Gain 12% of Damage as Extra Cold Damage with Spells|24% increased Cast Speed|+45% to Fire Resistance")]
    [InlineData("Rings", "caster ring", "19% increased Rarity of Items found|+215 to maximum Mana|20% increased Cast Speed|18% increased Rarity of Items found|7% increased maximum Mana")]
    [InlineData("Amulets", "attack amulet", "+50 to Spirit|36% increased Rarity of Items found|+3 to Level of all Projectile Skills|39% increased Critical Damage Bonus")]
    [InlineData("Quivers", "quiver", "40% increased Projectile Speed|Adds 18 to 27 Physical Damage to Attacks|45% increased Damage with Bow Skills|16% increased Attack Speed|+1 to Level of all Projectile Skills|Bow Attacks have +60% Surpassing chance to fire an additional Projectile")]
    [InlineData("Gloves", "attack gloves", "39% increased Projectile Speed|38% increased Projectile Damage|Adds 25 to 43 Fire damage to Attacks|16% increased Attack Speed|+2 to Level of all Projectile Skills|+66% Surpassing chance to fire an additional Projectile")]
    [InlineData("Gloves", "ailment gloves", "49% increased Ignite Magnitude|30% increased Magnitude of Ailments you inflict|34% increased Withered Magnitude|60% increased effect of Socketed Augment Items|+58 to maximum Energy Shield")]
    [InlineData("Body Armours", "energy shield body armour", "151% increased Evasion and Energy Shield|+49 to Evasion Rating, +14 to maximum Energy Shield|+160 to Evasion Rating, +47 to maximum Energy Shield|+27% to Chaos Resistance|Gain Deflection Rating equal to 26% of Evasion Rating")]
    public void MirrorItemsAreGoodSets(string kind, string plan, string mods)
    {
        var all = mods.Split('|').Select(m => new CopiedMod(true, m, 1)).ToList();
        var fit = PlanFit.Best(kind, all);
        Assert.Equal((plan, ""), (fit.Plan.Name, string.Join("|", all.Except(fit.Fits).Select(m => m.Text))));
    }

    /// <summary>Gear the mirror shop had none of, as public guides for patch 1.0 describe it. The last mod is one they call filler.</summary>
    [Theory]
    [InlineData("Boots", "str", "boots", "35% increased Movement Speed|+150 to maximum Life|+45% to Fire Resistance|+45% to Cold Resistance|+27% to Chaos Resistance|20% increased Rarity of Items found")]
    [InlineData("Boots", "dex", "boots", "35% increased Movement Speed|+147 to maximum Life|100% increased Evasion Rating|+45% to Fire Resistance|+45% to Cold Resistance|+200 to Stun Threshold")]
    [InlineData("Boots", "int", "energy shield boots", "35% increased Movement Speed|+60 to maximum Energy Shield|90% increased Energy Shield|+45% to Fire Resistance|+45% to Cold Resistance|+80 to maximum Mana")]
    [InlineData("Helmets", "str", "helmet", "+200 to Armour|100% increased Armour|+120 to maximum Life|+45% to Fire Resistance|+45% to Cold Resistance|+30 to Intelligence")]
    [InlineData("Helmets", "int", "energy shield minion helmet", "+2 to Level of all Minion Skills|+90 to maximum Energy Shield|100% increased Energy Shield|40% increased Energy Shield, +30 to maximum Mana|+45% to Fire Resistance|+120 to maximum Life")]
    [InlineData("Helmets", "dex", "crit helmet", "34% increased Critical Hit Chance|25% increased Critical Damage Bonus|+120 to maximum Life|100% increased Evasion Rating|+150 to Evasion Rating|+30 to Dexterity")]
    [InlineData("Belts", "", "belt", "+170 to maximum Life|+45% to Fire Resistance|+45% to Cold Resistance|+27% to Chaos Resistance|30% increased Flask Charges gained")]
    [InlineData("Tower Shields", "str", "shield", "+300 to Armour|100% increased Armour|+150 to maximum Life|+45% to Fire Resistance|+45% to Cold Resistance|+30 to Strength")]
    [InlineData("Foci", "int", "caster focus", "+1 to Level of all Spell Skills|60% more Spell Damage|90% increased Energy Shield|25% increased Cast Speed|+45% to Fire Resistance|40% increased Mana Regeneration Rate")]
    [InlineData("Foci", "int", "energy shield minion focus", "+1 to Level of all Minion Skills|+90 to maximum Energy Shield|90% increased Energy Shield|+45% to Fire Resistance|+45% to Cold Resistance|+30 to Intelligence")]
    public void GuideItemsAreGoodSets(string kind, string defences, string plan, string mods)
    {
        var all = mods.Split('|').Select(m => new CopiedMod(true, m, 1)).ToList();
        var fit = PlanFit.Best(kind, all, defences);
        Assert.Equal((plan, all[^1].Text), (fit.Plan.Name, string.Join("|", all.Except(fit.Fits).Select(m => m.Text))));
    }

    /// <summary>The highest number of a range such as "35-44", or the lowest.</summary>
    static string Rolled(string mod, bool high) => System.Text.RegularExpressions.Regex.Replace(mod, @"(\d+)-(\d+)", high ? "$2" : "$1");

    /// <summary>Following the popup must never lead to Skip when the step always gives the same mod.</summary>
    [Fact]
    public void AnEssenceItSuggestsNeverEndsInSkip()
    {
        var book = Book(Filter);
        int followed = 0;
        foreach (var kind in CraftWay.All.SelectMany(w => w.Classes).Distinct())
            foreach (var has in CraftWay.All.Where(w => w.Classes.Contains(kind)))
                foreach (var second in new[] { null, new CopiedMod(!has.IsPrefix, "15% increased Light Radius", 1) })
                    foreach (var level in new[] { 20, 82 })
                        foreach (var item in new[] { "Prismatic Ring", "Silk Robe", "Iron Plate", "Mixed Coat" })
                        {
                            var mods = new List<CopiedMod> { new(has.IsPrefix, Rolled(has.Mod, true), 1) };
                            if (second is not null) mods.Add(second);
                            var magic = new CopiedItem(kind, "Magic", item, item, level) { Mods = mods };
                            var advice = CraftAdvice.For(magic, book)!;
                            foreach (var name in new[] { advice.Use, advice.Or.Split(':')[0] }.Where(n => n.StartsWith("Greater Essence")))
                            {
                                // The table can have the same essence twice for one kind of gear only if the mods differ.
                                var way = CraftWay.All.Single(w => w.Name == name && w.Classes.Contains(kind));
                                var given = new CopiedMod(way.IsPrefix, Rolled(way.Mod, false), 6, "Crafted");
                                var rare = CraftAdvice.For(magic with { Rarity = "Rare", Mods = mods.Append(given).ToList() }, book)!;
                                Assert.True(rare.Verdict != CraftVerdict.Skip, $"{kind} with {mods[0].Text}: {name} ends in Skip. {string.Join("; ", rare.Reasons)}");
                                Assert.Contains(given, rare.Fits);
                                followed++;
                            }
                        }
        Assert.True(followed > 300, $"Only {followed} followed");
    }

    [Fact]
    public void ALesserEssenceIsNamedAsTheReason()
    {
        CraftAdvice Bow(string fire, string made) => CraftAdvice.For(new CopiedItem("Bows", "Rare", "Plain Bow", "Plain Bow", 82)
            { Mods = new() { new(true, "Adds 45 to 70 Cold Damage", 1), new(false, "15% increased Light Radius", 1), new(true, fire, 4, made) } }, Book(Filter.Replace("\"Prismatic Ring\"", "\"Plain Bow\"")))!;
        var greater = Bow("Adds 35 to 56 Fire Damage", "Crafted");
        Assert.NotEqual(CraftVerdict.Skip, greater.Verdict);
        var lesser = Bow("Adds 10 to 20 Fire Damage", "Crafted");
        Assert.Equal(CraftVerdict.Skip, lesser.Verdict);
        Assert.Contains("The essence gave a low tier. The Greater one gives a better mod", lesser.Reasons);
        // The same mod found on the item is judged by its tier.
        Assert.Equal(CraftVerdict.Skip, Bow("Adds 35 to 56 Fire Damage", "").Verdict);
    }

    [Fact]
    public void SaysWhenAGambleCanEndIt()
    {
        Assert.EndsWith("If that one doesn't fit, stop there.", For("Rare", "Sapphire Ring", 82, "life:1 light:1")!.Next);
        Assert.DoesNotContain("stop there", For("Rare", "Sapphire Ring", 82, "life:1 fr:2 cr:2")!.Next);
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
    public void SaysWhy() => Assert.Equal(new[] { "Best as defensive ring: life, resistances", "Would go well with: resistances, armour, evasion or energy shield, attributes", "Open: 2 prefixes and 1 suffix", "Item level 60: 2 of 3 kinds of mod can reach their best tier (all from 82)", "Your filter ranks this base A" },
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
