namespace MarketData.Core.Models;

/// <summary>
/// The product of the aggregation layer: a single consolidated view built from
/// many venues. This is the value a raw exchange API does NOT give you —
/// best bid/ask across venues, the resulting spread, a size-weighted VWAP,
/// and a cross-exchange dispersion (arbitrage) signal, plus data-quality flags.
/// </summary>
public sealed record ConsolidatedQuote
{
    public required string Symbol { get; init; }

    /// <summary>Highest bid across venues (best price to sell into).</summary>
    public decimal? BestBid { get; init; }
    public string? BestBidExchange { get; init; }

    /// <summary>Lowest ask across venues (best price to buy at).</summary>
    public decimal? BestAsk { get; init; }
    public string? BestAskExchange { get; init; }

    /// <summary>Consolidated mid = (best bid + best ask) / 2.</summary>
    public decimal? Mid { get; init; }

    /// <summary>Consolidated spread = best ask - best bid.</summary>
    public decimal? Spread { get; init; }

    /// <summary>Consolidated spread in basis points of mid.</summary>
    public decimal? SpreadBps { get; init; }

    /// <summary>Size-weighted average mid across venues (a simple consolidated VWAP).</summary>
    public decimal? Vwap { get; init; }

    /// <summary>
    /// Cross-exchange dispersion in bps: (max last - min last) / mid * 10000.
    /// A large value flags a potential arbitrage / data issue between venues.
    /// </summary>
    public decimal? ArbSpreadBps { get; init; }

    /// <summary>How many venues contributed to this consolidation.</summary>
    public int SourceCount { get; init; }

    /// <summary>Venues whose quote was too old to trust (excluded from best price).</summary>
    public IReadOnlyList<string> StaleExchanges { get; init; } = [];

    /// <summary>Venues whose last price was a statistical outlier vs the median.</summary>
    public IReadOnlyList<string> OutlierExchanges { get; init; } = [];

    public DateTimeOffset Timestamp { get; init; }

    /// <summary>The underlying per-venue quotes that fed this consolidation.</summary>
    public IReadOnlyList<UnifiedQuote> Sources { get; init; } = [];
}
