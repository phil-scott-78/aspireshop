namespace AspireShop.Docs.Integrations;

/// <summary>
/// Acquires the raw integration data. Discovery reads the sibling project files (so the catalog
/// tracks what the code actually references when the docs run from the source tree or inside the
/// AppHost); when those files aren't present (a deployed/static build) the caller falls back to the
/// committed fixture. Enrichment fetches each package's current metadata from the public NuGet
/// search endpoint. Dependency-free: the caller owns the <see cref="HttpClient"/> and logging.
/// </summary>
public static class ProjectIntegrationSource
{
    private const string NuGetSearchEndpoint = "https://azuresearch-usnc.nuget.org/query";

    /// <summary>A project file's name and raw XML, paired so package references can be attributed.</summary>
    public readonly record struct ProjectFile(string ProjectName, string Xml);

    /// <summary>
    /// Reads every <c>AspireShop.*\AspireShop.*.csproj</c> under <paramref name="solutionRoot"/>.
    /// Returns empty when the directory or files aren't present (the deployed-container case), which
    /// signals the caller to fall back to the fixture.
    /// </summary>
    public static async Task<IReadOnlyList<ProjectFile>> ReadProjectFilesAsync(
        string? solutionRoot, CancellationToken ct = default)
    {
        var files = new List<ProjectFile>();
        if (string.IsNullOrWhiteSpace(solutionRoot) || !Directory.Exists(solutionRoot))
        {
            return files;
        }

        foreach (var dir in Directory.EnumerateDirectories(solutionRoot, "AspireShop.*"))
        {
            foreach (var csproj in Directory.EnumerateFiles(dir, "*.csproj"))
            {
                try
                {
                    var xml = await File.ReadAllTextAsync(csproj, ct);
                    files.Add(new ProjectFile(Path.GetFileNameWithoutExtension(csproj), xml));
                }
                catch (IOException)
                {
                    // Skip a file we can't read; discovery is best-effort.
                }
            }
        }

        return files;
    }

    /// <summary>Reads the committed catalog fixture, or <c>null</c> when it isn't present.</summary>
    public static async Task<string?> ReadFixtureAsync(string? fixturePath, CancellationToken ct = default)
        => !string.IsNullOrWhiteSpace(fixturePath) && File.Exists(fixturePath)
            ? await File.ReadAllTextAsync(fixturePath, ct)
            : null;

    /// <summary>
    /// Best-effort fetch of one package's NuGet search hit. Returns the raw JSON, or <c>null</c> when
    /// no client is supplied or the call fails (offline/static build) — the caller keeps the fixture
    /// values in that case.
    /// </summary>
    public static async Task<string?> FetchNuGetAsync(
        HttpClient? http, string packageId, CancellationToken ct = default)
    {
        if (http is null)
        {
            return null;
        }

        var url = $"{NuGetSearchEndpoint}?q=packageid:{Uri.EscapeDataString(packageId)}&take=1&prerelease=true&semVerLevel=2.0.0";
        try
        {
            var json = await http.GetStringAsync(url, ct);
            return string.IsNullOrWhiteSpace(json) ? null : json;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }
}
