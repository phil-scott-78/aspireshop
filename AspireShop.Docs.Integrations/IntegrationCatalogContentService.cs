using System.Collections.Immutable;
using Microsoft.Extensions.Hosting;
using Pennington.Content;
using Pennington.FrontMatter;
using Pennington.Infrastructure;
using Pennington.Pipeline;
using Pennington.Routing;

namespace AspireShop.Docs.Integrations;

/// <summary>Where the integrations section lands and how its routes and xref ids are named.</summary>
public sealed record IntegrationDocsOptions
{
    /// <summary>Sidebar/section title and the index page title.</summary>
    public string SectionTitle { get; init; } = "Integrations";

    /// <summary>Absolute URL prefix the pages live under (no trailing slash), e.g. <c>/reference/integrations</c>.</summary>
    public string BaseUrlPath { get; init; } = "/reference/integrations";

    /// <summary>Prefix for stable <c>uid:</c> xref ids, e.g. <c>integration</c>.</summary>
    public string UidPrefix { get; init; } = "integration";

    /// <summary>Sort order of the section's index within its sidebar group (lower sorts first).</summary>
    public int SectionOrder { get; init; } = 4;

    /// <summary>URL prefix of the architecture section, used to cross-link each integration to the
    /// resource it wires up. Keep in sync with <c>AspireDocsOptions.BaseUrlPath</c>.</summary>
    public string ArchitectureBaseUrlPath { get; init; } = "/reference/architecture";
}

/// <summary>
/// Surfaces the Aspire integrations this app is composed from as a routed, navigable section of the
/// docs site — without writing any Markdown. The package set is discovered from the sibling project
/// files (live, when running from source or inside the AppHost), enriched live from NuGet, and falls
/// back to the committed <c>integrations.json</c> fixture for offline/static builds. The result is
/// read once and cached in an <see cref="AsyncLazy{T}"/>. <see cref="DiscoverAsync"/> projects the
/// index plus one route per integration (each backed by a Razor page that renders through the
/// DocSite layout), and the TOC/xref methods wire those routes into the sidebar, search index, and
/// cross-reference table.
/// </summary>
public sealed class IntegrationCatalogContentService : IContentService
{
    private readonly IntegrationDocsOptions _options;
    private readonly AsyncLazy<IntegrationsModel?> _modelLazy;

    /// <summary>Creates the service; discovery + enrichment runs once on first access and is then cached.</summary>
    public IntegrationCatalogContentService(IHostEnvironment env, IntegrationDocsOptions? options = null)
    {
        _options = options ?? new IntegrationDocsOptions();
        _modelLazy = new AsyncLazy<IntegrationsModel?>(() => LoadAsync(env, _options));
    }

    /// <inheritdoc/>
    public string DefaultSectionLabel => _options.SectionTitle;

    /// <inheritdoc/>
    public int SearchPriority => 0;

    /// <summary>The integration catalog, or <c>null</c> when nothing could be resolved. Awaits the one shared load.</summary>
    public Task<IntegrationsModel?> GetModelAsync() => _modelLazy.Task;

    /// <summary>The index route plus one route per integration, each backed by a <see cref="RazorPageSource"/>.</summary>
    public async IAsyncEnumerable<DiscoveredItem> DiscoverAsync()
    {
        var model = await _modelLazy;
        if (model is null)
        {
            yield break;
        }

        yield return RazorPage(IndexRoute(), typeof(IntegrationsPage));

        foreach (var integration in model.Integrations)
        {
            yield return RazorPage(DetailRoute(integration.Slug), typeof(IntegrationsPage));
        }
    }

    /// <summary>No static files to copy — the catalog is transformed, not republished.</summary>
    public Task<ImmutableList<ContentToCopy>> GetContentToCopyAsync()
        => Task.FromResult(ImmutableList<ContentToCopy>.Empty);

