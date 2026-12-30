using MarketData.Core.Models;

namespace MarketData.Core.Abstractions;

/// <summary>
/// One adapter per venue. Each adapter is responsible for talking to its
/// exchange and mapping the raw response into the unified schema. The rest of
/// the platform never sees venue-specific formats — that is the whole point of
/// the normalization layer.
/// </summary>
public interface IExchangeAdapter
{
    /// <summary>Venue id, e.g. "binance".</summary>
    string Name { get; }

    /// <summary>
    /// Fetch the current top-of-book quote for a canonical symbol (e.g. "BTC-USD").
    /// Returns null if this venue does not list the symbol or the call failed —
    /// the aggregator treats a null as "this source is unavailable right now".
    /// </summary>
    Task<UnifiedQuote?> GetQuoteAsync(string canonicalSymbol, CancellationToken ct = default);

    /// <summary>Fetch recent OHLCV candles for a canonical symbol.</summary>
    Task<IReadOnlyList<Candle>> GetCandlesAsync(string canonicalSymbol, int limit = 200, CancellationToken ct = default);
}
