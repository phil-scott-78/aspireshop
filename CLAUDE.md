# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Scope of work — read first

This repo is Microsoft's **Aspire Shop** sample with a Pennington documentation site grafted on. All
work should target the docs system, which is exactly four projects:

- **`AspireShop.Docs`** — the Pennington `DocSite` host (ASP.NET Core, `net10.0`) and hand-authored content.
- **`AspireShop.Docs.Aspire`** — Aspire-manifest → architecture- and configuration-reference integration library.
- **`AspireShop.Docs.OpenApi`** — OpenAPI-document → API-reference integration library.
- **`AspireShop.Docs.Integrations`** — project-files + NuGet → integrations-catalog integration library.

**Everything else is upstream sample code and must stay unchanged** — `AspireShop.AppHost`,
`AspireShop.Frontend`, `AspireShop.CatalogService`, `AspireShop.CatalogDb`,
`AspireShop.CatalogDbManager`, `AspireShop.BasketService`, `AspireShop.ServiceDefaults`. Touch them
only if a docs task strictly requires it (e.g. the AppHost line that wires `docs` into the graph),
and call out any such change explicitly.

## Commands

A **.NET 11 SDK is required** even though every project targets `net10.0`: `AspireShop.Docs`
references the Pennington engine by project path, and Pennington multi-targets `net10.0;net11.0`, so
restore evaluates its `net11.0` TFM. `global.json` pins the SDK version.

Pennington is referenced by **project path** at `..\..\penn\src\...` (i.e. `b:\penn`), so that repo
must sit next to this one for builds to restore. (Swapping these `ProjectReference`s for
`PackageReference`s once Pennington ships on NuGet removes both the `b:\penn` dependency and the
.NET 11 requirement.)

```bash
# Run the whole graph (shop + docs) under the Aspire dashboard; docs run live with hot reload.
dotnet run --project AspireShop.AppHost

# Build/serve just the docs (no running services needed — uses committed fixtures).
cd AspireShop.Docs
dotnet run                       # serve live
dotnet run -- build              # write static HTML to output/ (exits 1 on any error)
dotnet run -- build <baseUrl> <outDir>
dotnet run -- diag warnings      # report content issues (broken xref/links, etc.)

# Build a single project.
dotnet build AspireShop.Docs.OpenApi
```

There is no test project in this repo.

### Regenerating the committed data sources

The integration libraries read live data inside the AppHost and fall back to these committed files
for offline/static builds:

- **OpenAPI fixture** (`AspireShop.Docs/openapi/AspireShop.CatalogService.json`) — refreshed
  automatically when `AspireShop.CatalogService` builds.
- **Aspire manifest** (`AspireShop.Docs/aspire-manifest.json`) — refresh after changing the AppHost
  graph: `dotnet run --project AspireShop.AppHost -- --publisher manifest --output-path aspire-manifest.json`,
  then copy the result into `AspireShop.Docs/`. Drives both the architecture and configuration sections.
- **Integrations catalog** (`AspireShop.Docs/integrations.json`) — semi-authored: when running from the
  source tree (or the AppHost), the package set/versions are discovered live from the sibling
  `AspireShop.*` project files and each package's description/downloads are refreshed live from NuGet;
  this file is the offline/static-build fallback and the source of the authored `resources` mapping
  (which architecture resource each integration wires up) and `summary`. Refresh the package set after
  changing project references, and keep `resources` in step with the AppHost graph.

## Architecture

### How the docs site is assembled (`AspireShop.Docs/Program.cs`)

`AddServiceDefaults()` joins the docs to the Aspire graph (OpenTelemetry, health, service discovery,
resilient HttpClient). `AddDocSite(...)` configures the Pennington site. The three integration
libraries are wired in two ways that must stay in sync:

1. **`AdditionalRoutingAssemblies`** lists each integration assembly so the Blazor router can
   dispatch their `@page` routes through the DocSite layout.
2. Each content service is registered **once as a concrete singleton, then forwarded** to the
   `IContentService` role (`AddSingleton<IContentService>(sp => sp.GetRequiredService<...>())`) so
   route discovery and the Razor page component share the **same cached instance**. The architecture
   and configuration services additionally share a single `AspireManifestProvider` singleton so the
   manifest is read and parsed once for both.

