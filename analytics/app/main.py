"""
FastAPI analytics service.

Two ways to use every analytic:
  - POST with your own close prices (works standalone, no .NET API needed), or
  - GET /{symbol}, which pulls normalized candles from the .NET Market Data API.
"""
from __future__ import annotations

import math
import os

from fastapi import FastAPI, HTTPException
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel, Field

from .backtest import sma_crossover
from .client import fetch_closes
from .indicators import bollinger, ema, macd, rsi, sma

MARKETDATA_API_URL = os.getenv("MARKETDATA_API_URL", "http://localhost:5080")

app = FastAPI(
    title="Market Data Analytics",
    version="1.0.0",
    description="Technical indicators and an SMA-crossover backtester over normalized candles.",
)
app.add_middleware(
    CORSMiddleware, allow_origins=["*"], allow_methods=["*"], allow_headers=["*"],
)


def _clean(xs: list[float]) -> list[float | None]:
    """Replace NaN/inf with None so the payload is valid, strict JSON."""
    return [None if (x is None or math.isnan(x) or math.isinf(x)) else round(float(x), 6) for x in xs]


class Closes(BaseModel):
    closes: list[float] = Field(..., min_length=1, description="Close prices, oldest first.")


def _indicator_payload(closes: list[float]) -> dict:
    return {
        "count": len(closes),
        "sma20": _clean(sma(closes, 20)),
        "ema20": _clean(ema(closes, 20)),
        "rsi14": _clean(rsi(closes, 14)),
        "macd": {k: _clean(v) for k, v in macd(closes).items()},
        "bollinger": {k: _clean(v) for k, v in bollinger(closes).items()},
    }


@app.get("/health")
def health() -> dict:
    return {"status": "ok", "marketDataApi": MARKETDATA_API_URL}


@app.post("/indicators")
def indicators_post(body: Closes) -> dict:
    return _indicator_payload(body.closes)


@app.get("/indicators/{symbol}")
async def indicators_get(symbol: str, limit: int = 200) -> dict:
    closes = await _closes_or_502(symbol, limit)
    return {"symbol": symbol, **_indicator_payload(closes)}


@app.post("/backtest")
def backtest_post(body: Closes, fast: int = 10, slow: int = 30) -> dict:
    return _run_backtest(body.closes, fast, slow)


@app.get("/backtest/{symbol}")
async def backtest_get(symbol: str, fast: int = 10, slow: int = 30, limit: int = 500) -> dict:
    closes = await _closes_or_502(symbol, limit)
    return {"symbol": symbol, **_run_backtest(closes, fast, slow)}


def _run_backtest(closes: list[float], fast: int, slow: int) -> dict:
    try:
        return sma_crossover(closes, fast, slow)
    except ValueError as e:
        raise HTTPException(status_code=400, detail=str(e)) from e


async def _closes_or_502(symbol: str, limit: int) -> list[float]:
    try:
        closes = await fetch_closes(MARKETDATA_API_URL, symbol, limit)
    except Exception as e:  # noqa: BLE001 - surface upstream failure as a clear 502
        raise HTTPException(status_code=502, detail=f"market-data API unreachable: {e}") from e
    if not closes:
        raise HTTPException(status_code=404, detail=f"no candles for '{symbol}'")
    return closes
