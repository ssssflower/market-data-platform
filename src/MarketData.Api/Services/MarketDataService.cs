using MarketData.Api.Config;
using MarketData.Core.Abstractions;
using MarketData.Core.Aggregation;
using MarketData.Core.Models;
using Microsoft.Extensions.Options;

namespace MarketData.Api.Services;

/// <summary>
/// Orchestration layer: fans out to every venue adapter in parallel, then hands
/// the results to the pure <see cref="QuoteAggregator"/>. A failing venue simply
/// returns null and is transparently excluded (failover), so the consolidated
/// feed stays up as long as any one venue is reachable.
/// </summary>
public sealed class MarketDataService(IEnumerable<IExchangeAdapter> adapters, IOptions<MarketDataOptions> options)
{
    private readonly IReadOnlyList<IExchangeAdapter> _adapters = adapters.ToList();
    private readonly MarketDataOptions _o = options.Value;

    public IReadOnlyList<string> Symbols => _o.Symbols;
    public IReadOnlyList<string> Venues => _adapters.Select(a => a.Name).ToList();

    public bool IsKnownSymbol(string symbol) =>
        _o.Symbols.Any(s => string.Equals(s, symbol, StringComparison.OrdinalIgnoreCase));

    public async Task<IReadOnlyList<UnifiedQuote>> GetQuotesAsync(string symbol, CancellationToken ct = default)
    {
        var results = await Task.WhenAll(_adapters.Select(a => SafeQuote(a, symbol, ct)));
        return results.Where(q => q is not null).Select(q => q!).ToList();
    }

    public async Task<ConsolidatedQuote> GetConsolidatedAsync(string symbol, CancellationToken ct = default)
    {
        var quotes = await GetQuotesAsync(symbol, ct);
        return QuoteAggregator.Consolidate(
            symbol, quotes, DateTimeOffset.UtcNow,
            TimeSpan.FromSeconds(_o.StaleSeconds), _o.OutlierBps);
    }

    public async Task<IReadOnlyList<Candle>> GetCandlesAsync(string symbol, int limit, CancellationToken ct = default)
    {
        foreach (var a in _adapters)
        {
            var c = await a.GetCandlesAsync(symbol, limit, ct);
            if (c.Count > 0) return c;
        }
        return [];
    }

    private static async Task<UnifiedQuote?> SafeQuote(IExchangeAdapter a, string symbol, CancellationToken ct)
    {
        try { return await a.GetQuoteAsync(symbol, ct); }
        catch { return null; } // belt-and-suspenders: never let one venue break the fan-out
    }
}
