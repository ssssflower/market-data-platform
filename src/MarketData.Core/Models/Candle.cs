namespace MarketData.Core.Models;

/// <summary>Normalized OHLCV bar, used by history endpoints and the analytics/backtest layer.</summary>
public sealed record Candle
{
    public required string Symbol { get; init; }
    public DateTimeOffset OpenTime { get; init; }
    public decimal Open { get; init; }
    public decimal High { get; init; }
    public decimal Low { get; init; }
    public decimal Close { get; init; }
    public decimal Volume { get; init; }
}
