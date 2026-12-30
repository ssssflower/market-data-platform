"""Thin client for the .NET Market Data API — fetches normalized candles."""
from __future__ import annotations

import httpx


async def fetch_closes(base_url: str, symbol: str, limit: int) -> list[float]:
    """GET /api/candles/{symbol} from the .NET API and return the close prices."""
    url = f"{base_url.rstrip('/')}/api/candles/{symbol}?limit={limit}"
    async with httpx.AsyncClient(timeout=10.0) as client:
        resp = await client.get(url)
        resp.raise_for_status()
        candles = resp.json()
    return [float(c["close"]) for c in candles]
