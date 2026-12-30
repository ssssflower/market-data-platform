using System.Text.Json;
using System.Text.Json.Serialization;
using MarketData.Api.Adapters;
using MarketData.Api.Config;
using MarketData.Api.Services;
using MarketData.Core.Abstractions;

var builder = WebApplication.CreateBuilder(args);

// ---- Configuration ----
builder.Services.Configure<MarketDataOptions>(builder.Configuration.GetSection(MarketDataOptions.Section));
builder.Services.PostConfigure<MarketDataOptions>(o =>
{
    // Back-fill defaults when none configured, and de-dupe (config binding appends to collections).
    o.Symbols = (o.Symbols.Length == 0 ? MarketDataOptions.DefaultSymbols : o.Symbols)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();
});
var opts = builder.Configuration.GetSection(MarketDataOptions.Section).Get<MarketDataOptions>() ?? new MarketDataOptions();

// camelCase JSON + enums as strings, applied to both minimal-API responses and manual SSE serialization.
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    Converters = { new JsonStringEnumConverter() },
};
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddOpenApi();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

// ---- Venue adapters: pick the active set from configuration ----
builder.Services.AddScoped<MarketDataService>();

if (opts.IsLive)
{
    // Real public exchange APIs. Short timeout so a slow venue cannot stall the fan-out.
    void Configure(HttpClient c)
    {
        c.Timeout = TimeSpan.FromSeconds(5);
        c.DefaultRequestHeaders.UserAgent.ParseAdd("market-data-platform/1.0"); // generic UA; some venues require one
    }
    builder.Services.AddHttpClient<BinanceAdapter>(Configure);
    builder.Services.AddHttpClient<CoinbaseAdapter>(Configure);
    builder.Services.AddHttpClient<KrakenAdapter>(Configure);
    builder.Services.AddTransient<IExchangeAdapter>(sp => sp.GetRequiredService<BinanceAdapter>());
    builder.Services.AddTransient<IExchangeAdapter>(sp => sp.GetRequiredService<CoinbaseAdapter>());
    builder.Services.AddTransient<IExchangeAdapter>(sp => sp.GetRequiredService<KrakenAdapter>());
}
else
{
    // Default: zero-config mock mode. Three simulated venues with different bias/spread
    // so the consolidation (best bid/ask, cross-venue spread) is meaningful.
    builder.Services.AddSingleton<PriceOracle>();
    // Venue biases are kept smaller than the half-spreads so the consolidated book is
    // normally uncrossed (positive spread), while still letting different venues win the
    // best bid vs. best ask — which is what makes the consolidation visibly useful.
    builder.Services.AddSingleton<IExchangeAdapter>(sp => new MockExchangeAdapter("binance", biasBps: 0m, halfSpreadBps: 2.0m, sp.GetRequiredService<PriceOracle>()));
    builder.Services.AddSingleton<IExchangeAdapter>(sp => new MockExchangeAdapter("coinbase", biasBps: 1.5m, halfSpreadBps: 3.0m, sp.GetRequiredService<PriceOracle>()));
    builder.Services.AddSingleton<IExchangeAdapter>(sp => new MockExchangeAdapter("kraken", biasBps: -1.0m, halfSpreadBps: 2.5m, sp.GetRequiredService<PriceOracle>()));
}

var app = builder.Build();

app.UseCors();
app.MapOpenApi();

// ---- Root: a tiny self-describing index so the running API is easy to explore ----
app.MapGet("/", (MarketDataService svc) => Results.Json(new
{
    name = "Market Data Platform API",
    mode = opts.Mode,
    venues = svc.Venues,
    symbols = svc.Symbols,
    endpoints = new[]
    {
        "GET /api/symbols",
        "GET /api/quotes/{symbol}",
        "GET /api/consolidated/{symbol}",
        "GET /api/candles/{symbol}?limit=200",
        "GET /api/stream/{symbol}  (Server-Sent Events)",
        "GET /openapi/v1.json",
    },
}, json));

app.MapGet("/health", () => Results.Ok(new { status = "ok", time = DateTimeOffset.UtcNow }));

var api = app.MapGroup("/api");

api.MapGet("/symbols", (MarketDataService svc) => Results.Ok(svc.Symbols));

api.MapGet("/quotes/{symbol}", async (string symbol, MarketDataService svc, CancellationToken ct) =>
{
    if (!svc.IsKnownSymbol(symbol)) return Results.NotFound(new { error = $"Unknown symbol '{symbol}'", symbols = svc.Symbols });
    return Results.Ok(await svc.GetQuotesAsync(symbol, ct));
});

api.MapGet("/consolidated/{symbol}", async (string symbol, MarketDataService svc, CancellationToken ct) =>
{
    if (!svc.IsKnownSymbol(symbol)) return Results.NotFound(new { error = $"Unknown symbol '{symbol}'", symbols = svc.Symbols });
    return Results.Ok(await svc.GetConsolidatedAsync(symbol, ct));
});

api.MapGet("/candles/{symbol}", async (string symbol, int? limit, MarketDataService svc, CancellationToken ct) =>
{
    if (!svc.IsKnownSymbol(symbol)) return Results.NotFound(new { error = $"Unknown symbol '{symbol}'", symbols = svc.Symbols });
    return Results.Ok(await svc.GetCandlesAsync(symbol, Math.Clamp(limit ?? 200, 1, 1000), ct));
});

// ---- Server-Sent Events: one unified stream of consolidated quotes ----
api.MapGet("/stream/{symbol}", async (string symbol, HttpContext ctx, MarketDataService svc, CancellationToken ct) =>
{
    if (!svc.IsKnownSymbol(symbol))
    {
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        await ctx.Response.WriteAsJsonAsync(new { error = $"Unknown symbol '{symbol}'" }, ct);
        return;
    }

    ctx.Response.Headers.ContentType = "text/event-stream";
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.Headers["X-Accel-Buffering"] = "no";

    try
    {
        while (!ct.IsCancellationRequested)
        {
            var consolidated = await svc.GetConsolidatedAsync(symbol, ct);
            var payload = JsonSerializer.Serialize(consolidated, json);
            await ctx.Response.WriteAsync($"data: {payload}\n\n", ct);
            await ctx.Response.Body.FlushAsync(ct);
            await Task.Delay(1000, ct);
        }
    }
    catch (OperationCanceledException) { /* client disconnected — normal */ }
});

app.Run();

// Exposed so an integration test project can spin up the API with WebApplicationFactory.
public partial class Program;
