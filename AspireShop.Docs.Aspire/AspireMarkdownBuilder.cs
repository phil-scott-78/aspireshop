using System.Text;
using Beck;

namespace AspireShop.Docs.Aspire;

/// <summary>
/// Builds the Markdown body for each architecture page from an <see cref="AspireModel"/>. The
/// strings are rendered to HTML at request time by the page components — nothing is written to
/// disk. The index carries a Mermaid topology diagram; the DocSite pipeline renders the diagram and
/// resolves the in-page links exactly as it does for authored Markdown.
/// </summary>
public static class AspireMarkdownBuilder
{
    /// <summary>The index body: a Mermaid topology diagram plus a resource table.</summary>
    public static string IndexBody(AspireModel model, AspireDocsOptions options)
    {
        var sb = new StringBuilder();

        sb.Append("> [!NOTE]\n");
        sb.Append("> This page is generated from the Aspire manifest (the app model) at request time, so it mirrors what the AppHost actually wires up.\n\n");

        sb.Append(BuildBeck(model, options));
        sb.Append('\n');

        sb.Append("## Resources\n\n");
        sb.Append("| Resource | Kind | Depends on |\n| --- | --- | --- |\n");
        foreach (var res in model.Shown)
        {
            var deps = model.ShownReferences(res).ToList();
            var depLinks = deps.Count == 0
                ? "—"
                : string.Join(", ", deps.Select(d => $"[`{d}`]({options.BaseUrlPath}/{d})"));
            sb.Append($"| [`{res.Name}`]({options.BaseUrlPath}/{res.Name}) | {res.Kind}{(res.IsExternal ? " (external)" : "")} | {depLinks} |\n");
        }

        return sb.ToString();
    }

    /// <summary>One resource's body: kind, endpoints, dependencies, dependents, and configuration.</summary>
    public static string ResourceBody(AspireModel model, AspireResource res, AspireDocsOptions options)
    {
        var sb = new StringBuilder();

        sb.Append($"**Kind:** {res.Kind}");
        if (res.IsExternal)
        {
            sb.Append(" · externally reachable");
        }

        sb.Append("\n\n");

        if (!string.IsNullOrEmpty(res.Image))
        {
            sb.Append($"**Image:** `{res.Image}`\n\n");
        }

        if (!string.IsNullOrEmpty(res.Project))
        {
            sb.Append($"**Project:** `{res.Project}`\n\n");
        }

        sb.Append("## Endpoints\n\n");
        if (res.Bindings.Count == 0)
        {
            sb.Append("_None._\n\n");
        }
        else
        {
            sb.Append("| Name | Scheme | Transport | Target port | External |\n| --- | --- | --- | --- | --- |\n");
            foreach (var b in res.Bindings)
            {
                sb.Append($"| {b.Name} | {b.Scheme} | {b.Transport ?? "—"} | {(b.TargetPort?.ToString() ?? "—")} | {(b.External ? "yes" : "no")} |\n");
            }

            sb.Append('\n');
        }

        var deps = model.ShownReferences(res).ToList();
        sb.Append("## Depends on\n\n");
        sb.Append(deps.Count == 0
            ? "_Nothing._\n\n"
            : string.Join("\n", deps.Select(d => $"- [`{d}`]({options.BaseUrlPath}/{d})")) + "\n\n");

        var usedBy = model.Shown
            .Where(r => model.ShownReferences(r).Contains(res.Name))
            .Select(r => r.Name)
            .ToList();
        sb.Append("## Used by\n\n");
        sb.Append(usedBy.Count == 0
            ? "_Nothing._\n\n"
            : string.Join("\n", usedBy.Select(u => $"- [`{u}`]({options.BaseUrlPath}/{u})")) + "\n\n");

        if (res.EnvKeys.Count > 0)
        {
            sb.Append("## Configuration\n\n");
            sb.Append("Environment variables injected by the AppHost:\n\n");
            foreach (var key in res.EnvKeys)
            {
                sb.Append($"- `{key}`\n");
            }

            sb.Append('\n');
        }

        return sb.ToString();
    }

    /// <summary>
    /// The topology diagram, authored from the Aspire model with Beck's <see cref="DiagramBuilder"/>
    /// and emitted as a fenced <c>```beck</c> block. The Beck client (shipped as a static web asset by
    /// the package) hydrates the block into an animated diagram in the browser; each card links to the
    /// resource's detail page, mirroring the table below.
    /// </summary>
    private static string BuildBeck(AspireModel model, AspireDocsOptions options)
    {
        var diagram = new DiagramBuilder().Direction(Direction.LR);

        foreach (var res in model.Shown)
        {
            diagram.Node(res.Name, n => n
                .Title(res.Name)
                .Subtitle(res.Kind)
                .Kind(KindFor(res))
                .Link($"{options.BaseUrlPath}/{res.Name}"));
        }

        foreach (var res in model.Shown)
        {
            foreach (var dep in model.ShownReferences(res))
            {
                diagram.Edge(res.Name, dep);
            }
        }

        return diagram.ToFence();
    }

    /// <summary>Map an Aspire resource to a Beck node archetype (drives icon + accent).</summary>
    private static NodeKind KindFor(AspireResource res)
    {
        if (res.IsExternal)
        {
            return NodeKind.External;
        }

        if (res.Type == "project.v0")
        {
            return NodeKind.Service;
        }

        // Containers and connection-string values are data stores; Redis reads as a cache.
        var image = res.Image ?? "";
        return image.Contains("redis", StringComparison.OrdinalIgnoreCase) ? NodeKind.Cache : NodeKind.Db;
    }
}
