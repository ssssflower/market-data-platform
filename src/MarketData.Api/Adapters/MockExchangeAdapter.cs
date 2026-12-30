using MarketData.Api.Services;
using MarketData.Core.Abstractions;
using MarketData.Core.Models;

namespace MarketData.Api.Adapters;

/// <summary>
/// A simulated venue for the default zero-config demo. Each instance represents
/// one "exchange" with its own price bias and spread, all reading the shared
/// <see cref="PriceOracle"/> so the consolidation across venues is realistic.
/// </summary>
public sealed class MockExchangeAdapter(string name, decimal biasBps, decimal halfSpreadBps, PriceOracle oracle)
    : IExchangeAdapter
{
    public string Name => name;

    public Task<UnifiedQuote?> GetQuoteAsync(string canonicalSymbol, CancellationToken ct = default)
    {
        var mid = oracle.BasePrice(canonicalSymbol) * (1m + biasBps / 10_000m);
        var half = mid * (halfSpreadBps / 10_000m);
        var q = new UnifiedQuote
        {
            Symbol = canonicalSymbol,
            Exchange = name,
            Bid = Math.Round(mid - half, 2),
            Ask = Math.Round(mid + half, 2),
            Last = Math.Round(mid, 2),
            BidSize = Math.Round(0.5m + (decimal)Random.Shared.NextDouble() * 2m, 3),
            AskSize = Math.Round(0.5m + (decimal)Random.Shared.NextDouble() * 2m, 3),
            Timestamp = DateTimeOffset.UtcNow,
        };
        return Task.FromResult<UnifiedQuote?>(q);
    }

    public Task<IReadOnlyList<Candle>> GetCandlesAsync(string canonicalSymbol, int limit = 200, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var mid = oracle.BasePrice(canonicalSymbol);
        var candles = new List<Candle>(limit);
        var rnd = new Random(canonicalSymbol.GetHashCode());
        var price = mid;
        // Walk backwards to synthesize a plausible 1-minute history, then reverse.
        for (int i = 0; i < limit; i++)
        {
            var open = price;
            var move = (decimal)(rnd.NextDouble() - 0.5) * price * 0.004m;
            var close = Math.Max(0.01m, open + move);
            var high = Math.Max(open, close) * (1m + (decimal)rnd.NextDouble() * 0.002m);
            var low = Math.Min(open, close) * (1m - (decimal)rnd.NextDouble() * 0.002m);
            candles.Add(new Candle
            {
                Symbol = canonicalSymbol,
                OpenTime = now.AddMinutes(-(limit - i)),
                Open = Math.Round(open, 2),
                High = Math.Round(high, 2),
                Low = Math.Round(low, 2),
                Close = Math.Round(close, 2),
                Volume = Math.Round((decimal)rnd.NextDouble() * 50m, 3),
            });
            price = close;
        }
        return Task.FromResult<IReadOnlyList<Candle>>(candles);
    }
}
