using System.Collections.Immutable;
using Pennington.Content;
using Pennington.FrontMatter;
using Pennington.Pipeline;
using Pennington.Routing;

namespace AspireShop.Docs.Aspire;

/// <summary>Where the architecture section lands and how its routes and xref ids are named.</summary>
public sealed record AspireDocsOptions
{
    /// <summary>Sidebar/section title and the index page title.</summary>
    public string SectionTitle { get; init; } = "Resource graph";

    /// <summary>Absolute URL prefix the pages live under (no trailing slash), e.g. <c>/reference/architecture</c>.</summary>
    public string BaseUrlPath { get; init; } = "/reference/architecture";

    /// <summary>Prefix for stable <c>uid:</c> xref ids, e.g. <c>resource</c>.</summary>
    public string UidPrefix { get; init; } = "resource";

    /// <summary>Sort order of the section's index within its sidebar group (lower sorts first).</summary>
    public int SectionOrder { get; init; } = 3;
}

/// <summary>
/// Surfaces the Aspire manifest (the app model) as a routed, navigable architecture section of the
/// docs site — without writing any Markdown. The manifest is read once and cached by the shared
/// <see cref="AspireManifestProvider"/>. <see cref="DiscoverAsync"/> projects the index plus one route per
/// shown resource (each backed by a Razor page that renders through the DocSite layout), and the
/// TOC/xref methods wire those routes into the sidebar, search index, and cross-reference table.
/// </summary>
public sealed class AspireArchitectureContentService : IContentService
{
    private readonly AspireManifestProvider _manifest;
    private readonly AspireDocsOptions _options;

    /// <summary>Creates the service over the shared manifest provider (read once and cached there).</summary>
    public AspireArchitectureContentService(AspireManifestProvider manifest, AspireDocsOptions? options = null)
    {
        _manifest = manifest;
        _options = options ?? new AspireDocsOptions();
    }

    /// <inheritdoc/>
    public string DefaultSectionLabel => _options.SectionTitle;

    /// <inheritdoc/>
    public int SearchPriority => 0;

    /// <summary>The parsed Aspire model, or <c>null</c> when no manifest was found. Awaits the one shared read.</summary>
    public Task<AspireModel?> GetModelAsync() => _manifest.GetModelAsync();

    /// <summary>
    /// The index route plus one route per shown resource, each backed by a
    /// <see cref="RazorPageSource"/>: the build crawler fetches the URL and the Blazor router
    /// dispatches it to the page component, which renders the body through the DocSite layout.
    /// </summary>
    public async IAsyncEnumerable<DiscoveredItem> DiscoverAsync()
    {
        var model = await _manifest.GetModelAsync();
        if (model is null)
        {
            yield break;
        }

        yield return RazorPage(IndexRoute(), typeof(ArchitecturePage));

        foreach (var res in model.Shown)
        {
            yield return RazorPage(ResourceRoute(res.Name), typeof(ArchitecturePage));
        }
    }

    /// <summary>No static files to copy — the manifest is transformed, not republished.</summary>
    public Task<ImmutableList<ContentToCopy>> GetContentToCopyAsync()
        => Task.FromResult(ImmutableList<ContentToCopy>.Empty);

    /// <summary>TOC entries place the section and its resources in the sidebar and search index.</summary>
    public async Task<ImmutableList<ContentTocItem>> GetContentTocEntriesAsync()
    {
        var builder = ImmutableList.CreateBuilder<ContentTocItem>();

        var model = await _manifest.GetModelAsync();
        if (model is null)
        {
            return builder.ToImmutable();
        }

        var root = HierarchyRoot();

        builder.Add(new ContentTocItem(
            Title: _options.SectionTitle,
            Route: IndexRoute(),
            Order: _options.SectionOrder,
            HierarchyParts: root,
            SectionLabel: null,
            Locale: null)
        {
            Description = "The Aspire resource graph, generated from the app manifest.",
        });

        var order = 1;
        foreach (var res in model.Shown)
        {
            builder.Add(new ContentTocItem(
                Title: res.Name,
                Route: ResourceRoute(res.Name),
                Order: order++,
                HierarchyParts: [.. root, res.Name],
                SectionLabel: null,
                Locale: null)
            {
                Description = $"The {res.Kind.ToLowerInvariant()} resource '{res.Name}'.",
            });
        }

        return builder.ToImmutable();
    }

    /// <summary>One cross-reference per page so <c>&lt;xref:resource.…&gt;</c> resolves.</summary>
    public async Task<ImmutableList<CrossReference>> GetCrossReferencesAsync()
    {
        var builder = ImmutableList.CreateBuilder<CrossReference>();

        var model = await _manifest.GetModelAsync();
        if (model is null)
        {
            return builder.ToImmutable();
        }

        builder.Add(new CrossReference($"{_options.UidPrefix}.index", _options.SectionTitle, IndexRoute()));

        foreach (var res in model.Shown)
        {
            builder.Add(new CrossReference($"{_options.UidPrefix}.{res.Name}", res.Name, ResourceRoute(res.Name)));
        }

        return builder.ToImmutable();
    }

    /// <summary>Renders the index page (Mermaid topology plus resource table) through the shared Markdig pipeline.</summary>
    public async Task<PageContent> RenderIndexAsync(IContentRenderer renderer, AspireModel model)
    {
        var html = await RenderAsync(renderer, IndexRoute(), _options.SectionTitle, AspireMarkdownBuilder.IndexBody(model, _options));
        return new PageContent(_options.SectionTitle, "The Aspire resource graph, generated from the app manifest.", html);
    }

    /// <summary>Renders one resource page, or <c>null</c> when no shown resource matches the name.</summary>
    public async Task<PageContent?> RenderDetailAsync(IContentRenderer renderer, AspireModel model, string name)
    {
        var res = model.Shown.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (res is null)
        {
            return null;
        }

        var html = await RenderAsync(renderer, ResourceRoute(res.Name), res.Name, AspireMarkdownBuilder.ResourceBody(model, res, _options));
        return new PageContent(res.Name, $"The {res.Kind.ToLowerInvariant()} resource '{res.Name}'.", html);
    }

    private static async Task<string> RenderAsync(IContentRenderer renderer, ContentRoute route, string title, string markdown)
    {
        var parsed = new ParsedItem(route, new ArchitecturePageFrontMatter(title), markdown);
        var rendered = await renderer.RenderAsync(parsed);
        return rendered.Value is RenderedItem item ? item.Content.Html : string.Empty;
    }

    private string[] HierarchyRoot()
        => _options.BaseUrlPath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

    private ContentRoute IndexRoute() => Route(_options.BaseUrlPath);

    private ContentRoute ResourceRoute(string name) => Route($"{_options.BaseUrlPath}/{name}");

    private static ContentRoute Route(string canonical)
    {
        var trimmed = canonical.Trim('/');
        return new ContentRoute
        {
            CanonicalPath = new UrlPath("/" + trimmed),
            OutputFile = new FilePath($"{trimmed}/index.html"),
        };
    }

    private static DiscoveredItem RazorPage(ContentRoute route, Type component)
        => new(route, new RazorPageSource(component.AssemblyQualifiedName ?? component.FullName ?? component.Name));

    /// <summary>A rendered page: title, description, and HTML body.</summary>
    public sealed record PageContent(string Title, string? Description, string Html);

    /// <summary>Minimal front matter for a rendered architecture page — the renderer only needs a title.</summary>
    private sealed record ArchitecturePageFrontMatter(string Title) : IFrontMatter;
}