    /// <summary>TOC entries place the section and its integrations in the sidebar and search index.</summary>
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
            Description = "The Aspire integrations this app is composed from, discovered from its project files.",
        });

        var order = 1;
        foreach (var integration in model.Integrations)
        {
            builder.Add(new ContentTocItem(
                Title: integration.PackageId,
                Route: DetailRoute(integration.Slug),
                Order: order++,
                HierarchyParts: [.. root, integration.Slug],
                SectionLabel: null,
                Locale: null)
            {
                Description = integration.Summary ?? $"{integration.KindLabel}.",
                Tags = ["integration", integration.Kind == IntegrationKind.Hosting ? "hosting" : "client"],
            });
        }

        return builder.ToImmutable();
    }

    /// <summary>One cross-reference per page so <c>&lt;xref:integration.…&gt;</c> resolves.</summary>
    public async Task<ImmutableList<CrossReference>> GetCrossReferencesAsync()
    {
        var builder = ImmutableList.CreateBuilder<CrossReference>();

        var model = await _modelLazy;
        if (model is null)
        {
            return builder.ToImmutable();
        }

        builder.Add(new CrossReference($"{_options.UidPrefix}.index", _options.SectionTitle, IndexRoute()));

        foreach (var integration in model.Integrations)
        {
            builder.Add(new CrossReference(
                $"{_options.UidPrefix}.{integration.Slug}", integration.PackageId, DetailRoute(integration.Slug)));
        }

        return builder.ToImmutable();
    }

    /// <summary>Renders the index page (the integration tables) through the shared Markdig pipeline.</summary>
    public async Task<PageContent> RenderIndexAsync(IContentRenderer renderer, IntegrationsModel model)
    {
        var markdown = IntegrationsMarkdownBuilder.IndexBody(model, _options, _options.ArchitectureBaseUrlPath);
        var html = await RenderAsync(renderer, IndexRoute(), _options.SectionTitle, markdown);
        return new PageContent(_options.SectionTitle, "The Aspire integrations this app is composed from.", html);
    }

    /// <summary>Renders one integration's page, or <c>null</c> when no integration matches the slug.</summary>
    public async Task<PageContent?> RenderDetailAsync(IContentRenderer renderer, IntegrationsModel model, string slug)
    {
        var integration = model.Integrations.FirstOrDefault(
            i => string.Equals(i.Slug, slug, StringComparison.OrdinalIgnoreCase));
        if (integration is null)
        {
            return null;
        }

        var markdown = IntegrationsMarkdownBuilder.DetailBody(model, integration, _options, _options.ArchitectureBaseUrlPath);
        var html = await RenderAsync(renderer, DetailRoute(integration.Slug), integration.PackageId, markdown);
        return new PageContent(
            integration.PackageId,
            integration.Summary ?? $"{integration.KindLabel} used by {string.Join(", ", integration.UsedByProjects)}.",
            html);
    }

    private static async Task<string> RenderAsync(IContentRenderer renderer, ContentRoute route, string title, string markdown)
    {
        var parsed = new ParsedItem(route, new IntegrationPageFrontMatter(title), markdown);
        var rendered = await renderer.RenderAsync(parsed);
        return rendered.Value is RenderedItem item ? item.Content.Html : string.Empty;
    }

    private string[] HierarchyRoot()
        => _options.BaseUrlPath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

    private ContentRoute IndexRoute() => Route(_options.BaseUrlPath);

    private ContentRoute DetailRoute(string slug) => Route($"{_options.BaseUrlPath}/{slug}");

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

    private static async Task<IntegrationsModel?> LoadAsync(IHostEnvironment env, IntegrationDocsOptions options)
    {
        var contentRoot = env.ContentRootPath;
        var solutionRoot = Directory.GetParent(contentRoot)?.FullName;
        var fixturePath = Path.Combine(contentRoot, "integrations.json");

        // 1. Discover the referenced Aspire packages from the sibling project files (live read).
        var discovered = await DiscoverFromProjectsAsync(solutionRoot);

        // 2. Read the committed fixture — the fallback set, and the source of the authored
        //    resource mapping / summaries layered onto discovered packages.
        var fixtureJson = await ProjectIntegrationSource.ReadFixtureAsync(fixturePath);
        IReadOnlyList<Integration> fixtureList = fixtureJson is null
            ? []
            : IntegrationCatalogParser.ParseFixture(fixtureJson);
        var fixtureById = fixtureList.ToDictionary(i => i.PackageId, StringComparer.Ordinal);

        // 3. Pick the base set: discovered packages when available, else the fixture as-is.
        IReadOnlyList<Integration> baseSet = discovered.Count > 0
            ? discovered.Select(d => Merge(d, fixtureById.GetValueOrDefault(d.PackageId))).ToList()
            : fixtureList;

        if (baseSet.Count == 0)
        {
            return null;
        }

        // 4. Enrich each package live from NuGet (best-effort; keeps fixture values on failure).
        var enriched = await EnrichAsync(baseSet);

        var ordered = enriched
            .OrderBy(i => i.Kind)
            .ThenBy(i => i.PackageId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new IntegrationsModel(ordered);
    }

    private static async Task<IReadOnlyList<Integration>> DiscoverFromProjectsAsync(string? solutionRoot)
    {
        var projectFiles = await ProjectIntegrationSource.ReadProjectFilesAsync(solutionRoot);

        // Accumulate per package id: the kind, a version, and which projects reference it.
        var acc = new Dictionary<string, (IntegrationKind Kind, string? Version, SortedSet<string> UsedBy)>(StringComparer.Ordinal);
        foreach (var pf in projectFiles)
        {
            foreach (var pref in IntegrationCatalogParser.ParsePackageReferences(pf.Xml))
            {
                if (Integration.ClassifyKind(pref.Id) is not { } kind)
                {
                    continue;
                }

                if (!acc.TryGetValue(pref.Id, out var entry))
                {
                    entry = (kind, pref.Version, new SortedSet<string>(StringComparer.Ordinal));
                }

                entry.Version ??= pref.Version;
                entry.UsedBy.Add(pf.ProjectName);
                acc[pref.Id] = entry;
            }
        }

        return acc.Select(kv => new Integration(
            PackageId: kv.Key,
            Slug: Integration.SlugFor(kv.Key),
            Kind: kv.Value.Kind,
            Version: kv.Value.Version,
            UsedByProjects: [.. kv.Value.UsedBy],
            Resources: [],
            Summary: null,
            Description: null,
            ProjectUrl: null,
            LicenseExpression: null,
            TotalDownloads: null,
            LatestVersion: null)).ToList();
    }

    /// <summary>Layers the fixture's authored fields (resources, summary, and offline-cached text)
    /// onto a discovered package without overwriting what discovery already knows.</summary>
    private static Integration Merge(Integration discovered, Integration? authored)
        => authored is null
            ? discovered
            : discovered with
            {
                Version = discovered.Version ?? authored.Version,
                Resources = authored.Resources,
                Summary = authored.Summary,
                Description = authored.Description,
                ProjectUrl = authored.ProjectUrl,
                LicenseExpression = authored.LicenseExpression,
            };

    private static async Task<IReadOnlyList<Integration>> EnrichAsync(IReadOnlyList<Integration> integrations)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

        var tasks = integrations.Select(async integration =>
        {
            var json = await ProjectIntegrationSource.FetchNuGetAsync(http, integration.PackageId);
            if (json is null || IntegrationCatalogParser.ParseNuGetSearch(json) is not { } info)
            {
                return integration;
            }

            return integration with
            {
                Description = info.Description ?? integration.Description,
                LatestVersion = info.LatestVersion ?? integration.LatestVersion,
                TotalDownloads = info.TotalDownloads ?? integration.TotalDownloads,
                ProjectUrl = info.ProjectUrl ?? integration.ProjectUrl,
                LicenseExpression = info.License ?? integration.LicenseExpression,
            };
        });

        return await Task.WhenAll(tasks);
    }

    /// <summary>A rendered page: title, description, and HTML body.</summary>
    public sealed record PageContent(string Title, string? Description, string Html);

    /// <summary>Minimal front matter for a rendered integration page — the renderer only needs a title.</summary>
    private sealed record IntegrationPageFrontMatter(string Title) : IFrontMatter;
}
