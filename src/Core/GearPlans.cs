using System.Text.RegularExpressions;

namespace Poe2Multitool;

/// <summary>A kind of mod that a plan has room for.</summary>
/// <param name="Max">How many mods of this kind work together, such as three different added damages.</param>
/// <param name="Tier">The worst tier that still counts.</param>
public sealed record Want(string Name, Regex Text, int Max = 1, int Tier = 3)
{
    /// <summary>True when it is a prefix, false when a suffix. Null when it can be either, or an ordinary orb can't add it.</summary>
    public bool? IsPrefix { get; init; }
}

/// <summary>
/// What a good item of some gear looks like: mods that work together, not just high ones. Set by hand from the items in
/// TFT's mirror shop (tftrove.com, December 2026). It had no boots, helmets, belts, shields or foci: those follow what public
/// guides for patch 1.0 agree on (RankedBoost's crafting pages, Maxroll's builds), and leave out what they call filler.
/// </summary>
/// <param name="Key">The mods that make it what it is, most wanted first.</param>
/// <param name="Also">Mods that go well with those.</param>
/// <param name="MustHave">Without this one it is not worth wearing.</param>
public sealed record GearPlan(string Name, Want[] Key, Want[] Also, Want? MustHave = null)
{
    /// <summary>True for a set around energy shield, false for one around life. Null when it can be either.</summary>
    public bool? EnergyShield { get; init; }

    static Want T(string name, string text, int max = 1, int tier = 3) => new(name, new Regex(text, RegexOptions.IgnoreCase | RegexOptions.Compiled), max, tier);