Hand-authored content lives under `AspireShop.Docs/Content/` in a [Diátaxis](https://diataxis.fr)
layout (`tutorials/`, `how-to/`, `reference/`, `explanation/`). **The folder tree is the
navigation**; `_meta.yml` files set section title/order; pages carry YAML front matter. Search,
sitemap, RSS, and `llms.txt` are automatic. `Content/`, `openapi/`, `aspire-manifest.json`, and
`integrations.json` are copied to output so the deployed container is self-contained.

### How the three integration libraries work (the real pattern)

`AspireShop.Docs.Aspire` (architecture + configuration), `AspireShop.Docs.OpenApi` (API), and
`AspireShop.Docs.Integrations` (integrations catalog) all follow the **`IContentService` +
`RazorPageSource`** pattern — they do **not** write Markdown files. Each:

- Reads its source **once into an `AsyncLazy<TModel?>`** and caches it (for the Aspire lib the cache
  lives in the shared `AspireManifestProvider`). Source acquisition tries a **live** read first
  (OpenAPI: the catalog service URL injected via the `services:catalogservice:...` config keys;
  manifest: read from the content root; integrations: the sibling `AspireShop.*` project files plus
  live NuGet enrichment), then **falls back to the committed fixture**. A `null` model means "no
  source available" and the section silently disappears.
- Parses the raw source into a small immutable model (`AspireModel` / `OpenApiModel` /
  `IntegrationsModel`) with a dependency-free parser, then turns the model into Pennington-flavoured
  **Markdown** via a `MarkdownBuilder`.
- Implements `IContentService`: `DiscoverAsync` yields one `RazorPageSource`-backed route per item
  (index + per-resource / per-operation / per-integration, plus a data-models page for OpenAPI);
  `GetContentTocEntriesAsync` places them in the sidebar/search; `GetCrossReferencesAsync` registers
  `uid:` xref targets. Each section's URL prefix, titles, and uid prefix are configurable via an
  options record (`AspireDocsOptions` / `AspireConfigurationDocsOptions` / `OpenApiDocsOptions` /
  `IntegrationDocsOptions`).
- Ships a single Razor page (`ArchitecturePage.razor` / `ConfigurationPage.razor` /
  `CatalogApiPage.razor` / `IntegrationsPage.razor`) with one optional-parameter `@page` route that
  owns every page in the section. It renders the model-derived Markdown through the shared
  `IContentRenderer` (Markdig pipeline) and injects the HTML into the DocSite layout, so generated
  pages inherit sidebar, search, theme, and on-page outline. Unknown names call `MarkNotFound()`.

The default routes are `/reference/architecture` (Mermaid topology + a page per resource; reference
edges are recovered from manifest placeholders like `{catalogdb.connectionString}`),
`/reference/configuration` (per-resource injected settings grouped by category, from the same
manifest), `/reference/api` (operations table + per-operation pages + data models), and
`/reference/integrations` (hosting/client packages + a page per integration, cross-linked to the
resources they wire up).

### Keep the integration libraries graduation-ready

`AspireShop.Docs.Aspire`, `AspireShop.Docs.OpenApi`, and `AspireShop.Docs.Integrations` are
prototypes for future `Pennington.Aspire` / `Pennington.OpenApi` NuGet packages. Keep them
**dependency-light**: each references only the Pennington engine and `Microsoft.AspNetCore.App` —
**no Aspire references**, and the parsers must stay free of Pennington/Aspire types so they remain
trivially testable and extractable. Acquiring live data (HttpClient, service-discovery config, file
paths) is the *host's* responsibility, passed in — see `OpenApiSpecSource.ReadAsync`,
`ProjectIntegrationSource`, and the `LoadAsync` methods.

## Conventions

`.editorconfig` is authoritative (4-space C#, `system` usings first, file-scoped namespaces, UTF-8
BOM, final newline). Match the heavy XML-doc-comment style already present in the integration
libraries when adding public types there.
