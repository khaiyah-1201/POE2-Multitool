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
        var bases = "{" + string.Join(',', Base("a", "Prismatic Ring"), Base("b", "Sapphire Ring"), Base("c", "Iron Ring"), Base("d", "Ruby", "Jewel", "misc"), Base("e", "Random Ring", "HiddenItem"), Base("f", "Runeforged Prismatic Ring")) + "}";
        var mods = "{" + string.Join(',', Mod("1", "Life", 10, Yes), Mod("2", "Life", 60, Yes), Mod("3", "Fire", 82, Yes, "suffix"), Mod("4", "Mana", 50, Yes), Mod("5", "Bow", 90, No)) + "}";
        return new(CraftBook.Compact(JsonDocument.Parse(bases).RootElement, JsonDocument.Parse(mods).RootElement), FilterEditor.Read(filter));
    }

    static CraftAdvice? For(string rarity, string item, int level, string mods = "", string end = "", string details = "")
    {
        var lines = mods.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(m => $"{{ {(m[0] == 'p' ? "Prefix" : "Suffix")} Modifier \"X\" (Tier: {m[1..]}) \u2014 Life }}\n+90(80-90) to {m}");
        var name = rarity == "Rare" ? "Doom Loop\n" + item : item;
        var text = $"Item Class: Rings\nRarity: {rarity}\n{name}\n--------\n{details}Item Level: {level}\n--------\n{string.Join('\n', lines)}" + (end == "" ? "" : "\n--------\n" + end);
        var book = Book();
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
    // Magic: fill the slot, keep good mods with a Regal, start over with an Alchemy.
    [InlineData("Magic", "Glowing Sapphire Ring of Fire", 82, "p1", CraftVerdict.Craft, "Orb of Augmentation")]
    [InlineData("Magic", "Sapphire Ring", 82, "p7", CraftVerdict.Maybe, "Orb of Augmentation")]
    [InlineData("Magic", "Sapphire Ring", 82, "p1 s2", CraftVerdict.Craft, "Regal Orb")]
    [InlineData("Magic", "Sapphire Ring", 82, "p1 s6", CraftVerdict.Maybe, "Regal Orb")]
    [InlineData("Magic", "Prismatic Ring", 82, "p5 s6", CraftVerdict.Maybe, "Orb of Alchemy")]
    [InlineData("Magic", "Sapphire Ring", 82, "p5 s6", CraftVerdict.Skip, "")]
    // Rare: open slots take an Exalted Orb, and a full one can only swap.
    [InlineData("Rare", "Sapphire Ring", 82, "p1 s2 s5", CraftVerdict.Craft, "Exalted Orb")]
    [InlineData("Rare", "Sapphire Ring", 20, "p1 s2 s5", CraftVerdict.Maybe, "Exalted Orb")]
    [InlineData("Rare", "Iron Ring", 82, "p1 s2 s5", CraftVerdict.Maybe, "Exalted Orb")]
    [InlineData("Rare", "Iron Ring", 82, "p1 p1 s2 s5", CraftVerdict.Craft, "Exalted Orb")]
    [InlineData("Rare", "Prismatic Ring", 82, "p1 p6 s5 s5", CraftVerdict.Skip, "")]
    [InlineData("Rare", "Prismatic Ring", 82, "p1 p1 p2 s1 s5 s5", CraftVerdict.Maybe, "Chaos Orb")]
    [InlineData("Rare", "Prismatic Ring", 82, "p1 p5 p5 s1 s5 s5", CraftVerdict.Skip, "")]
    [InlineData("Rare", "Prismatic Ring", 82, "p1 p1 p2 s1 s1 s2", CraftVerdict.Maybe, "Divine Orb")]
    public void JudgesAnItem(string rarity, string item, int level, string mods, CraftVerdict verdict, string orb)
    {
        var a = For(rarity, item, level, mods)!;
        Assert.Equal((verdict, orb), (a.Verdict, a.Orb));
        Assert.Equal(orb == "", a.Next == "");
    }

    [Fact]
    public void SaysWhy() => Assert.Equal(new[] { "2 of 3 mods are tier 1 or 2", "Open: 2 prefixes and 1 suffix", "Item level 60: 2 of 3 kinds of mod can reach their best tier (all from 82)", "Your filter ranks this base A" },
        For("Rare", "Prismatic Ring", 60, "p1 s2 s5")!.Reasons);

    [Theory]
    [InlineData("Corrupted")]
    [InlineData("Mirrored")]
    [InlineData("Sanctified")]
    public void AnItemThatCannotChangeIsSkipped(string state) => Assert.Equal((CraftVerdict.Skip, ""), (For("Rare", "Prismatic Ring", 82, "p1 s1", state)!.Verdict, For("Rare", "Prismatic Ring", 82, "p1 s1", state)!.Orb));

    [Fact]
    public void AHiddenOrPlainCopyIsNotJudged()
    {
        Assert.Equal("Scroll of Wisdom", For("Rare", "Prismatic Ring", 82, "", "Unidentified")!.Orb);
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
        Assert.Contains("Open: 3 prefixes and 1 suffix", For("Rare", "Prismatic Ring", 82, "p1 s2", "+1 Prefix Modifier allowed\n-1 Suffix Modifier allowed")!.Reasons);

    [Fact]
    public void ReadsTheDetailedCopy()
    {
        var i = CopiedItem.Read("Item Class: Rings\r\nRarity: Rare\r\nDoom Loop\r\nPrismatic Ring\r\n--------\r\nItem Level: 82\r\n--------\r\n{ Implicit Modifier }\r\n+8(7-10)% to all Elemental Resistances (implicit)\r\n--------\r\n{ Fractured Prefix Modifier \"A\" (Tier: 2) \u2014 Damage }\r\n78(75-79)% increased Physical Damage (fractured)\r\n+175(175-200) to Accuracy Rating (fractured)\r\n{ Suffix Modifier \"of Infamy\" }\r\n25(23-25)% increased Attack Speed", Book().Bases)!;
        Assert.Equal(new CopiedMod[] { new(true, "78% increased Physical Damage, +175 to Accuracy Rating", 2), new(false, "25% increased Attack Speed", null) }, i.Mods);
        Assert.Null(CopiedItem.Read("hello", Book().Bases));
        Assert.Null(CopiedItem.Read("", Book().Bases));
        Assert.False(CraftAdvice.IsGood(new(false, "+5% increased Light Radius", 1)));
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
