import pytest

from app.backtest import sma_crossover


def _trend_up(n=300):
    # A noisy but rising series so a trend-following crossover should profit.
    return [100.0 + i * 0.5 + (3.0 if i % 7 == 0 else -2.0) for i in range(n)]


def test_fast_must_be_below_slow():
    with pytest.raises(ValueError):
        sma_crossover([1, 2, 3], fast=30, slow=10)


def test_uptrend_is_profitable_and_trades():
    r = sma_crossover(_trend_up(), fast=10, slow=30)
    assert r["bars"] == 300
    assert r["trades"] >= 1
    assert r["total_return_pct"] > 0
    assert r["equity_curve"][-1] is not None


def test_metrics_keys_present():
    r = sma_crossover(_trend_up(120), fast=5, slow=20)
    for key in ("sharpe", "max_drawdown_pct", "win_rate_pct", "buy_hold_return_pct"):
        assert key in r
    # Drawdown is never positive.
    assert r["max_drawdown_pct"] <= 0


def test_no_lookahead_flat_start():
    # With a pure uptrend, the strategy cannot be in position on the very first bars
    # (signal is shifted), so equity starts at 1.0.
    r = sma_crossover(_trend_up(50), fast=5, slow=20)
    assert r["equity_curve"][0] == 1.0
