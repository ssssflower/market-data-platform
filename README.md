# Market Data Platform

[![CI](https://github.com/ssssflower/market-data-platform/actions/workflows/ci.yml/badge.svg)](https://github.com/ssssflower/market-data-platform/actions/workflows/ci.yml)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/)
[![Python](https://img.shields.io/badge/Python-3.12-3776AB)](https://www.python.org/)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

A small but real **market-data aggregation platform**: it takes fragmented, venue-specific
price feeds from multiple crypto exchanges and turns them into **one clean, reliable,
enriched feed** — normalized schema, consolidated best bid/ask, cross-venue spread,
data-quality flags, and a streaming API — plus a Python analytics service for technical
indicators and strategy backtesting.

It is intentionally built as a **polyglot system** to mirror how real market-data vendors
work: a **.NET** service layer for ingestion/normalization/distribution, and a **Python**
service for data analytics.

> **Why this exists.** A raw exchange API gives you one venue's raw ticks. The value — the
> part firms actually pay for — is the layer on top: normalizing many venues into one schema,
> consolidating a best price, handling failover and bad feeds, and enriching with analytics.
> This project is a compact, honest implementation of that layer.

---

## Raw exchange API vs. this platform

| Capability            | Raw exchange API        | This platform                                             |
| --------------------- | ----------------------- | --------------------------------------------------------- |
| Symbols & formats     | Each venue differs      | **One canonical schema** (`BTC-USD`) across all venues    |
| Price                 | Single venue            | **Consolidated best bid / best ask** + spread (bps)       |
| Cross-venue view      | —                       | **VWAP** + cross-exchange dispersion (arbitrage signal)   |
| Reliability           | You handle outages      | **Failover**: a dead venue is dropped, feed stays up      |
| Data quality          | —                       | **Stale-venue** and **outlier** detection & flags         |
| Delivery              | Poll per venue          | **One unified stream** (Server-Sent Events)               |
| Analytics             | —                       | SMA/EMA/RSI/MACD/Bollinger + **SMA-crossover backtest**   |

---

## Architecture

```mermaid
flowchart LR
    subgraph Venues["Exchange public APIs (no key required)"]
        B[Binance]
        C[Coinbase]
        K[Kraken]
    end

    subgraph DotNet[".NET Market Data API"]
        A1[Adapters<br/>normalize per venue]
        A2[QuoteAggregator<br/>best price · spread · VWAP<br/>staleness · outliers]
        A3[REST + SSE stream]
    end

    subgraph Py["Python Analytics (FastAPI)"]
        P1[Indicators<br/>SMA/EMA/RSI/MACD/Bollinger]
        P2[SMA-crossover backtest]
    end

    B --> A1 --> A2 --> A3
    C --> A1
    K --> A1
    A3 -->|candles| P1
    A3 -->|candles| P2
```

- **`src/MarketData.Core`** — pure, fully unit-tested domain: unified models + the
  `QuoteAggregator` (best price, spread, VWAP, staleness/outlier logic).
- **`src/MarketData.Api`** — ASP.NET Core: venue adapters, orchestration, REST + SSE.
- **`analytics`** — FastAPI service: indicators + backtester (pure functions, unit-tested).

---

## Quickstart

### Option A — Docker (everything, one command)

```bash
docker compose up --build
# .NET API        -> http://localhost:5080
# Python analytics -> http://localhost:8000/docs
```

### Option B — run locally

```bash
# 1) .NET API (zero config, mock data — no network, no keys)
dotnet run --project src/MarketData.Api
#    -> http://localhost:5080

# 2) Python analytics (in another terminal)
cd analytics
pip install -r requirements.txt
uvicorn app.main:app --port 8000
#    -> http://localhost:8000/docs
```

**Zero-config by design:** out of the box the API runs in **mock mode** — a built-in
simulated feed (three venues with realistic bias/spread) so the whole system runs and
demos with no API keys and no internet. Flip one setting to go live.

---

## Data modes

| Mode   | How to enable                         | Source                                    |
| ------ | ------------------------------------- | ----------------------------------------- |
| `mock` | default                               | Built-in simulated venues (no network)    |
| `live` | `MarketData__Mode=live` (env or json) | **Binance / Coinbase / Kraken public APIs** (no key) |

---

## API reference (.NET, port 5080)

| Method | Route                          | Description                                |
| ------ | ------------------------------ | ------------------------------------------ |
| GET    | `/`                            | Self-describing index                      |
| GET    | `/health`                      | Liveness                                   |
| GET    | `/api/symbols`                 | Supported canonical symbols                |
| GET    | `/api/quotes/{symbol}`         | Per-venue normalized quotes                |
| GET    | `/api/consolidated/{symbol}`   | **Consolidated** best price, spread, VWAP, flags |
| GET    | `/api/candles/{symbol}?limit=` | Normalized OHLCV candles                   |
| GET    | `/api/stream/{symbol}`         | **SSE** stream of consolidated quotes      |
| GET    | `/openapi/v1.json`             | OpenAPI document                           |

<details>
<summary>Example: <code>GET /api/consolidated/BTC-USD</code></summary>

```json
{
  "symbol": "BTC-USD",
  "bestBid": 99984.95, "bestBidExchange": "coinbase",
  "bestAsk": 100014.95, "bestAskExchange": "kraken",
  "mid": 99999.95,
  "spread": 30.0, "spreadBps": 3.0,
  "vwap": 100000.06,
  "arbSpreadBps": 2.5,
  "sourceCount": 3,
  "staleExchanges": [], "outlierExchanges": [],
  "sources": [ { "exchange": "binance", "bid": 99980.0, "ask": 100020.0, "last": 100000.0 } ]
}
```
</details>

Stream it:

```bash
curl -N http://localhost:5080/api/stream/BTC-USD
```

---

## Analytics reference (Python, port 8000)

| Method | Route                     | Description                                           |
| ------ | ------------------------- | ----------------------------------------------------- |
| GET    | `/indicators/{symbol}`    | Indicators over candles pulled from the .NET API      |
| POST   | `/indicators`            | Indicators over close prices you provide              |
| GET    | `/backtest/{symbol}?fast=10&slow=30` | SMA-crossover backtest over the .NET API's candles |
| POST   | `/backtest`              | Backtest over close prices you provide                |

<details>
<summary>Example: <code>GET /backtest/BTC-USD?fast=10&slow=30</code></summary>

```json
{
  "symbol": "BTC-USD", "fast": 10, "slow": 30, "bars": 400, "trades": 13,
  "total_return_pct": 2.27, "buy_hold_return_pct": 0.60,
  "sharpe": 53.74, "max_drawdown_pct": -0.92, "win_rate_pct": 53.61
}
```

The backtest is long-only and **shifts its signal one bar forward to avoid look-ahead
bias**, and always reports buy & hold alongside for a fair comparison. Sharpe is
annualized by the data frequency (minute bars), so treat absolute values on mock data
as illustrative.
</details>

---

## Testing

```bash
dotnet test                      # .NET core/aggregation logic
cd analytics && python -m pytest # Python indicators + backtest
```

CI (GitHub Actions) runs both suites on every push and pull request.

---

## Data sources & compliance

This project uses **official, free, keyless public market-data endpoints** (Binance,
Coinbase, Kraken) and only for **reading** market data in a demo/educational context.

- **No API keys are committed** — ever. See `.env.example`.
- The platform **reads and displays** data; it does **not** re-sell or re-distribute a
  vendor's raw feed. Respect each venue's Terms of Service and rate limits.
- Mock mode exists precisely so the public demo runs **without** hammering third-party APIs.
- No scraped/unofficial sources are used.

---

## Roadmap

- [ ] Web dashboard (live quotes table, candlestick chart, indicator overlays)
- [ ] WebSocket adapters (push instead of poll) with gap backfill
- [ ] Persistent history store + historical consolidation
- [ ] Equity (stock) venues via official free-tier providers

---

## License

[MIT](LICENSE)
