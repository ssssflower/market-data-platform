using System.Globalization;
using MarketData.Core.Abstractions;
using MarketData.Core.Models;
using MarketData.Core.Normalization;

namespace MarketData.Api.Adapters;

/// <summary>Coinbase Exchange public REST adapter (no API key required for market data).</summary>
public sealed class CoinbaseAdapter(HttpClient http, ILogger<CoinbaseAdapter> log) : IExchangeAdapter
{
    public string Name => "coinbase";

    public async Task<UnifiedQuote?> GetQuoteAsync(string canonicalSymbol, CancellationToken ct = default)
    {
        try
        {
            var sym = SymbolMapper.ToCoinbase(canonicalSymbol);
            using var doc = await http.GetFromJsonDocAsync(
                $"https://api.exchange.coinbase.com/products/{sym}/ticker", ct);
            if (doc is null) return null;
            var r = doc.RootElement;
            return new UnifiedQuote
            {
                Symbol = canonicalSymbol,
                Exchange = Name,
                Bid = Dec(r, "bid"),
                Ask = Dec(r, "ask"),
                Last = Dec(r, "price"),
                Timestamp = DateTimeOffset.UtcNow,
            };
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "coinbase quote failed for {Symbol}", canonicalSymbol);
            return null;
        }
    }

    // Candles come from the primary adapter; Coinbase candles are omitted to keep the demo lean.
    public Task<IReadOnlyList<Candle>> GetCandlesAsync(string canonicalSymbol, int limit = 200, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<Candle>>([]);

    private static decimal? Dec(System.Text.Json.JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) && decimal.TryParse(v.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : null;
}
