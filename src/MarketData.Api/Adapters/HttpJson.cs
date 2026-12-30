using System.Text.Json;

namespace MarketData.Api.Adapters;

/// <summary>Small helper: GET a URL and parse the body into a JsonDocument, or null on failure.</summary>
public static class HttpJson
{
    public static async Task<JsonDocument?> GetFromJsonDocAsync(this HttpClient http, string url, CancellationToken ct)
    {
        using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!resp.IsSuccessStatusCode) return null;
        await using var stream = await resp.Content.ReadAsStreamAsync(ct);
        return await JsonDocument.ParseAsync(stream, cancellationToken: ct);
    }
}
