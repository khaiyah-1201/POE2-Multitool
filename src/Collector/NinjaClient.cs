using System.Globalization;
using System.Net;
using System.Text.Json;

namespace Poe2Multitool;

/// <summary>Reads prices from the economy endpoints poe.ninja offers to other programs (https://poe.ninja/docs/api).</summary>
public sealed class NinjaClient
{
    const string Api = "https://poe.ninja/poe2/api/economy/";
    readonly Web web;
    readonly TimeSpan pause;

    public NinjaClient(HttpMessageHandler? handler = null)
    {
        web = new(handler);
        // One request at a time, spread out, except against a stand-in for the web.
        pause = handler is null ? TimeSpan.FromMilliseconds(500) : TimeSpan.Zero;
    }

    /// <summary>The first league is the current challenge league.</summary>
    public async Task<List<League>> Leagues(CancellationToken ct = default)
    {
        using var d = JsonDocument.Parse(await Economy("leagues", ct) ?? "[]");
        return d.RootElement.EnumerateArray().Select((l, n) => new League(l.GetProperty("id").GetString()!, n == 0)).ToList();
    }

    const string Exchange = "exchange/current/overview", Stash = "stash/current/item/overview";

    // What to ask poe.ninja for, and the category it becomes here.
    static readonly (string Path, string Type, string Category)[] Sections =
    {
        (Exchange, "Currency", "currency"), (Exchange, "Fragments", "fragments"), (Exchange, "UncutGems", "uncutgems"),
        (Exchange, "LineageSupportGems", "lineagesupportgems"), (Exchange, "Essences", "essences"), (Exchange, "Runes", "runes"),
        (Exchange, "SoulCores", "ultimatum"), (Exchange, "Idols", "idol"), (Exchange, "Ritual", "ritual"), (Exchange, "Abyss", "abyss"),
        (Exchange, "Breach", "breach"), (Exchange, "Delirium", "delirium"), (Exchange, "Expedition", "expedition"),
        (Exchange, "Verisium", "verisium"), (Exchange, "Forgemarks", "forgemarks"),
        (Stash, "UniqueWeapons", "weapon"), (Stash, "UniqueArmours", "armour"), (Stash, "UniqueAccessories", "accessory"),
        (Stash, "UniqueJewels", "jewel"), (Stash, "UniqueFlasks", "flask"), (Stash, "UniqueCharms", "flask"),
        (Stash, "UniqueSanctumRelics", "sanctum"), (Stash, "UniqueTablets", "map"), (Stash, "PrecursorTablets", "map")
    };

    /// <summary>All prices of a league in Exalted Orbs, or null when it has no Divine Orb price yet.</summary>
    public async Task<LeaguePrices?> Prices(string league, CancellationToken ct = default)
    {
        var items = new List<PricedItem>();
        var pictures = new SortedSet<string>(StringComparer.Ordinal);
        // Each section has its own slightly different rates, so all of them go through Divine Orbs and
        // back to Exalted Orbs at the currency section's rate, which comes first.
        double exaltedPerDivine = 0;
        foreach (var (path, type, category) in Sections)
        {
            // Older leagues lack the newer sections.
            if (await Economy($"{path}?league={Uri.EscapeDataString(league)}&type={type}", ct) is not { } text) continue;
            using var d = JsonDocument.Parse(text);
            var root = d.RootElement;
            if (root.GetProperty("lines").GetArrayLength() == 0) continue;
            var core = root.GetProperty("core");
            double Rate(string orb) => core.GetProperty("primary").GetString() == orb ? 1 : Number(core.GetProperty("rates"), orb);
            if (Rate("divine") <= 0) continue;
            if (type == "Currency") exaltedPerDivine = Rate("exalted") / Rate("divine");
            if (exaltedPerDivine <= 0) return null;
            var toExalted = Rate("divine") * exaltedPerDivine;

            if (path == Exchange) items.AddRange(Traded(root, category, toExalted, pictures));
            else if (type == "PrecursorTablets") items.AddRange(Tablets(root, category, toExalted));
            else
                items.AddRange(root.GetProperty("lines").EnumerateArray().Select(l => new PricedItem(
                    Text(l, "name"), Text(l, "baseType"), category, true, Number(l, "primaryValue") * toExalted, (int)Number(l, "listingCount"), Text(l, "icon"))));
        }
        return items.Any(i => i.Price > 0) ? new(league, DateTime.UtcNow, items, pictures.ToList()) : null;
    }

    static IEnumerable<PricedItem> Traded(JsonElement root, string category, double toExalted, ISet<string> pictures)
    {
        var about = root.GetProperty("items").EnumerateArray().ToDictionary(i => Text(i, "id"), i => (Name: Text(i, "name"), Kind: Text(i, "category")));
        foreach (var l in root.GetProperty("lines").EnumerateArray())
        {
            if (!about.TryGetValue(Text(l, "id"), out var item)) continue;
            double value = Number(l, "primaryValue"), volume = Number(l, "volumePrimaryValue");
            // These are traded in bulk rather than listed, so count how many changed hands.
            var traded = value > 0 ? (int)Math.Min(int.MaxValue, Math.Round(volume / value)) : 0;
            if (category is "ritual" or "idol" || item.Kind == "Ritual" || item.Name == "Head of the King") pictures.Add(item.Name);
            // Rounded prices would leave an Exalted Orb a little above or below one Exalted Orb.
            yield return new(item.Name, item.Name, category, false, item.Name == "Exalted Orb" ? 1 : value * toExalted, traded);
        }
    }

    // Priced per rarity, but a rule covers them all: use the cheapest that more than a few people sell.
    static IEnumerable<PricedItem> Tablets(JsonElement root, string category, double toExalted) =>
        root.GetProperty("lines").EnumerateArray().Where(l => Number(l, "primaryValue") > 0).GroupBy(l => Text(l, "baseType"))
            .Select(g => g.OrderBy(l => Number(l, "listingCount") < 5).ThenBy(l => Number(l, "primaryValue")).First())
            .Select(l => new PricedItem(Text(l, "baseType"), Text(l, "baseType"), category, false, Number(l, "primaryValue") * toExalted, (int)Number(l, "listingCount")));

    static string Text(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

    /// <summary>One answer from poe.ninja's economy API, or null when the league does not have it.</summary>
    async Task<string?> Economy(string path, CancellationToken ct)
    {
        await Task.Delay(pause, ct);
        using var r = await web.Send(Api + path, ct: ct);
        return r.StatusCode == HttpStatusCode.NotFound ? null : await r.Content.ReadAsStringAsync(ct);
    }

    static double Number(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v)) return 0;
        return v.ValueKind switch
        {
            JsonValueKind.Number => v.GetDouble(),
            JsonValueKind.String => double.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : 0,
            _ => 0
        };
    }
}
