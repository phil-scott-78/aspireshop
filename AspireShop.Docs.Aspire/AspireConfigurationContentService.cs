using System.Collections.Immutable;
using Pennington.Content;
using Pennington.FrontMatter;
using Pennington.Pipeline;
using Pennington.Routing;

namespace AspireShop.Docs.Aspire;

/// <summary>Where the configuration section lands and how its routes and xref ids are named.</summary>
public sealed record AspireConfigurationDocsOptions
{
    /// <summary>Sidebar/section title and the index page title.</summary>
    public string SectionTitle { get; init; } = "Configuration";

    /// <summary>Absolute URL prefix the pages live under (no trailing slash), e.g. <c>/reference/configuration</c>.</summary>
    public string BaseUrlPath { get; init; } = "/reference/configuration";

    /// <summary>Prefix for stable <c>uid:</c> xref ids, e.g. <c>config</c>.</summary>
    public string UidPrefix { get; init; } = "config";

    /// <summary>Sort order of the section's index within its sidebar group (lower sorts first).</summary>
    public int SectionOrder { get; init; } = 5;

    /// <summary>URL prefix of the architecture section, used to cross-link config values to the
    /// resource they reference. Keep in sync with <c>AspireDocsOptions.BaseUrlPath</c>.</summary>
    public string ArchitectureBaseUrlPath { get; init; } = "/reference/architecture";
}

/// <summary>
/// Surfaces the configuration the AppHost injects into each resource — connection strings, service
/// discovery URLs, endpoint/port settings, OpenTelemetry options, and integration settings — as a
/// routed, navigable section of the docs site, without writing any Markdown. It reads the same
/// manifest as the architecture section via the shared <see cref="AspireManifestProvider"/>, so the
/// model is read once. <see cref="DiscoverAsync"/> projects the index plus one route per shown
/// resource (each backed by a Razor page that renders through the DocSite layout), and the TOC/xref
/// methods wire those routes into the sidebar, search index, and cross-reference table.
/// </summary>
public sealed class AspireConfigurationContentService : IContentService
{
    private readonly AspireManifestProvider _manifest;
    private readonly AspireConfigurationDocsOptions _options;

    /// <summary>Creates the service over the shared manifest provider (read once and cached there).</summary>
    public AspireConfigurationContentService(AspireManifestProvider manifest, AspireConfigurationDocsOptions? options = null)
    {
        _manifest = manifest;
        _options = options ?? new AspireConfigurationDocsOptions();
    }

    /// <inheritdoc/>
    public string DefaultSectionLabel => _options.SectionTitle;

    /// <inheritdoc/>
    public int SearchPriority => 0;

    /// <summary>The parsed Aspire model, or <c>null</c> when no manifest was found. Awaits the one shared read.</summary>
    public Task<AspireModel?> GetModelAsync() => _manifest.GetModelAsync();

    /// <summary>The index route plus one route per shown resource, each backed by a <see cref="RazorPageSource"/>.</summary>
    public async IAsyncEnumerable<DiscoveredItem> DiscoverAsync()
    {
        var model = await _manifest.GetModelAsync();
        if (model is null)
        {
            yield break;
        }

        yield return RazorPage(IndexRoute(), typeof(ConfigurationPage));

        foreach (var res in model.Shown)
        {
            yield return RazorPage(ResourceRoute(res.Name), typeof(ConfigurationPage));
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
            Description = "The configuration the AppHost injects into each resource, from the app manifest.",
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
                Description = $"Configuration injected into the {res.Kind.ToLowerInvariant()} resource '{res.Name}'.",
                Tags = ["configuration"],
            });
        }

        return builder.ToImmutable();
    }

    /// <summary>One cross-reference per page so <c>&lt;xref:config.…&gt;</c> resolves.</summary>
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

    /// <summary>Renders the index page (the per-resource configuration summary) through the shared Markdig pipeline.</summary>
    public async Task<PageContent> RenderIndexAsync(IContentRenderer renderer, AspireModel model)
    {
        var markdown = AspireConfigMarkdownBuilder.IndexBody(model, _options);
        var html = await RenderAsync(renderer, IndexRoute(), _options.SectionTitle, markdown);
        return new PageContent(_options.SectionTitle, "The configuration the AppHost injects into each resource.", html);
    }

    /// <summary>Renders one resource's configuration page, or <c>null</c> when no shown resource matches the name.</summary>
    public async Task<PageContent?> RenderDetailAsync(IContentRenderer renderer, AspireModel model, string name)
    {
        var res = model.Shown.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (res is null)
        {
            return null;
        }

        var markdown = AspireConfigMarkdownBuilder.ResourceBody(model, res, _options);
        var html = await RenderAsync(renderer, ResourceRoute(res.Name), res.Name, markdown);
        return new PageContent($"{res.Name} configuration", $"Configuration injected into the {res.Kind.ToLowerInvariant()} resource '{res.Name}'.", html);
    }

    private static async Task<string> RenderAsync(IContentRenderer renderer, ContentRoute route, string title, string markdown)
    {
        var parsed = new ParsedItem(route, new ConfigurationPageFrontMatter(title), markdown);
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

    /// <summary>Minimal front matter for a rendered configuration page — the renderer only needs a title.</summary>
    private sealed record ConfigurationPageFrontMatter(string Title) : IFrontMatter;
}
