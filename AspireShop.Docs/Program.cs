using AspireShop.Docs.Aspire;
using AspireShop.Docs.Integrations;
using AspireShop.Docs.OpenApi;
using Beck;
using Pennington.Content;
using Pennington.DocSite;

var builder = WebApplication.CreateBuilder(args);

// Join the Aspire app graph like every other service: OpenTelemetry, health checks,
// service discovery, and resilient HttpClient defaults. Service discovery is the part
// that later lets the OpenAPI integration fetch a service's spec by name (for example
// "https+http://catalogservice") when the docs run inside the AppHost.
builder.AddServiceDefaults();

// The whole docs experience — sidebar built from the Content/ folder tree, full-text
// search, dark mode, page outline, sitemap, RSS, and llms.txt — with no Node toolchain.
// `dotnet run` serves it live (hot reload under the Aspire dashboard); `dotnet run -- build`
// writes the static site.
builder.Services.AddDocSite(() => new DocSiteOptions
{
    SiteTitle = "Aspire Shop Docs",
    SiteDescription =
        "Developer documentation for the Aspire Shop sample — how to run it, the service " +
        "architecture, and the APIs. Built with Pennington, no Node toolchain required.",
    CanonicalBaseUrl = "https://aspire-shop-docs.example",
    GitHubUrl = "https://github.com/microsoft/aspire-samples",
    HeaderContent =
        """<a href="/" class="font-display font-semibold">Aspire Shop <span class="text-base-500">/ docs</span></a>""",
    FooterContent =
        """<footer class="mt-16 py-8 text-center text-sm text-base-500">Aspire Shop sample documentation — built with Pennington, no Node required.</footer>""",

    // Load the Beck client (shipped by the Beck package as a static web asset) so it can hydrate
    // the ```beck topology block on the architecture page into an animated diagram.
    AdditionalHtmlHeadContent = BeckAssets.ScriptTag,

    // The API reference and architecture sections are served at runtime by the two integration
    // libraries below. Their pages are Razor @page components, so the DocSite router must scan
    // those assemblies to dispatch the routes — and render them through the standard layout.
    AdditionalRoutingAssemblies =
    [
        typeof(CatalogApiContentService).Assembly,
        typeof(AspireArchitectureContentService).Assembly,
        typeof(IntegrationCatalogContentService).Assembly,
    ],
});

// Four data-driven sections, contributed as content services rather than generated Markdown. The
// API reference comes from the catalog service's OpenAPI document; the architecture/topology and
// configuration sections from the Aspire app model; the integrations catalog from the project files
// (enriched live from NuGet). Each source is read once and cached, and surfaces as routed pages with
// sidebar nav, search, xref, and sitemap entries — no files written. Register the concrete service
// once, then forward the IContentService role to the same instance so discovery and the page
// components share one cache. All fall back to committed sources when the live ones aren't reachable.
builder.Services.AddSingleton<CatalogApiContentService>();
builder.Services.AddSingleton<IContentService>(sp => sp.GetRequiredService<CatalogApiContentService>());

// The architecture and configuration sections read the same manifest, so they share one provider
// that reads and parses it a single time.
builder.Services.AddSingleton<AspireManifestProvider>();
builder.Services.AddSingleton<AspireArchitectureContentService>();
builder.Services.AddSingleton<IContentService>(sp => sp.GetRequiredService<AspireArchitectureContentService>());
builder.Services.AddSingleton<AspireConfigurationContentService>();
builder.Services.AddSingleton<IContentService>(sp => sp.GetRequiredService<AspireConfigurationContentService>());

builder.Services.AddSingleton<IntegrationCatalogContentService>();
builder.Services.AddSingleton<IContentService>(sp => sp.GetRequiredService<IntegrationCatalogContentService>());

var app = builder.Build();

app.UseDocSite();

await app.RunDocSiteAsync(args);
