namespace Poe2Multitool;

/// <summary>
/// Reads the prices of every league and writes them to a folder. GitHub runs this once an hour
/// (.github/workflows/prices.yml) and publishes the result for every copy of the app.
/// </summary>
public static class Collector
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            foreach (var (file, text) in await Collect(new NinjaClient()))
            {
                Directory.CreateDirectory(args[0]);
                await File.WriteAllTextAsync(Path.Combine(args[0], file), text);
                Console.WriteLine($"{file}: {text.Length / 1024} KB");
            }
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine("Nothing published: " + e.Message); return 1; }
    }

    /// <summary>
    /// The files to publish. Any failed download throws, so the last good prices stay up rather than a list with holes.
    /// </summary>
    public static async Task<Dictionary<string, string>> Collect(NinjaClient ninja)
    {
        var files = new Dictionary<string, string>();
        var leagues = new List<PricedLeague>();
        foreach (var league in await ninja.Leagues())
        {
            var file = PriceFeed.FileName(league.Name);
            var prices = await ninja.Prices(league.Name);
            if (prices is not null) files[file] = PriceFeed.Write(prices);
            leagues.Add(new(league.Name, prices is null ? null : file));
        }
        if (files.Count == 0) throw new InvalidOperationException("No league has prices.");
        files[PriceFeed.IndexFile] = PriceFeed.Write(new PriceIndex(leagues));
        return files;
    }
}
