"""
A compact, honest SMA-crossover backtester.

Long-only: hold the asset while the fast SMA is above the slow SMA, otherwise be
flat. The signal is shifted one bar forward so a decision made on bar t is only
acted on at bar t+1 (no look-ahead bias). Returns a metrics dict plus the equity
curve, and always reports buy & hold alongside so the strategy is judged fairly.
"""
from __future__ import annotations

import numpy as np
import pandas as pd

# 1-minute bars on a 24/7 crypto market -> minutes per year. Override per data frequency.
MINUTES_PER_YEAR = 365 * 24 * 60


def sma_crossover(
    closes: list[float],
    fast: int = 10,
    slow: int = 30,
    periods_per_year: int = MINUTES_PER_YEAR,
) -> dict:
    if fast >= slow:
        raise ValueError("fast period must be smaller than slow period")

    s = pd.Series(closes, dtype="float64")
    n = len(s)

    fast_ma = s.rolling(fast).mean()
    slow_ma = s.rolling(slow).mean()

    # 1 while fast>slow else 0; shift(1) => act on the next bar (no look-ahead).
    signal = (fast_ma > slow_ma).astype("float64")
    position = signal.shift(1).fillna(0.0)

    ret = s.pct_change().fillna(0.0)
    strat_ret = position * ret

    equity = (1.0 + strat_ret).cumprod()
    buyhold = (1.0 + ret).cumprod()

    trades = int((position.diff().abs() > 0).sum())

    total_return = float(equity.iloc[-1] - 1.0) if n else 0.0
    bh_return = float(buyhold.iloc[-1] - 1.0) if n else 0.0

    std = float(strat_ret.std(ddof=0))
    sharpe = float(np.sqrt(periods_per_year) * strat_ret.mean() / std) if std > 0 else 0.0

    roll_max = equity.cummax()
    drawdown = equity / roll_max - 1.0
    max_dd = float(drawdown.min()) if n else 0.0

    in_pos = strat_ret[position > 0]
    win_rate = float((in_pos > 0).mean()) if len(in_pos) > 0 else 0.0

    return {
        "fast": fast,
        "slow": slow,
        "bars": n,
        "trades": trades,
        "total_return_pct": round(total_return * 100, 4),
        "buy_hold_return_pct": round(bh_return * 100, 4),
        "sharpe": round(sharpe, 4),
        "max_drawdown_pct": round(max_dd * 100, 4),
        "win_rate_pct": round(win_rate * 100, 4),
        "equity_curve": [None if pd.isna(x) else round(float(x), 6) for x in equity.tolist()],
    }
