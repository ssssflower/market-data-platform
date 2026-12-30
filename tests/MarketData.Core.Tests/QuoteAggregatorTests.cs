using MarketData.Core.Aggregation;
using MarketData.Core.Models;
using Xunit;

namespace MarketData.Core.Tests;

public class QuoteAggregatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static UnifiedQuote Q(string ex, decimal bid, decimal ask, decimal last,
        decimal bidSz = 1, decimal askSz = 1, int ageSec = 0) => new()
    {
        Symbol = "BTC-USD",
        Exchange = ex,
        Bid = bid,
        Ask = ask,
        Last = last,
        BidSize = bidSz,
        AskSize = askSz,
        Timestamp = Now.AddSeconds(-ageSec)
    };

    [Fact]
    public void Picks_highest_bid_and_lowest_ask_across_venues()
    {
        var c = QuoteAggregator.Consolidate("BTC-USD", new[]
        {
            Q("binance", bid: 100_000, ask: 100_020, last: 100_010),
            Q("coinbase", bid: 100_005, ask: 100_030, last: 100_015), // best bid
            Q("kraken", bid: 99_990, ask: 100_015, last: 100_000),    // best ask
        }, Now);

        Assert.Equal(100_005, c.BestBid);
        Assert.Equal("coinbase", c.BestBidExchange);
        Assert.Equal(100_015, c.BestAsk);
        Assert.Equal("kraken", c.BestAskExchange);
        Assert.Equal(100_010, c.Mid);
        Assert.Equal(10, c.Spread);
        Assert.Equal(3, c.SourceCount);
    }

    [Fact]
    public void Spread_in_bps_is_relative_to_mid()
    {
        var c = QuoteAggregator.Consolidate("BTC-USD", new[]
        {
            Q("a", bid: 100_000, ask: 100_020, last: 100_010),
        }, Now);
        // spread 20 on mid 100010 -> ~2.0 bps
        Assert.NotNull(c.SpreadBps);
        Assert.Equal(2.0m, Math.Round(c.SpreadBps!.Value, 1));
    }

    [Fact]
    public void Stale_venue_is_excluded_from_best_price_and_reported()
    {
        var c = QuoteAggregator.Consolidate("BTC-USD", new[]
        {
            Q("fresh", bid: 100_000, ask: 100_020, last: 100_010, ageSec: 0),
            Q("stale", bid: 200_000, ask: 200_010, last: 200_000, ageSec: 60), // old & crazy, must be ignored
        }, Now, staleAfter: TimeSpan.FromSeconds(10));

        Assert.Equal(100_000, c.BestBid);
        Assert.Equal("fresh", c.BestBidExchange);
        Assert.Contains("stale", c.StaleExchanges);
        Assert.Equal(1, c.SourceCount);
    }

    [Fact]
    public void Outlier_venue_is_flagged_and_excluded()
    {
        // Three agree near 100k, one is ~5% off -> outlier beyond 100 bps.
        var c = QuoteAggregator.Consolidate("BTC-USD", new[]
        {
            Q("a", bid: 100_000, ask: 100_010, last: 100_005),
            Q("b", bid: 100_002, ask: 100_012, last: 100_007),
            Q("c", bid: 100_001, ask: 100_011, last: 100_006),
            Q("bad", bid: 105_000, ask: 105_010, last: 105_000),
        }, Now, outlierBps: 100m);

        Assert.Contains("bad", c.OutlierExchanges);
        Assert.Equal(3, c.SourceCount);
        Assert.DoesNotContain("bad", new[] { c.BestBidExchange, c.BestAskExchange });
    }

    [Fact]
    public void Vwap_is_size_weighted()
    {
        // mid 100 with weight 1, mid 200 with weight 9 -> VWAP = (100*1 + 200*9)/10 = 190
        var c = QuoteAggregator.Consolidate("X-USD", new[]
        {
            new UnifiedQuote { Symbol = "X-USD", Exchange = "a", Bid = 99, Ask = 101, Last = 100, BidSize = 0.5m, AskSize = 0.5m, Timestamp = Now },
            new UnifiedQuote { Symbol = "X-USD", Exchange = "b", Bid = 199, Ask = 201, Last = 200, BidSize = 4.5m, AskSize = 4.5m, Timestamp = Now },
        }, Now);

        Assert.NotNull(c.Vwap);
        Assert.Equal(190m, Math.Round(c.Vwap!.Value, 4));
    }

    [Fact]
    public void Cross_exchange_dispersion_is_reported_in_bps()
    {
        // last spread across venues: 100020 - 100000 = 20 on mid ~100010 -> ~2 bps
        var c = QuoteAggregator.Consolidate("BTC-USD", new[]
        {
            Q("a", bid: 100_000, ask: 100_020, last: 100_000),
            Q("b", bid: 100_000, ask: 100_020, last: 100_020),
        }, Now);

        Assert.NotNull(c.ArbSpreadBps);
        Assert.Equal(2.0m, Math.Round(c.ArbSpreadBps!.Value, 1));
    }

    [Fact]
    public void Empty_input_produces_empty_consolidation_without_throwing()
    {
        var c = QuoteAggregator.Consolidate("BTC-USD", Array.Empty<UnifiedQuote>(), Now);
        Assert.Equal(0, c.SourceCount);
        Assert.Null(c.BestBid);
        Assert.Null(c.Mid);
    }
}
