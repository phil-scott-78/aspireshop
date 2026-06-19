using System.Collections.Immutable;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Pennington.Content;
using Pennington.FrontMatter;
using Pennington.Infrastructure;
using Pennington.Pipeline;
using Pennington.Routing;

namespace AspireShop.Docs.OpenApi;

/// <summary>Where the API-reference section lands and how its routes and xref ids are named.</summary>
public sealed record OpenApiDocsOptions
{
    /// <summary>Sidebar/section title and the index page title.</summary>
    public string SectionTitle { get; init; } = "Catalog API";

    /// <summary>Absolute URL prefix the pages live under (no trailing slash), e.g. <c>/reference/api</c>.</summary>
    public string BaseUrlPath { get; init; } = "/reference/api";

    /// <summary>Prefix for stable <c>uid:</c> xref ids, e.g. <c>api.catalog</c>.</summary>
    public string UidPrefix { get; init; } = "api.catalog";

    /// <summary>Sort order of the section's index within its sidebar group (lower sorts first).</summary>
    public int SectionOrder { get; init; } = 2;
}

/// <summary>
/// Surfaces the catalog service's OpenAPI document as a routed, navigable section of the docs
/// site — without writing any Markdown. The spec is read once (live from the running service when
/// inside the Aspire graph, otherwise from the committed fixture) and cached in an
/// <see cref="AsyncLazy{T}"/>. <see cref="DiscoverAsync"/> projects one route per operation
/// (each backed by a Razor page that renders through the DocSite layout), and the TOC/xref methods
/// wire those routes into the sidebar, search index, and cross-reference table.
/// </summary>
public sealed class CatalogApiContentService : IContentService
{
    private readonly OpenApiDocsOptions _options;
    private readonly AsyncLazy<OpenApiModel?> _modelLazy;

    /// <summary>Creates the service; the spec fetch runs once on first access and is then cached.</summary>
    public CatalogApiContentService(IConfiguration config, IHostEnvironment env, OpenApiDocsOptions? options = null)
    {
        _options = options ?? new OpenApiDocsOptions();
        _modelLazy = new AsyncLazy<OpenApiModel?>(() => LoadAsync(config, env, _options));
    }

    /// <inheritdoc/>
    public string DefaultSectionLabel => _options.SectionTitle;

    /// <inheritdoc/>
    public int SearchPriority => 0;

    /// <summary>The parsed OpenAPI model, or <c>null</c> when no spec could be read. Awaits the one shared fetch.</summary>
    public Task<OpenApiModel?> GetModelAsync() => _modelLazy.Task;

    /// <summary>
    /// The index route plus one route per operation and a data-models route, each backed by a
    /// <see cref="RazorPageSource"/>: the build crawler fetches the URL and the Blazor router
    /// dispatches it to the page component, which renders the body through the DocSite layout.
    /// </summary>
    public async IAsyncEnumerable<DiscoveredItem> DiscoverAsync()
    {
        var model = await _modelLazy;
        if (model is null)
        {
            yield break;
        }

        yield return RazorPage(IndexRoute(), typeof(CatalogApiPage));

        foreach (var op in model.Operations)
        {
            yield return RazorPage(OperationRoute(op.Slug), typeof(CatalogApiPage));
        }

        if (model.Schemas.Count > 0)
        {
            yield return RazorPage(ModelsRoute(), typeof(CatalogApiPage));
        }
    }

    /// <summary>No static files to copy — the spec is transformed, not republished.</summary>
    public Task<ImmutableList<ContentToCopy>> GetContentToCopyAsync()
        => Task.FromResult(ImmutableList<ContentToCopy>.Empty);

