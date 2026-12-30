using MarketData.Core.Models;

namespace MarketData.Core.Aggregation;

/// <summary>
/// The heart of the platform. Pure, deterministic, fully unit-tested logic that
/// turns many per-venue quotes into one consolidated view:
///   - drops stale venues,
///   - flags outlier venues (bad feed protection) via median deviation,
///   - computes best bid / best ask and the resulting spread,
///   - computes a size-weighted consolidated VWAP,
///   - computes cross-exchange dispersion (an arbitrage / data-quality signal).
/// A raw exchange API gives you none of this.
/// </summary>
public static class QuoteAggregator
{
    public static ConsolidatedQuote Consolidate(
        string symbol,
        IReadOnlyList<UnifiedQuote> quotes,
        DateTimeOffset now,
        TimeSpan? staleAfter = null,
        decimal outlierBps = 100m)
    {
        staleAfter ??= TimeSpan.FromSeconds(10);
        var all = quotes.Where(q => q is not null).ToList();

        // 1) Staleness filter: a venue that stopped updating must not set the best price.
        var stale = all.Where(q => now - q.Timestamp > staleAfter)
                       .Select(q => q.Exchange).Distinct().ToList();
        var fresh = all.Where(q => now - q.Timestamp <= staleAfter).ToList();

        // 2) Outlier filter: a single bad feed shouldn't poison the consolidation.
        //    Compare each venue's last against the median; drop those beyond outlierBps.
        var outliers = new List<string>();
        var lasts = fresh.Where(q => q.Last is > 0).Select(q => q.Last!.Value).OrderBy(x => x).ToList();
        if (lasts.Count >= 3)
        {
            var median = Median(lasts);
            if (median != 0)
                foreach (var q in fresh.Where(q => q.Last is > 0))
                {
                    var devBps = Math.Abs((q.Last!.Value - median) / median) * 10000m;
                    if (devBps > outlierBps) outliers.Add(q.Exchange);
                }
        }
        var clean = fresh.Where(q => !outliers.Contains(q.Exchange)).ToList();

        // 3) Best bid (highest) / best ask (lowest) across clean venues.
        var bid = clean.Where(q => q.Bid is > 0).OrderByDescending(q => q.Bid).FirstOrDefault();
        var ask = clean.Where(q => q.Ask is > 0).OrderBy(q => q.Ask).FirstOrDefault();
        decimal? bestBid = bid?.Bid, bestAsk = ask?.Ask;
        decimal? mid = bestBid is { } bb && bestAsk is { } ba ? (bb + ba) / 2m : null;
        decimal? spread = bestBid is { } b2 && bestAsk is { } a2 ? a2 - b2 : null;
        decimal? spreadBps = spread is { } s && mid is { } m0 && m0 != 0 ? s / m0 * 10000m : null;

        // 4) Size-weighted consolidated VWAP of per-venue mids.
        decimal? vwap = ComputeVwap(clean);

        // 5) Cross-exchange dispersion on last prices (arbitrage / quality signal).
        decimal? arbBps = null;
        var cleanLasts = clean.Where(q => q.Last is > 0).Select(q => q.Last!.Value).ToList();
        if (cleanLasts.Count >= 2 && mid is { } mm && mm != 0)
            arbBps = (cleanLasts.Max() - cleanLasts.Min()) / mm * 10000m;

        return new ConsolidatedQuote
        {
            Symbol = symbol,
            BestBid = bestBid,
            BestBidExchange = bid?.Exchange,
            BestAsk = bestAsk,
            BestAskExchange = ask?.Exchange,
            Mid = mid,
            Spread = spread,
            SpreadBps = spreadBps,
            Vwap = vwap,
            ArbSpreadBps = arbBps,
            SourceCount = clean.Count,
            StaleExchanges = stale,
            OutlierExchanges = outliers,
            Timestamp = now,
            Sources = all
        };
    }

    private static decimal? ComputeVwap(IReadOnlyList<UnifiedQuote> quotes)
    {
        decimal num = 0, den = 0;
        foreach (var q in quotes)
        {
            if (q.Mid is not { } mid) continue;
            var w = (q.BidSize ?? 0) + (q.AskSize ?? 0);
            if (w <= 0) w = 1m; // equal weight fallback when top-of-book sizes are missing
            num += mid * w;
            den += w;
        }
        return den > 0 ? num / den : null;
    }

    private static decimal Median(IReadOnlyList<decimal> sorted)
    {
        int n = sorted.Count;
        return n % 2 == 1
            ? sorted[n / 2]
            : (sorted[n / 2 - 1] + sorted[n / 2]) / 2m;
    }
}
