using System.Globalization;
using System.Text.Json;
using MarketData.Core.Abstractions;
using MarketData.Core.Models;
using MarketData.Core.Normalization;

namespace MarketData.Api.Adapters;

/// <summary>Binance public REST adapter (no API key required for market data).</summary>
public sealed class BinanceAdapter(HttpClient http, ILogger<BinanceAdapter> log) : IExchangeAdapter
{
    public string Name => "binance";

    public async Task<UnifiedQuote?> GetQuoteAsync(string canonicalSymbol, CancellationToken ct = default)
    {
        try
        {
            var sym = SymbolMapper.ToBinance(canonicalSymbol);
            // One call returns last + top-of-book bid/ask with sizes.
            using var doc = await http.GetFromJsonDocAsync(
                $"https://api.binance.com/api/v3/ticker/24hr?symbol={sym}", ct);
            if (doc is null) return null;
            var r = doc.RootElement;
            return new UnifiedQuote
            {
                Symbol = canonicalSymbol,
                Exchange = Name,
                Bid = Dec(r, "bidPrice"),
                BidSize = Dec(r, "bidQty"),
                Ask = Dec(r, "askPrice"),
                AskSize = Dec(r, "askQty"),
                Last = Dec(r, "lastPrice"),
                Timestamp = DateTimeOffset.UtcNow,
            };
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "binance quote failed for {Symbol}", canonicalSymbol);
            return null; // the aggregator treats this as "venue unavailable" (failover)
        }
    }

    public async Task<IReadOnlyList<Candle>> GetCandlesAsync(string canonicalSymbol, int limit = 200, CancellationToken ct = default)
    {
        try
        {
            var sym = SymbolMapper.ToBinance(canonicalSymbol);
            using var doc = await http.GetFromJsonDocAsync(
                $"https://api.binance.com/api/v3/klines?symbol={sym}&interval=1m&limit={Math.Clamp(limit, 1, 1000)}", ct);
            if (doc is null) return [];
            var list = new List<Candle>();
            foreach (var k in doc.RootElement.EnumerateArray())
            {
                // [ openTime, open, high, low, close, volume, ... ]
                list.Add(new Candle
                {
                    Symbol = canonicalSymbol,
                    OpenTime = DateTimeOffset.FromUnixTimeMilliseconds(k[0].GetInt64()),
                    Open = ParseDec(k[1].GetString()),
                    High = ParseDec(k[2].GetString()),
                    Low = ParseDec(k[3].GetString()),
                    Close = ParseDec(k[4].GetString()),
                    Volume = ParseDec(k[5].GetString()),
                });
            }
            return list;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "binance candles failed for {Symbol}", canonicalSymbol);
            return [];
        }
    }

    private static decimal? Dec(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) && decimal.TryParse(v.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : null;

    private static decimal ParseDec(string? s) =>
        decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : 0m;
}
