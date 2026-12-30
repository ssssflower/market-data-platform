"""
Technical indicators computed with pandas.

Each function takes a plain list of close prices and returns plain Python lists
(aligned 1:1 with the input, leading values are NaN until the lookback is filled).
Keeping these as pure functions makes them trivial to unit-test without any
network or web framework.
"""
from __future__ import annotations

import pandas as pd


def _s(values: list[float]) -> pd.Series:
    return pd.Series(values, dtype="float64")


def sma(values: list[float], period: int = 20) -> list[float]:
    """Simple moving average."""
    return _s(values).rolling(period).mean().tolist()


def ema(values: list[float], period: int = 20) -> list[float]:
    """Exponential moving average."""
    return _s(values).ewm(span=period, adjust=False).mean().tolist()


def rsi(values: list[float], period: int = 14) -> list[float]:
    """Relative Strength Index (Wilder's smoothing)."""
    s = _s(values)
    delta = s.diff()
    gain = delta.clip(lower=0.0)
    loss = -delta.clip(upper=0.0)
    avg_gain = gain.ewm(alpha=1 / period, adjust=False, min_periods=period).mean()
    avg_loss = loss.ewm(alpha=1 / period, adjust=False, min_periods=period).mean()
    rs = avg_gain / avg_loss
    out = 100.0 - 100.0 / (1.0 + rs)
    # When there are no losses in the window, RSI is defined as 100.
    out = out.mask((avg_loss == 0) & (avg_gain > 0), 100.0)
    return out.tolist()


def macd(values: list[float], fast: int = 12, slow: int = 26, signal: int = 9) -> dict[str, list[float]]:
    """Moving Average Convergence Divergence: macd line, signal line, histogram."""
    s = _s(values)
    macd_line = s.ewm(span=fast, adjust=False).mean() - s.ewm(span=slow, adjust=False).mean()
    signal_line = macd_line.ewm(span=signal, adjust=False).mean()
    hist = macd_line - signal_line
    return {"macd": macd_line.tolist(), "signal": signal_line.tolist(), "histogram": hist.tolist()}


def bollinger(values: list[float], period: int = 20, k: float = 2.0) -> dict[str, list[float]]:
    """Bollinger Bands: middle (SMA), upper and lower (k standard deviations)."""
    s = _s(values)
    mid = s.rolling(period).mean()
    std = s.rolling(period).std(ddof=0)
    return {
        "middle": mid.tolist(),
        "upper": (mid + k * std).tolist(),
        "lower": (mid - k * std).tolist(),
    }
