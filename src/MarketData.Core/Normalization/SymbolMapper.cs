namespace MarketData.Core.Normalization;

/// <summary>
/// Maps a canonical symbol ("BASE-QUOTE", e.g. "BTC-USD") to each venue's own
/// ticker convention. Centralizing this is part of the normalization value:
/// callers use one symbol, adapters speak their venue's dialect.
/// </summary>
public static class SymbolMapper
{
    public static (string Base, string Quote) Split(string canonical)
    {
        var parts = (canonical ?? "").ToUpperInvariant().Split('-');
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0)
            throw new ArgumentException($"Invalid canonical symbol '{canonical}', expected BASE-QUOTE (e.g. BTC-USD).");
        return (parts[0], parts[1]);
    }

    /// <summary>Binance quotes crypto in USDT, so USD is mapped to USDT. e.g. BTC-USD -> BTCUSDT.</summary>
    public static string ToBinance(string canonical)
    {
        var (b, q) = Split(canonical);
        if (q == "USD") q = "USDT";
        return $"{b}{q}";
    }

    /// <summary>Coinbase already uses BASE-QUOTE. e.g. BTC-USD -> BTC-USD.</summary>
    public static string ToCoinbase(string canonical)
    {
        var (b, q) = Split(canonical);
        return $"{b}-{q}";
    }

    /// <summary>Kraken calls BTC "XBT". e.g. BTC-USD -> XBTUSD.</summary>
    public static string ToKraken(string canonical)
    {
        var (b, q) = Split(canonical);
        if (b == "BTC") b = "XBT";
        return $"{b}{q}";
    }
}