    /// <summary>TOC entries place the section and its operations in the sidebar and search index.</summary>
    public async Task<ImmutableList<ContentTocItem>> GetContentTocEntriesAsync()
    {
        var builder = ImmutableList.CreateBuilder<ContentTocItem>();

        var model = await _modelLazy;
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
            Description = $"Auto-generated reference for {model.Title}.",
        });

        var order = 1;
        foreach (var op in model.Operations)
        {
            builder.Add(new ContentTocItem(
                Title: $"{op.Method} {op.Path}",
                Route: OperationRoute(op.Slug),
                Order: order++,
                HierarchyParts: [.. root, op.Slug],
                SectionLabel: null,
                Locale: null)
            {
                Description = op.Summary,
                Tags = ["api"],
            });
        }

        if (model.Schemas.Count > 0)
        {
            builder.Add(new ContentTocItem(
                Title: "Data models",
                Route: ModelsRoute(),
                Order: 99,
                HierarchyParts: [.. root, "models"],
                SectionLabel: null,
                Locale: null));
        }

        return builder.ToImmutable();
    }

    /// <summary>One cross-reference per page so <c>&lt;xref:api.catalog.…&gt;</c> resolves.</summary>
    public async Task<ImmutableList<CrossReference>> GetCrossReferencesAsync()
    {
        var builder = ImmutableList.CreateBuilder<CrossReference>();

        var model = await _modelLazy;
        if (model is null)
        {
            return builder.ToImmutable();
        }

        builder.Add(new CrossReference($"{_options.UidPrefix}.index", _options.SectionTitle, IndexRoute()));

        foreach (var op in model.Operations)
        {
            builder.Add(new CrossReference(
                $"{_options.UidPrefix}.{op.Slug}", $"{op.Method} {op.Path}", OperationRoute(op.Slug)));
        }

        if (model.Schemas.Count > 0)
        {
            builder.Add(new CrossReference($"{_options.UidPrefix}.models", "Data models", ModelsRoute()));
        }

        return builder.ToImmutable();
    }

    /// <summary>Renders the index page (the table of operations) through the shared Markdig pipeline.</summary>
    public async Task<PageContent> RenderIndexAsync(IContentRenderer renderer, OpenApiModel model)
    {
        var html = await RenderAsync(renderer, IndexRoute(), _options.SectionTitle, OpenApiMarkdownBuilder.IndexBody(model, _options));
        return new PageContent(_options.SectionTitle, $"Auto-generated reference for {model.Title}.", html);
    }

    /// <summary>
    /// Renders the detail page for <paramref name="slug"/> — an operation, or the data-models page
    /// when the slug is <c>models</c>. Returns <c>null</c> when the slug matches neither.
    /// </summary>
    public async Task<PageContent?> RenderDetailAsync(IContentRenderer renderer, OpenApiModel model, string slug)
    {
        if (string.Equals(slug, "models", StringComparison.OrdinalIgnoreCase))
        {
            if (model.Schemas.Count == 0)
            {
                return null;
            }

            var modelsHtml = await RenderAsync(renderer, ModelsRoute(), "Data models", OpenApiMarkdownBuilder.ModelsBody(model));
            return new PageContent("Data models", $"Schemas used by {model.Title}.", modelsHtml);
        }

        var op = model.Operations.FirstOrDefault(o => string.Equals(o.Slug, slug, StringComparison.OrdinalIgnoreCase));
        if (op is null)
        {
            return null;
        }

        var title = $"{op.Method} {op.Path}";
        var html = await RenderAsync(renderer, OperationRoute(op.Slug), title, OpenApiMarkdownBuilder.OperationBody(model, op, _options));
        return new PageContent(title, op.Summary ?? title, html);
    }

    private static async Task<string> RenderAsync(IContentRenderer renderer, ContentRoute route, string title, string markdown)
    {
        var parsed = new ParsedItem(route, new ApiPageFrontMatter(title), markdown);
        var rendered = await renderer.RenderAsync(parsed);
        return rendered.Value is RenderedItem item ? item.Content.Html : string.Empty;
    }

    private string[] HierarchyRoot()
        => _options.BaseUrlPath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

    private ContentRoute IndexRoute() => Route(_options.BaseUrlPath);

    private ContentRoute OperationRoute(string slug) => Route($"{_options.BaseUrlPath}/{slug}");

    private ContentRoute ModelsRoute() => Route($"{_options.BaseUrlPath}/models");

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

    private static async Task<OpenApiModel?> LoadAsync(IConfiguration config, IHostEnvironment env, OpenApiDocsOptions options)
    {
        var fixturePath = Path.Combine(env.ContentRootPath, "openapi", "AspireShop.CatalogService.json");

        // Aspire injects the catalog service's concrete URL into configuration when the docs
        // resource references it; use that for the live fetch, otherwise fall back to the fixture.
        var baseUrl = config["services:catalogservice:http:0"] ?? config["services:catalogservice:https:0"];
        HttpClient? http = null;
        string? url = null;
        if (!string.IsNullOrEmpty(baseUrl))
        {
            http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            url = baseUrl.TrimEnd('/') + "/openapi/v1.json";
        }

        OpenApiSpecSource.Result result;
        try
        {
            result = await OpenApiSpecSource.ReadAsync(http, url, fixturePath);
        }
        finally
        {
            http?.Dispose();
        }

        return result.Json is null ? null : OpenApiParser.Parse(result.Json);
    }

    /// <summary>A rendered page: title, description, and HTML body.</summary>
    public sealed record PageContent(string Title, string? Description, string Html);

    /// <summary>Minimal front matter for a rendered API page — the renderer only needs a title.</summary>
    private sealed record ApiPageFrontMatter(string Title) : IFrontMatter;
}
