using System.Globalization;
using System.Text;

namespace AspireShop.Docs.Integrations;

/// <summary>
/// Builds the Markdown body for each integration page from an <see cref="IntegrationsModel"/>. The
/// strings are rendered to HTML at request time by the page component — nothing is written to disk.
/// Tables, links, and headings flow through the same Markdig pipeline the rest of the docs use, so
/// search, the on-page outline, and links to the architecture section behave like authored pages.
/// </summary>
public static class IntegrationsMarkdownBuilder
{
    /// <summary>The index body: a note plus a table of hosting integrations and a table of client ones.</summary>
    public static string IndexBody(IntegrationsModel model, IntegrationDocsOptions options, string architectureBasePath)
    {
        var sb = new StringBuilder();

        sb.Append("> [!NOTE]\n");
        sb.Append("> This section is generated from the app's own project files — the `Aspire.*` packages the AppHost and services reference — and enriched live from NuGet, so it stays in step with the code.\n\n");

        AppendTable(sb, "Hosting integrations", model.Hosting.ToList(), options, architectureBasePath,
            "Modelled in the AppHost. Each adds a resource to the app graph.");
        AppendTable(sb, "Client integrations", model.Client.ToList(), options, architectureBasePath,
            "Used inside a service to configure its client for a resource (connection string, health checks, telemetry).");

        return sb.ToString();
    }

    /// <summary>One integration's body: kind, description, package facts, where it's used, and what it wires up.</summary>
    public static string DetailBody(IntegrationsModel model, Integration integration, IntegrationDocsOptions options, string architectureBasePath)
    {
        var sb = new StringBuilder();

        sb.Append($"**Kind:** {integration.KindLabel} · **Package:** `{integration.PackageId}`\n\n");

        if (!string.IsNullOrWhiteSpace(integration.Description))
        {
            sb.Append(integration.Description!.Trim()).Append("\n\n");
        }
        else if (!string.IsNullOrWhiteSpace(integration.Summary))
        {
            sb.Append(integration.Summary!.Trim()).Append("\n\n");
        }

        sb.Append("## Package\n\n");
        sb.Append("| | |\n| --- | --- |\n");
        sb.Append($"| Package | [`{integration.PackageId}`]({integration.NuGetUrl}) |\n");
        if (!string.IsNullOrWhiteSpace(integration.Version))
        {
            sb.Append($"| Referenced version | `{integration.Version}` |\n");
        }

        if (!string.IsNullOrWhiteSpace(integration.LatestVersion) && integration.LatestVersion != integration.Version)
        {
            sb.Append($"| Latest on NuGet | `{integration.LatestVersion}` |\n");
        }

        if (integration.TotalDownloads is { } downloads)
        {
            sb.Append($"| Total downloads | {downloads.ToString("N0", CultureInfo.InvariantCulture)} |\n");
        }

        if (!string.IsNullOrWhiteSpace(integration.LicenseExpression))
        {
            sb.Append($"| License | {integration.LicenseExpression} |\n");
        }

        if (!string.IsNullOrWhiteSpace(integration.ProjectUrl))
        {
            sb.Append($"| Project | [{integration.ProjectUrl}]({integration.ProjectUrl}) |\n");
        }

        sb.Append('\n');

        sb.Append("## Used by\n\n");
        sb.Append(integration.UsedByProjects.Count == 0
            ? "_Not referenced by any project in this solution._\n\n"
            : string.Join("\n", integration.UsedByProjects.Select(p => $"- `{p}`")) + "\n\n");

        if (integration.Resources.Count > 0)
        {
            sb.Append("## Wires up\n\n");
            sb.Append("Resources this integration contributes to the app graph:\n\n");
            sb.Append(string.Join("\n", integration.Resources.Select(
                r => $"- [`{r}`]({architectureBasePath}/{r})")) + "\n\n");
        }

        var related = model.Related(integration).ToList();
        if (related.Count > 0)
        {
            sb.Append("## Related\n\n");
            sb.Append(string.Join("\n", related.Select(
                r => $"- [`{r.PackageId}`]({options.BaseUrlPath}/{r.Slug}) — {r.KindLabel.ToLowerInvariant()}")) + "\n\n");
        }

        return sb.ToString();
    }

    private static void AppendTable(
        StringBuilder sb,
        string heading,
        IReadOnlyList<Integration> integrations,
        IntegrationDocsOptions options,
        string architectureBasePath,
        string blurb)
    {
        if (integrations.Count == 0)
        {
            return;
        }

        sb.Append($"## {heading}\n\n");
        sb.Append(blurb).Append("\n\n");
        sb.Append("| Integration | Version | Used by | Wires up |\n| --- | --- | --- | --- |\n");
        foreach (var i in integrations)
        {
            var usedBy = i.UsedByProjects.Count == 0 ? "—" : string.Join(", ", i.UsedByProjects.Select(p => $"`{p}`"));
            var wires = i.Resources.Count == 0
                ? "—"
                : string.Join(", ", i.Resources.Select(r => $"[`{r}`]({architectureBasePath}/{r})"));
            sb.Append($"| [`{i.PackageId}`]({options.BaseUrlPath}/{i.Slug}) | {(i.Version is null ? "—" : $"`{i.Version}`")} | {usedBy} | {wires} |\n");
        }

        sb.Append('\n');
    }
}
