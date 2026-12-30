import math

from app.indicators import bollinger, ema, macd, rsi, sma


def test_sma_basic():
    out = sma([1, 2, 3, 4, 5], period=2)
    assert math.isnan(out[0])          # not enough data yet
    assert out[1] == 1.5
    assert out[-1] == 4.5


def test_ema_length_and_first_value():
    out = ema([10, 11, 12], period=2)
    assert len(out) == 3
    assert out[0] == 10.0              # EMA seeds on the first value (adjust=False)


def test_rsi_all_gains_is_100():
    out = rsi(list(range(1, 40)), period=14)   # strictly increasing -> no losses
    assert out[-1] == 100.0


def test_rsi_bounds():
    prices = [5, 4, 6, 5, 7, 6, 8, 7, 9, 8, 10, 9, 11, 10, 12, 11, 13]
    for v in rsi(prices, period=14):
        if not math.isnan(v):
            assert 0.0 <= v <= 100.0


def test_bollinger_middle_equals_sma():
    prices = [float(x) for x in range(1, 30)]
    bands = bollinger(prices, period=20)
    assert bands["middle"][-1] == sma(prices, 20)[-1]
    # Upper band is above the middle, lower is below.
    assert bands["upper"][-1] > bands["middle"][-1] > bands["lower"][-1]


def test_macd_histogram_is_macd_minus_signal():
    prices = [float(x) for x in range(1, 60)]
    m = macd(prices)
    assert math.isclose(m["histogram"][-1], m["macd"][-1] - m["signal"][-1], rel_tol=1e-9)
