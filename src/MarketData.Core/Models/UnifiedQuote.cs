namespace MarketData.Core.Models;

/// <summary>
/// A single venue's top-of-book quote, already normalized into one schema
/// regardless of which exchange it came from. This is the "normalization" layer:
/// every adapter maps its raw payload into this shape.
/// </summary>
public sealed record UnifiedQuote
{
    /// <summary>Canonical symbol, e.g. "BTC-USD" (not the exchange-specific ticker).</summary>
    public required string Symbol { get; init; }

    /// <summary>Source venue, e.g. "binance", "coinbase", "kraken", "mock".</summary>
    public required string Exchange { get; init; }

    public decimal? Bid { get; init; }
    public decimal? BidSize { get; init; }
    public decimal? Ask { get; init; }
    public decimal? AskSize { get; init; }
    public decimal? Last { get; init; }

    /// <summary>Venue timestamp in UTC (when the quote was produced / fetched).</summary>
    public DateTimeOffset Timestamp { get; init; }

    /// <summary>Mid price from this venue; falls back to last when the book is one-sided.</summary>
    public decimal? Mid =>
        Bid is { } b && Ask is { } a ? (b + a) / 2m : Last;
}
