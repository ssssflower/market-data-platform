namespace MarketData.Api.Config;

/// <summary>Runtime configuration (bound from the "MarketData" section of appsettings).</summary>
public sealed class MarketDataOptions
{
    public const string Section = "MarketData";

    /// <summary>"mock" (default, zero-config, no network) or "live" (real exchange public APIs).</summary>
    public string Mode { get; set; } = "mock";

    /// <summary>Fallback symbols used when configuration supplies none.</summary>
    public static readonly string[] DefaultSymbols = ["BTC-USD", "ETH-USD", "SOL-USD"];

    /// <summary>
    /// Canonical symbols the API exposes. Defaults to empty so that configuration
    /// *replaces* the list rather than appending to it (a .NET config-binding quirk
    /// with collections); the empty case is back-filled with <see cref="DefaultSymbols"/>.
    /// </summary>
    public string[] Symbols { get; set; } = [];

    /// <summary>A venue quote older than this is excluded from the consolidated best price.</summary>
    public int StaleSeconds { get; set; } = 10;

    /// <summary>A venue whose last price deviates from the median by more than this is flagged as an outlier.</summary>
    public decimal OutlierBps { get; set; } = 100m;

    public bool IsLive => string.Equals(Mode, "live", StringComparison.OrdinalIgnoreCase);
}
