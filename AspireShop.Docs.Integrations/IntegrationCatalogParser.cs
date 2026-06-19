using System.Text.Json;
using System.Xml.Linq;

namespace AspireShop.Docs.Integrations;

/// <summary>
/// Turns the three raw sources of integration data into plain data: a project file's
/// <c>&lt;PackageReference&gt;</c> entries, the committed catalog fixture, and a NuGet search
/// response. Dependency-free (only <see cref="System.Xml.Linq"/> / <see cref="JsonDocument"/>) and
/// free of Pennington/Aspire types, so it stays trivially testable and extractable.
/// </summary>
public static class IntegrationCatalogParser
{
    /// <summary>A bare package reference read from a project file.</summary>
    public readonly record struct PackageRef(string Id, string? Version);

    /// <summary>The live fields worth layering onto an integration from a NuGet search hit.</summary>
    public readonly record struct NuGetInfo(
        string? Description, string? LatestVersion, long? TotalDownloads, string? ProjectUrl, string? License);

    /// <summary>Every <c>&lt;PackageReference&gt;</c> in an SDK-style project file (version as
    /// attribute or child element). Returns empty for malformed XML rather than throwing.</summary>
    public static IReadOnlyList<PackageRef> ParsePackageReferences(string csprojXml)
    {
        var refs = new List<PackageRef>();

        XDocument doc;
        try
        {
            doc = XDocument.Parse(csprojXml);
        }
        catch (System.Xml.XmlException)
        {
            return refs;
        }

        // SDK-style project files have no XML namespace; match by local name to be safe.
        foreach (var el in doc.Descendants().Where(e => e.Name.LocalName == "PackageReference"))
        {
            var id = (string?)el.Attribute("Include") ?? (string?)el.Attribute("Update");
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            var version = (string?)el.Attribute("Version")
                ?? el.Elements().FirstOrDefault(c => c.Name.LocalName == "Version")?.Value;

            refs.Add(new PackageRef(id.Trim(), string.IsNullOrWhiteSpace(version) ? null : version.Trim()));
        }

        return refs;
    }

    /// <summary>
    /// Parses the committed catalog fixture (<c>integrations.json</c>) into the integration list.
    /// The fixture is this library's own schema: an array of objects with <c>packageId</c>,
    /// <c>kind</c> ("hosting"/"client"), <c>version</c>, <c>usedBy</c>, <c>resources</c>,
    /// <c>summary</c>, and optionally a cached <c>description</c>/<c>projectUrl</c> so offline
    /// builds still read well.
    /// </summary>
    public static IReadOnlyList<Integration> ParseFixture(string json)
    {
        var integrations = new List<Integration>();

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var array = root.ValueKind == JsonValueKind.Array
            ? root
            : root.TryGetProperty("integrations", out var inner) && inner.ValueKind == JsonValueKind.Array
                ? inner
                : default;

        if (array.ValueKind != JsonValueKind.Array)
        {
            return integrations;
        }

        foreach (var item in array.EnumerateArray())
        {
            var packageId = Str(item, "packageId");
            if (string.IsNullOrWhiteSpace(packageId))
            {
                continue;
            }

            var kind = string.Equals(Str(item, "kind"), "hosting", StringComparison.OrdinalIgnoreCase)
                ? IntegrationKind.Hosting
                : IntegrationKind.Client;

            integrations.Add(new Integration(
                PackageId: packageId,
                Slug: Integration.SlugFor(packageId),
                Kind: kind,
                Version: Str(item, "version"),
                UsedByProjects: StrArray(item, "usedBy"),
                Resources: StrArray(item, "resources"),
                Summary: Str(item, "summary"),
                Description: Str(item, "description"),
                ProjectUrl: Str(item, "projectUrl"),
                LicenseExpression: Str(item, "license"),
                TotalDownloads: null,
                LatestVersion: null));
        }

        return integrations;
    }

    /// <summary>Extracts the enrichment fields from a NuGet search response for a single package id,
    /// or <c>null</c> when the response has no hit.</summary>
    public static NuGetInfo? ParseNuGetSearch(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("data", out var data)
            || data.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var hit in data.EnumerateArray())
        {
            long? downloads = hit.TryGetProperty("totalDownloads", out var dl) && dl.TryGetInt64(out var d)
                ? d
                : null;

            return new NuGetInfo(
                Description: Str(hit, "description"),
                LatestVersion: Str(hit, "version"),
                TotalDownloads: downloads,
                ProjectUrl: Str(hit, "projectUrl"),
                License: Str(hit, "licenseExpression") ?? Str(hit, "licenseUrl"));
        }

        return null;
    }

    private static string? Str(JsonElement el, string name)
        => el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    private static IReadOnlyList<string> StrArray(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var list = new List<string>();
        foreach (var item in arr.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } s)
            {
                list.Add(s);
            }
        }

        return list;
    }
}
