using System.Text.Json;

namespace Poe2Multitool;

/// <summary>
/// Reads the prices this project publishes on GitHub. poe.ninja asks programs not to call it from every user's PC, so
/// src/Collector does that once an hour for everyone. Nothing in the app may ask poe.ninja itself.
/// </summary>
public sealed class PriceClient
{
    const string RePoE = "https://repoe-fork.github.io/poe2/";
    const string NeverSink = "https://raw.githubusercontent.com/NeverSinkDev/NeverSink-Filter-for-PoE2/main/NeverSink%27s%20filter%202%20-%202-SEMI-STRICT.filter";
    readonly Web web;

    public PriceClient(HttpMessageHandler? handler = null) => web = new(handler);

    /// <summary>The first league is the current challenge league.</summary>
    public async Task<List<League>> Leagues(CancellationToken ct = default) =>
        (await Index(ct)).Leagues.Select((l, n) => new League(l.Name, n == 0)).ToList();

    async Task<PriceIndex> Index(CancellationToken ct) => PriceFeed.Read<PriceIndex>(await Feed(PriceFeed.IndexFile, ct));

    /// <summary>All prices in Exalted Orbs. Pictures are for the items the Ritual window can show.</summary>
    public async Task<(List<PricedItem> Items, DateTime Collected)> Prices(string league, IReadOnlyDictionary<string, string> pictures, CancellationToken ct = default)
    {
        if ((await Index(ct)).Leagues.FirstOrDefault(l => l.Name == league)?.File is not { } file) throw new InvalidOperationException($"No prices yet for {league}.");
        // The name goes into an address, so take nothing but a plain file name.
        if (file != PriceFeed.FileName(league)) throw new InvalidOperationException("The price list is damaged. Will try again at the next update.");
        var prices = PriceFeed.Read<LeaguePrices>(await Feed(file, ct));
        var drawn = prices.GamePictures.ToHashSet();
        return (prices.Items.Select(i => !i.IsUnique && drawn.Contains(i.Name) ? i with { IconUrl = pictures.GetValueOrDefault(i.Name) } : i).ToList(), prices.Collected);
    }

    // GitHub keeps each file for five minutes too, so asking sooner would only give the same answer.
    static readonly TimeSpan Fresh = TimeSpan.FromMinutes(5);
    readonly Dictionary<string, (string Text, DateTime At)> seen = new();

    async Task<string> Feed(string file, CancellationToken ct)
    {
        if (seen.TryGetValue(file, out var last) && DateTime.UtcNow - last.At < Fresh) return last.Text;
        var text = await web.GetText(PriceFeed.Address + file, ct);
        seen[file] = (text, DateTime.UtcNow);
        return text;
    }

    /// <summary>
    /// Every item base name in the game, with the address of its picture where there is one, as "name, tab, address" lines.
    /// One unknown name makes the game reject a whole filter.
    /// </summary>
    public async Task<string> BaseItems(CancellationToken ct = default)
    {
        using var d = JsonDocument.Parse(await web.GetText(RePoE + "base_items.min.json", ct));
        var found = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var p in d.RootElement.EnumerateObject())
        {
            var name = Text(p.Value, "name");
            if (string.IsNullOrWhiteSpace(name)) continue;
            var art = p.Value.TryGetProperty("visual_identity", out var v) && v.ValueKind == JsonValueKind.Object ? Text(v, "dds_file") : "";
            if (!found.TryGetValue(name, out var before) || before == "")
                found[name] = art.EndsWith(".dds") ? RePoE + string.Join('/', art[..^4].Split('/').Select(Uri.EscapeDataString)) + ".png" : "";
        }
        return string.Join('\n', found.Select(f => $"{f.Key}\t{f.Value}"));
    }

    /// <summary>The game's bases and mods, cut down to what CraftBook needs.</summary>
    public async Task<string> CraftData(CancellationToken ct = default)
    {
        using var bases = JsonDocument.Parse(await web.GetText(RePoE + "base_items.min.json", ct));
        using var mods = JsonDocument.Parse(await web.GetText(RePoE + "mods.min.json", ct));
        return CraftBook.Compact(bases.RootElement, mods.RootElement);
    }

    /// <summary>NeverSink's official semi-strict filter, for people without a filter of their own.</summary>
    public Task<string> OfficialFilter(CancellationToken ct = default) => web.GetText(NeverSink, ct);

    public Task<byte[]> Icon(string url, CancellationToken ct = default) => web.GetBytes(url, ct);

    static string Text(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
}