    static readonly Want
        Life = T("life", "to maximum Life|increased maximum Life", 2) with { IsPrefix = true }, Mana = T("mana", "to maximum Mana|increased maximum Mana") with { IsPrefix = true }, Spirit = T("Spirit", "to Spirit|increased Spirit", 2) with { IsPrefix = true },
        Armour = T("armour, evasion or energy shield", @"increased (Global )?(Armour|Evasion|Energy Shield(?! Recharge)|maximum Energy Shield)|\d to (Armour|Evasion|maximum Energy Shield)", 3) with { IsPrefix = true },
        OnlyShield = T("energy shield", "increased [a-z, ]*Energy Shield(?! Recharge)|to maximum Energy Shield", 3) with { IsPrefix = true },
        Resist = T("resistances", "% to (?!(all )?Maximum)[a-z ]*Resistances?", 3) with { IsPrefix = false }, MaxResist = T("maximum resistances", "% to (all )?Maximum [a-z ]*Resistances?") with { IsPrefix = false },
        Attributes = T("attributes", "to (Strength|Dexterity|Intelligence|all Attributes)") with { IsPrefix = false }, Rarity = T("item rarity", "Rarity of Items found", 2),
        Layer = T("deflection or armour against elements", "Deflection Rating|Armour also applies to Elemental") with { IsPrefix = false }, Recharge = T("energy shield recharge", "Energy Shield Recharge") with { IsPrefix = false }, Recoup = T("damage recouped", "Damage taken Recouped") with { IsPrefix = false },
        Move = T("movement speed", @"^\d+% increased Movement Speed", 1, 2) with { IsPrefix = true }, Block = T("block chance", "increased Block chance") with { IsPrefix = true },
        AddedAttack = T("added attack damage", "Adds .* damage to Attacks", 4) with { IsPrefix = true }, AttackSpeed = T("attack speed", "increased Attack Speed") with { IsPrefix = false }, Accuracy = T("accuracy", "to Accuracy Rating") with { IsPrefix = true },
        AttackLevels = T("skill levels", "to Level of all (Melee|Projectile|Attack) Skills") with { IsPrefix = false }, CritChance = T("critical hit chance", "increased Critical Hit Chance(?! for Spells)") with { IsPrefix = false }, CritDamage = T("critical damage", "Critical Damage Bonus") with { IsPrefix = false },
        Penetration = T("elemental penetration", "Penetrates .* Elemental Resist"),
        PhysicalMore = T("increased physical damage", "increased Physical Damage", 2) with { IsPrefix = true }, PhysicalAdded = T("added physical damage", "Adds .* Physical Damage") with { IsPrefix = true }, ElementalAdded = T("added elemental damage", "Adds .* (Fire|Cold|Lightning) Damage", 3) with { IsPrefix = true },
        ElementalMore = T("elemental damage with attacks", "increased Elemental Damage with Attacks") with { IsPrefix = true }, Extra = T("extra damage", "Gain .* of (Elemental )?Damage as Extra", 2) with { IsPrefix = true },
        SpellLevels = T("spell skill levels", "to Level of all [a-z ]*Spell Skills") with { IsPrefix = true }, SpellDamage = T("spell damage", "(more|increased) Spell Damage", 2) with { IsPrefix = true }, CastSpeed = T("cast speed", "increased Cast Speed") with { IsPrefix = false },
        SpellCrit = T("spell critical chance", "Critical Hit Chance for Spells") with { IsPrefix = false }, SpellCritDamage = T("spell critical damage", "Critical Spell Damage Bonus") with { IsPrefix = false }, ManaRegen = T("mana regeneration", "Mana Regeneration Rate") with { IsPrefix = false },
        OneElement = T("fire, cold, lightning or chaos damage", @"increased (Fire|Cold|Lightning|Chaos) Damage") with { IsPrefix = true }, Leech = T("leech", "Leech") with { IsPrefix = false },
        BowDamage = T("bow damage", "Damage with Bow Skills") with { IsPrefix = true }, Arrows = T("additional projectiles", "additional Projectile|chance to Chain") with { IsPrefix = false }, Pierce = T("projectile speed or pierce", "Projectile Speed|chance to Pierce"),
        MinionLevels = T("minion skill levels", "Level of all Minion Skills") with { IsPrefix = false }, MinionLife = T("minion life", "Minions have .* maximum Life") with { IsPrefix = false }, Allies = T("ally damage", "Allies in your Presence deal", 2) with { IsPrefix = true },
        AllySpeed = T("ally speed or critical hits", "Allies in your Presence have .*(Speed|Critical)", 2) with { IsPrefix = false }, Presence = T("presence area", "Presence Area of Effect") with { IsPrefix = false },
        Rage = T("rage", "to Maximum Rage") with { IsPrefix = false }, Regen = T("life regeneration for allies", "Presence Regenerate") with { IsPrefix = false },
        // Rare finds: they fit, but nothing should be aimed at them.
        Magnitudes = T("stronger modifiers", "Modifier magnitudes"), SpellArrows = T("additional spell projectiles", "Spell Skills to fire"), Ailments = T("ailments or curses", "(Magnitude of .*Ailments|Decay|Withered Magnitude|Ignite Magnitude|Curse Magnitudes)", 4),
        Sockets = T("stronger socketed items", "effect of Socketed"), Auras = T("aura magnitudes", "Aura Skills have"), ProjectileDamage = T("projectile damage", "increased Projectile Damage"),
        Stun = T("stun threshold", "Stun Threshold") with { IsPrefix = false };

    // The same mods sit on the other side on some gear.
    static readonly Want AmuletSpellLevels = SpellLevels with { IsPrefix = false }, SceptreMinionLevels = MinionLevels with { IsPrefix = true },
        // Only an essence, alloy or bone gives these, so no orb can be aimed at them.
        RingAttackSpeed = AttackSpeed with { IsPrefix = null }, OtherCritDamage = CritDamage with { IsPrefix = null }, BoneMinionLevels = MinionLevels with { IsPrefix = null };

    static readonly Want[] Safe = { Attributes, Rarity, Layer, Recharge, Mana, Stun };
    /// <summary>
    /// Defensive gear as two sets. Around life, that and the armour or evasion of the base fill the prefixes. Around energy
    /// shield every prefix should add to that, so life and mana only get in the way. Both want resistances as suffixes.
    /// <paramref name="also"/> is the rest that is worth keeping.
    /// </summary>
    static GearPlan[] Defensive(string name, Want? first = null, params Want[] also)
    {
        var must = first is null ? Array.Empty<Want>() : new[] { first };
        return new GearPlan[]
        {
            new("energy shield " + name, must.Concat(new[] { OnlyShield, Resist }).ToArray(), also.Where(t => t != Mana && t != Spirit).ToArray(), first) { EnergyShield = true },
            new(name, must.Concat(new[] { Life, Armour, Resist }).ToArray(), also, first) { EnergyShield = false }
        };
    }

