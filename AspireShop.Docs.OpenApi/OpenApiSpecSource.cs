namespace AspireShop.Docs.OpenApi;

/// <summary>
/// Acquires the raw OpenAPI JSON. Tries a live endpoint first (so docs running inside the Aspire
/// graph track the running service), then falls back to a committed file (so offline/static builds
/// still work). Dependency-free: the caller owns logging and the (service-discovery) HttpClient.
/// </summary>
public static class OpenApiSpecSource
{
    /// <summary>The outcome of an acquisition attempt.</summary>
    /// <param name="Json">The OpenAPI document, or null if neither source produced one.</param>
    /// <param name="Origin">A short label of where it came from, for logging.</param>
    public readonly record struct Result(string? Json, string Origin);

    public static async Task<Result> ReadAsync(
        HttpClient? http, string? url, string? filePath, CancellationToken ct = default)
    {
        if (http is not null && !string.IsNullOrWhiteSpace(url))
        {
            try
            {
                var json = await http.GetStringAsync(url, ct);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    return new Result(json, $"live endpoint {url}");
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Fall through to the file — the service may not be running (e.g. static build).
            }
        }

        if (!string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath))
        {
            var json = await File.ReadAllTextAsync(filePath, ct);
            return new Result(json, $"file {filePath}");
        }

        return new Result(null, "none");
    }
}
