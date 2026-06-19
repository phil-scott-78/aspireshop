# Aspire Shop + Pennington (a self-documenting Aspire app)

This repo is Microsoft's **Aspire Shop** sample with a **[Pennington](https://github.com/phil-scott-78/pennington)**
documentation site grafted on as a first-class Aspire resource. The docs site documents the app —
and, where it can, **generates its own content from the app's own metadata**: the catalog service's
OpenAPI document, the Aspire app model, and the projects' package references. No Node toolchain is
involved anywhere.

## What Pennington brings to the table

Pennington is a .NET content engine: Markdown + YAML front matter rendered by Blazor and styled with
MonorailCSS, served from an ASP.NET Core host. In this sample it earns its place four ways:

1. **A full docs site with no Node toolchain.** `AddDocSite(...)` gives you a themed site with a
   sidebar, full-text search, dark mode, an on-page outline, a sitemap, RSS, and `llms.txt` —
   automatically. The `Content/` folder tree **is** the navigation, laid out by
   [Diátaxis](https://diataxis.fr) (`tutorials/` · `how-to/` · `reference/` · `explanation/`);
   `_meta.yml` sets section titles and order, and YAML front matter carries per-page metadata.

2. **Docs generated from the app, not hand-written.** Four reference sections are contributed *at
   runtime* by integration libraries that implement Pennington's `IContentService`. They never write
   Markdown to disk — each reads its source **once and caches it**, projects one route per item, and
   renders a model-derived page through the normal DocSite layout. So generated pages get sidebar
   nav, search, `uid:` cross-references, sitemap, and `llms.txt` for free, and stay in sync with the
   app instead of drifting:

   | Section | Source | Library |
   | --- | --- | --- |
   | `/reference/api` | Catalog service's OpenAPI document — operations table, a page per operation, and data-model pages | [`AspireShop.Docs.OpenApi`](./AspireShop.Docs.OpenApi) |
   | `/reference/architecture` | Aspire app model — a [Beck](https://www.nuget.org/packages/Beck) animated topology diagram plus a page per resource (endpoints, dependencies, dependents) | [`AspireShop.Docs.Aspire`](./AspireShop.Docs.Aspire) |
   | `/reference/configuration` | Aspire app model — the settings injected into each resource, grouped by category | [`AspireShop.Docs.Aspire`](./AspireShop.Docs.Aspire) |
   | `/reference/integrations` | Project files + live NuGet enrichment — hosting/client packages and a page per integration, cross-linked to the resources they wire up | [`AspireShop.Docs.Integrations`](./AspireShop.Docs.Integrations) |

3. **Live when it can be, fixtures when it can't.** Each source tries a **live** read first (OpenAPI
   over service discovery, the manifest from the content root, packages from the sibling projects +
   NuGet) and **falls back to a committed file** for offline and static builds. A missing source just
   makes that section disappear — the build never breaks.

4. **It runs as part of the app.** The docs site is wired into the AppHost like any other resource
   (`builder.AddProject<Projects.AspireShop_Docs>("docs")` with `.WithExternalHttpEndpoints()` and a
   reference to `catalogservice`). Locally it runs under the Aspire dashboard with hot reload; it
   deploys either as a **live container** (API reference stays current, search runs in-process) or as
   a **static export** for GitHub Pages / Azure Static Web Apps.

Pages can use the full authoring surface too — alerts, tabbed code, Beck diagrams, tables, and
`uid:` cross-references — whether the Markdown is hand-written or model-derived.

## The shop

Browse a product catalog served by the Catalog service and add items to a cart held by the Basket
service.

| Storefront | Cart |
| --- | --- |
| ![Aspire Shop storefront](./images/aspireshop-frontend-light.png#gh-light-mode-only)![Aspire Shop storefront](./images/aspireshop-frontend-dark.png#gh-dark-mode-only) | ![Aspire Shop cart](./images/aspireshop-cart-light.png#gh-light-mode-only)![Aspire Shop cart](./images/aspireshop-cart-dark.png#gh-dark-mode-only) |

The app is four .NET services plus shared defaults:

- **AspireShop.Frontend** — ASP.NET Core Blazor storefront (the only external endpoint).
- **AspireShop.CatalogService** — HTTP + OpenAPI API over a PostgreSQL catalog database.
- **AspireShop.CatalogDbManager** — initializes/updates the catalog database.
- **AspireShop.BasketService** — gRPC service over a Redis-backed cart.
- **AspireShop.ServiceDefaults** — shared OpenTelemetry / health / service-discovery defaults.

Everything outside `AspireShop.Docs*` is the upstream Aspire Shop sample, kept intact.

## The docs projects

- **[`AspireShop.Docs`](./AspireShop.Docs)** — the Pennington `DocSite` host (ASP.NET Core, `net10.0`)
  and all hand-authored content under `Content/`.
- **[`AspireShop.Docs.OpenApi`](./AspireShop.Docs.OpenApi)** — OpenAPI document → API reference.
- **[`AspireShop.Docs.Aspire`](./AspireShop.Docs.Aspire)** — Aspire manifest → architecture + configuration reference.
- **[`AspireShop.Docs.Integrations`](./AspireShop.Docs.Integrations)** — project files + NuGet → integrations catalog.

## Prerequisites

- The shop targets `net10.0`, but a **.NET 11 SDK is required** to build: `AspireShop.Docs`
  references the Pennington engine **by project path**, and Pennington multi-targets
  `net10.0;net11.0`, so restore evaluates its `net11.0` TFM. `global.json` pins the SDK version.
  (Consume Pennington from NuGet instead and the .NET 10 SDK is enough — NuGet resolves only the
  `net10.0` assets.)
- A container runtime (Docker/Podman) for PostgreSQL and Redis.

> **Pennington source:** `AspireShop.Docs.csproj` references the engine at
> `..\..\penn\src\Pennington.DocSite\Pennington.DocSite.csproj` — i.e. the Pennington repo must sit at
> `b:\penn`, next to this one. Swap that `ProjectReference` for a `PackageReference` once Pennington
> ships on NuGet, and both the `b:\penn` dependency and the .NET 11 requirement go away.

## Running

Run the whole graph (shop + docs) from the Aspire dashboard:

```bash
dotnet run --project AspireShop.AppHost
```

The dashboard lists every resource, including `docs`. Open the docs endpoint to read the site live.

Build the docs as a standalone static site (no running services needed — uses the committed
fixtures):

```bash
cd AspireShop.Docs
dotnet run -- build           # writes static HTML to output/  (exit 1 on any error)
dotnet run -- diag warnings   # report content issues (broken xref/links, etc.)
```

## Regenerating the data sources

The integration libraries read live data inside the AppHost and fall back to these committed files
for offline/static builds:

- **OpenAPI fixture** (`AspireShop.Docs/openapi/AspireShop.CatalogService.json`) — refreshed
  automatically when `AspireShop.CatalogService` builds.
- **Aspire manifest** (`AspireShop.Docs/aspire-manifest.json`) — refresh after changing the AppHost
  graph: `dotnet run --project AspireShop.AppHost -- --publisher manifest --output-path aspire-manifest.json`,
  then copy the result into `AspireShop.Docs/`. Drives both the architecture and configuration sections.
- **Integrations catalog** (`AspireShop.Docs/integrations.json`) — semi-authored: the package
  set/versions are discovered from the sibling `AspireShop.*` project files and enriched live from
  NuGet; this file is the offline fallback and the source of the authored `resources` mapping and
  `summary`.

## Toward `Pennington.OpenApi` / `Pennington.Aspire`

The three integration libraries are prototypes for future NuGet packages, so they're kept
**dependency-light**: each references only the Pennington engine and `Microsoft.AspNetCore.App` — **no
Aspire references** — and their parsers stay free of Pennington/Aspire types. Acquiring the source
data (HttpClient, service-discovery config, file paths) is the host's job, passed in. That keeps them
trivially testable and easy to graduate later.

The chosen mechanism — an **`IContentService` + `RazorPageSource`** page — surfaces the parsed model
as routed pages with full DocSite chrome without writing any files, and lets each page use every
Pennington feature. A single optional-parameter `@page` route owns a whole section; registering the
integration assembly in `AdditionalRoutingAssemblies` lets the DocSite router dispatch it through the
standard layout (no rewrite middleware). The alternative — generating Markdown into the content tree
before the host builds — also gets full chrome for free and is simpler when static Markdown is all you
need; the routed-page approach here is the right call for richer, request-time rendering.

## Deployment

- **Live container (recommended):** `aspire deploy` ships the docs as a running container alongside
  the services. The API reference stays current (live OpenAPI fetch) and search runs in-process.
- **Static export:** `dotnet run -- build [baseUrl] [outDir]` produces a static site for GitHub
  Pages / Azure Static Web Apps. Data is frozen at build time.

See `/how-to/deploy-the-docs` in the docs for details.
