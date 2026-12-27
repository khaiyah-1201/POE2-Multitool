namespace Poe2Multitool;

/// <summary>What the items a crafting step uses cost now, from the prices the app already has.</summary>
public sealed class CraftCosts
{
    readonly Dictionary<string, double> prices;
    readonly Coins coins;

    public CraftCosts(IEnumerable<PricedItem> items, Coins coins)
    {
        prices = items.Where(i => !i.IsUnique).GroupBy(i => i.Name).ToDictionary(g => g.Key, g => g.Max(i => i.Price));
        this.coins = coins;
    }

    /// <summary>A step starts with the item it uses, then a colon and what it does.</summary>
    static string Item(string step) => step.Split(':')[0];

    public string Of(string step) => prices.TryGetValue(Item(step), out var p) ? coins.Text(p) : "No price";

    /// <summary>All of them together. Empty when one has no price.</summary>
    public string Total(params string[] steps) => steps.All(s => prices.ContainsKey(Item(s))) ? coins.Text(steps.Sum(s => prices[Item(s)])) : "";
}