    // The armour of a shield matters more than life on it.
    static readonly GearPlan[] Shield = Defensive("shield", null, Block, MaxResist, Layer).Select(p => p.EnergyShield == false ? p with { Key = new[] { Armour, Resist, Life } } : p).ToArray();
    static readonly GearPlan Caster = new("caster weapon", new[] { SpellLevels, SpellDamage, Extra, CastSpeed, SpellCrit, SpellCritDamage }, new[] { Mana, ManaRegen, SpellArrows, Ailments, Magnitudes });
    static readonly GearPlan[] Martial =
    {
        new("physical weapon", new[] { PhysicalMore, PhysicalAdded, AttackLevels, AttackSpeed, CritChance, CritDamage }, new[] { Extra, Accuracy, Rage, Leech, Ailments, Magnitudes }),
        new("elemental weapon", new[] { ElementalAdded, ElementalMore, AttackLevels, AttackSpeed, CritChance, CritDamage }, new[] { Extra, Accuracy, Rage, Ailments, Magnitudes })
    };
    static readonly GearPlan[] Bows = Martial.Select(p => p with { Key = p.Key.Take(3).Append(Arrows).Concat(p.Key.Skip(3)).ToArray(), Also = p.Also.Where(t => t != Rage).ToArray() }).ToArray();

    static readonly Dictionary<string, GearPlan[]> Plans = new()
    {
        ["Gloves"] = new GearPlan[]
        {
            new("attack gloves", new[] { AddedAttack, AttackSpeed, CritChance, AttackLevels, OtherCritDamage, Penetration }, new[] { Resist, Life, Accuracy, Attributes, Leech, Pierce, ProjectileDamage, Arrows with { IsPrefix = null } }),
            new("ailment gloves", new[] { Ailments }, new[] { Armour, Life, Resist, Sockets, Attributes }),
        }.Concat(Defensive("defensive gloves", null, Safe)).ToArray(),
        ["Boots"] = Defensive("boots", Move, Spirit),
        ["Helmets"] = Defensive("helmet").Concat(Defensive("minion helmet", MinionLevels)).Concat(Defensive("crit helmet", CritChance, OtherCritDamage)).ToArray(),
        ["Body Armours"] = Defensive("body armour", null, Safe.Prepend(Spirit).ToArray()),
        ["Shields"] = Shield, ["Tower Shields"] = Shield, ["Bucklers"] = Shield, ["Crest Shields"] = Shield, ["Targes"] = Shield,
        ["Foci"] = new GearPlan[] { new("caster focus", new[] { SpellLevels, SpellDamage, CastSpeed, OnlyShield, SpellCrit, SpellCritDamage }, new[] { Resist, Mana }) }.Concat(Defensive("focus")).Concat(Defensive("minion focus", BoneMinionLevels)).ToArray(),
        ["Rings"] = new GearPlan[]
        {
            new("attack ring", new[] { AddedAttack, RingAttackSpeed, Accuracy }, new[] { Resist, Life, Attributes, Rarity, Leech }),
            new("caster ring", new[] { CastSpeed, OneElement, SpellDamage with { IsPrefix = null }, Extra with { IsPrefix = null }, Mana with { Max = 2 }, Armour }, new[] { Resist, Life, Rarity, Attributes, ManaRegen }),
            new("defensive ring", new[] { Life, Resist }, new[] { Armour, Attributes, Rarity, Mana })
        },
        ["Amulets"] = new GearPlan[]
        {
            new("attack amulet", new[] { AttackLevels, CritDamage, CritChance }, new[] { Spirit, Rarity, Life, Resist, Attributes, Accuracy, Armour }),
            new("caster amulet", new[] { AmuletSpellLevels, CastSpeed, SpellDamage, Mana, Armour }, new[] { Spirit, Life, Resist, Attributes, ManaRegen }),
            new("minion amulet", new[] { MinionLevels, Spirit }, new[] { Armour, Life, Resist, Attributes, Mana }, MinionLevels),
            new("defensive amulet", new[] { Life, Armour, Spirit }, new[] { Resist, Attributes, Recoup, Rarity, Mana })
        },
        ["Belts"] = new GearPlan[] { new("belt", new[] { Life, Resist }, new[] { Armour, Attributes, Stun }) },
        ["Quivers"] = new GearPlan[] { new("quiver", new[] { AddedAttack, AttackLevels, BowDamage, AttackSpeed, CritDamage, CritChance, Arrows }, new[] { Accuracy, Pierce, Attributes }) },
        ["Sceptres"] = new GearPlan[] { new("sceptre", new[] { Spirit, SceptreMinionLevels, Allies, AllySpeed }, new[] { MinionLife, Regen, Auras, Mana, ManaRegen, Presence }) },
        ["Bows"] = Bows, ["Wands"] = new[] { Caster }, ["Staves"] = new[] { Caster }
    };

