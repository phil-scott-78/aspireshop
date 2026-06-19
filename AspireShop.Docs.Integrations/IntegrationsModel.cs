namespace AspireShop.Docs.Integrations;

/// <summary>The set of Aspire integrations this app is composed from — the building blocks the
/// AppHost and services pull in as <c>Aspire.*</c> NuGet packages.</summary>
public sealed record IntegrationsModel(IReadOnlyList<Integration> Integrations)
{
    /// <summary>Hosting integrations (the <c>Aspire.Hosting.*</c> packages referenced by the AppHost).</summary>
    public IEnumerable<Integration> Hosting => Integrations.Where(i => i.Kind == IntegrationKind.Hosting);

    /// <summary>Client integrations (the <c>Aspire.*</c> packages a service uses to consume a resource).</summary>
    public IEnumerable<Integration> Client => Integrations.Where(i => i.Kind == IntegrationKind.Client);

    /// <summary>Other integrations that wire up at least one of the same resources — the natural
    /// hosting↔client pairing (e.g. <c>Aspire.Hosting.Redis</c> and <c>Aspire.StackExchange.Redis</c>).</summary>
    public IEnumerable<Integration> Related(Integration integration)
    {
        if (integration.Resources.Count == 0)
        {
            yield break;
        }

        var shared = new HashSet<string>(integration.Resources, StringComparer.Ordinal);
        foreach (var other in Integrations)
        {
            if (other.PackageId != integration.PackageId && other.Resources.Any(shared.Contains))
            {
                yield return other;
            }
        }
    }
}

/// <summary>Whether an integration runs in the AppHost (hosting) or inside a service (client).</summary>
public enum IntegrationKind
{
    /// <summary>An <c>Aspire.Hosting.*</c> package: models a resource in the app graph.</summary>
    Hosting,

    /// <summary>An <c>Aspire.*</c> client package: configures a service's client for a resource.</summary>
    Client,
}

/// <summary>One Aspire integration package and what it contributes to this app.</summary>
/// <param name="PackageId">The NuGet package id, e.g. <c>Aspire.Hosting.PostgreSQL</c>.</param>
/// <param name="Slug">URL/xref-safe id, e.g. <c>aspire-hosting-postgresql</c>.</param>
/// <param name="Kind">Hosting or client.</param>
/// <param name="Version">The version this app references (from the project file or the fixture).</param>
/// <param name="UsedByProjects">The project(s) that reference it, e.g. <c>AspireShop.AppHost</c>.</param>
/// <param name="Resources">The manifest resources it wires up, for cross-linking to the architecture section.</param>
/// <param name="Summary">A short, authored one-line description (from the fixture).</param>
/// <param name="Description">The package description (enriched live from NuGet when reachable).</param>
/// <param name="ProjectUrl">The package project URL (NuGet).</param>
/// <param name="LicenseExpression">The package license (NuGet).</param>
/// <param name="TotalDownloads">Total downloads across all versions (NuGet).</param>
/// <param name="LatestVersion">The latest published version (NuGet) — may differ from <paramref name="Version"/>.</param>
public sealed record Integration(
    string PackageId,
    string Slug,
    IntegrationKind Kind,
    string? Version,
    IReadOnlyList<string> UsedByProjects,
    IReadOnlyList<string> Resources,
    string? Summary,
    string? Description,
    string? ProjectUrl,
    string? LicenseExpression,
    long? TotalDownloads,
    string? LatestVersion)
{
    /// <summary>The canonical nuget.org page for the package.</summary>
    public string NuGetUrl => $"https://www.nuget.org/packages/{PackageId}";

    /// <summary>A friendly one-word kind for display.</summary>
    public string KindLabel => Kind == IntegrationKind.Hosting ? "Hosting integration" : "Client integration";

    /// <summary>URL/xref-safe slug for a package id.</summary>
    public static string SlugFor(string packageId) => packageId.ToLowerInvariant().Replace('.', '-');

    /// <summary>
    /// Classifies a package id as an Aspire integration, or returns <c>null</c> when it is not one
    /// worth documenting (non-Aspire packages, and the AppHost/SDK infrastructure packages that
    /// model nothing themselves).
    /// </summary>
    public static IntegrationKind? ClassifyKind(string packageId)
    {
        if (!packageId.StartsWith("Aspire.", StringComparison.Ordinal))
        {
            return null;
        }

        // Infrastructure, not an integration a reader composes their app from.
        if (packageId is "Aspire.Hosting.AppHost" or "Aspire.Hosting.Sdk" or "Aspire.AppHost.Sdk")
        {
            return null;
        }

        return packageId.StartsWith("Aspire.Hosting.", StringComparison.Ordinal)
            ? IntegrationKind.Hosting
            : IntegrationKind.Client;
    }
}
