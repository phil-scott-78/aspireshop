---
title: Deploy the docs
description: Ship the documentation site as a live container or as a static site.
order: 3
uid: how-to.deploy-the-docs
---

The docs site is an ordinary ASP.NET Core app, so you can ship it two ways. They aren't exclusive —
the same project supports both.

## Option A — live container in the Aspire graph (recommended)

Because the docs are a project resource in the AppHost, they deploy with everything else:

```bash
aspire deploy
```

Aspire builds a container image for the docs project and runs it alongside the services. This is
the "self-documenting app" end state:

- The site is **always current**: it fetches the catalog service's OpenAPI document over service
  discovery at startup (the docs resource references `catalogservice`), so the API reference tracks
  the running service.
- **Search runs in-process** (DeweySearch) — there's no separate search backend to operate.
- `WithExternalHttpEndpoints()` makes the site reachable from outside the app network.

> [!NOTE]
> The architecture/topology section is built from the Aspire manifest, which is produced at
> build/publish time and baked into the image — refresh it by re-publishing.

## Option B — static export

Pennington can crawl the running app and emit plain HTML:

```bash tabs=true title="bash"
cd AspireShop.Docs
dotnet run -- build
```

```powershell tabs=true title="PowerShell"
cd AspireShop.Docs
dotnet run -- build
```

That writes a complete static site to `output/` — pages, `sitemap.xml`, `rss.xml`, `llms.txt`, and
the search index — which you can host on GitHub Pages, Azure Static Web Apps, or any CDN. There's no
always-on service to run.

For a sub-path deployment (for example a project site at `/aspire-shop/`), pass the base URL so
links and assets resolve:

```bash
dotnet run -- build /aspire-shop output
```

> [!TIP]
> In static mode the data is frozen at build time. Regenerate (and redeploy) whenever the API or
> the resource graph changes. The live container avoids that by reading the sources at startup.
