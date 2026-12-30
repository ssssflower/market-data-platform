namespace MarketData.Api.Services;

/// <summary>
/// Drives the mock mode: a thread-safe random-walk price generator so the demo
/// is "alive" (prices move on every poll) without hitting any external API.
/// All mock venues read from this one oracle and add their own small bias,
/// which is what makes the consolidated best-bid/ask and cross-venue spread
/// meaningful in the demo.
/// </summary>
public sealed class PriceOracle
{
    private readonly Dictionary<string, (decimal Price, DateTimeOffset At)> _state = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, decimal> _seed = new(StringComparer.OrdinalIgnoreCase)
    {
        ["BTC-USD"] = 100_000m,
        ["ETH-USD"] = 3_500m,
        ["SOL-USD"] = 180m,
    };
    private readonly Random _rnd = new();
    private readonly Lock _lock = new();

    public decimal BasePrice(string symbol)
    {
        lock (_lock)
        {
            var now = DateTimeOffset.UtcNow;
            if (!_state.TryGetValue(symbol, out var s))
            {
                var seed = _seed.TryGetValue(symbol, out var v) ? v : 100m;
                _state[symbol] = (seed, now);
                return seed;
            }

            // Random walk with ~2 bps/second volatility, time-scaled between polls.
            var dt = Math.Clamp((now - s.At).TotalSeconds, 0, 5);
            var step = (decimal)(_rnd.NextDouble() - 0.5) * 2m * (decimal)dt * s.Price * 0.0002m;
            var price = Math.Max(0.01m, s.Price + step);
            _state[symbol] = (price, now);
            return price;
        }
    }
}