    /// <summary>What an item of this class can become. Everything not listed is a weapon to hit or shoot with.</summary>
    /// <param name="defences">The defences of its base, such as "int" for energy shield or "dex_int" for evasion with it. Empty when it has none.</param>
    public static IEnumerable<GearPlan> For(string itemClass, string defences = "")
    {
        bool? only = defences == "" ? null : defences == "int" ? true : defences.Contains("int") ? null : false;
        return (Plans.GetValueOrDefault(itemClass) ?? Martial).Where(p => only is null || p.EnergyShield is null || p.EnergyShield == only);
    }
}

/// <summary>How well an item's mods work together as a plan.</summary>
public sealed class PlanFit
{
    public GearPlan Plan { get; }
    public List<CopiedMod> Fits { get; } = new();
    /// <summary>The right kind of mod, but too low a tier.</summary>
    public List<CopiedMod> Weak { get; } = new();
    public int Keys { get; }
    readonly Dictionary<Want, int> used = new();

    public PlanFit(GearPlan plan, IReadOnlyList<CopiedMod> mods, string itemClass = "")
    {
        Plan = plan;
        foreach (var m in mods.OrderBy(m => m.Tier ?? 0))
        {
            if (plan.Key.Concat(plan.Also).FirstOrDefault(t => t.Text.IsMatch(m.Text) && Room(t) > 0) is not { } want) continue;
            if (m.Tier > want.Tier && !CraftWay.Gave(itemClass, m)) { Weak.Add(m); continue; }
            used[want] = used.GetValueOrDefault(want) + 1;
            Fits.Add(m);
            if (plan.Key.Contains(want)) Keys++;
        }
    }

    int Room(Want t) => t.Max - used.GetValueOrDefault(t);
    public bool Has(Want t) => used.ContainsKey(t);
    /// <summary>What it could still use, most wanted first.</summary>
    public IEnumerable<Want> Missing => (Plan.MustHave is { } m && !Has(m) ? new[] { m } : Array.Empty<Want>()).Concat(Plan.Key).Concat(Plan.Also).Where(t => Room(t) > 0).Distinct();
    /// <summary>What it has that fits, such as "added attack damage x3".</summary>
    public IEnumerable<string> Has() => Plan.Key.Concat(Plan.Also).Where(used.ContainsKey).Select(t => used[t] == 1 ? t.Name : $"{t.Name} x{used[t]}");
    public bool Usable => Plan.MustHave is not { } m || Has(m);
    /// <summary>The kinds of mod that would add most: new ones, or one more of a kind that stacks well.</summary>
    public IEnumerable<Want> Wishes => Missing.Where(t => t.Max > 2 || !Has(t));
    double Score => Keys * 2 + (Fits.Count - Keys) + Weak.Count * 0.5 - (Usable ? 0 : 1);

    public static PlanFit Best(string itemClass, IReadOnlyList<CopiedMod> mods, string defences = "") => GearPlan.For(itemClass, defences).Select(p => new PlanFit(p, mods, itemClass)).MaxBy(f => f.Score)!;
}
