using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Poe2Multitool;

/// <summary>The leagues there are prices for, current challenge league first.</summary>
public sealed record PriceIndex(List<PricedLeague> Leagues);

/// <param name="File">Its price list, or null when it has none yet.</param>
public sealed record PricedLeague(string Name, string? File);

/// <param name="Collected">When the prices were read from poe.ninja, in UTC.</param>
/// <param name="GamePictures">Items whose picture has to come from the game's data.</param>
public sealed record LeaguePrices(string League, DateTime Collected, List<PricedItem> Items, List<string> GamePictures);

/// <summary>
/// The files src/Collector writes and the app reads. Versions already downloaded keep reading them, so a change they could
/// not read needs a new folder beside v1.
/// </summary>
public static class PriceFeed
{
    public const string Folder = "v1", IndexFile = "index.json";
    /// <summary>The "prices" branch of this project, which only ever holds the latest prices.</summary>
    public const string Address = "https://raw.githubusercontent.com/khaiyah-1201/POE2-Multitool/prices/" + Folder + "/";

    static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string FileName(string league) => Regex.Replace(league.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-') + ".json";
    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Json);
    public static T Read<T>(string text)
    {
        try { return JsonSerializer.Deserialize<T>(text, Json) ?? throw new JsonException(); }
        catch (JsonException) { throw new InvalidOperationException("The price list is damaged. Will try again at the next update."); }
    }
}
