using System.Globalization;
using System.Text.Json;
using MarketData.Core.Abstractions;
using MarketData.Core.Models;
using MarketData.Core.Normalization;

namespace MarketData.Api.Adapters;

/// <summary>Kraken public REST adapter (no API key required for market data).</summary>
public sealed class KrakenAdapter(HttpClient http, ILogger<KrakenAdapter> log) : IExchangeAdapter
{
    public string Name => "kraken";

    public async Task<UnifiedQuote?> GetQuoteAsync(string canonicalSymbol, CancellationToken ct = default)
    {
        try
        {
            var sym = SymbolMapper.ToKraken(canonicalSymbol);
            using var doc = await http.GetFromJsonDocAsync(
                $"https://api.kraken.com/0/public/Ticker?pair={sym}", ct);
            if (doc is null) return null;

            // Kraken returns { error:[], result: { "<venue pair key>": { a:[ask,..], b:[bid,..], c:[last,..] } } }
            if (!doc.RootElement.TryGetProperty("result", out var result)) return null;
            JsonElement t = default;
            var found = false;
            foreach (var p in result.EnumerateObject()) { t = p.Value; found = true; break; }
            if (!found) return null;

            return new UnifiedQuote
            {
                Symbol = canonicalSymbol,
                Exchange = Name,
                Bid = Arr0(t, "b"),
                BidSize = Arr2(t, "b"),
                Ask = Arr0(t, "a"),
                AskSize = Arr2(t, "a"),
                Last = Arr0(t, "c"),
                Timestamp = DateTimeOffset.UtcNow,
            };
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "kraken quote failed for {Symbol}", canonicalSymbol);
            return null;
        }
    }

    public Task<IReadOnlyList<Candle>> GetCandlesAsync(string canonicalSymbol, int limit = 200, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<Candle>>([]);

    // a/b/c are arrays like ["price","wholeLotVolume","lotVolume"]; index 0 = price, index 2 = size.
    private static decimal? Arr0(JsonElement t, string key) => ArrIdx(t, key, 0);
    private static decimal? Arr2(JsonElement t, string key) => ArrIdx(t, key, 2);

    private static decimal? ArrIdx(JsonElement t, string key, int idx)
    {
        if (!t.TryGetProperty(key, out var arr) || arr.ValueKind != JsonValueKind.Array || arr.GetArrayLength() <= idx)
            return null;
        return decimal.TryParse(arr[idx].GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : null;
    }
}
