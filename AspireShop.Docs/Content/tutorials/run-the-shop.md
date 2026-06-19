---
title: Run the shop
description: Clone, start the Aspire AppHost, and explore the running system.
order: 1
uid: tutorials.run-the-shop
---

By the end of this tutorial you'll have the full Aspire Shop running locally — storefront,
catalog API, basket service, PostgreSQL, Redis, and these docs — all from one command.

## Prerequisites

- **.NET 10 SDK** (the projects target `net10.0`).
- **A container runtime** — Docker Desktop or Podman — for the PostgreSQL and Redis containers.

## 1. Start the AppHost

The AppHost is the orchestrator. Running it starts every resource in the graph:

```bash tabs=true title="bash"
dotnet run --project AspireShop.AppHost
```

```powershell tabs=true title="PowerShell"
dotnet run --project AspireShop.AppHost
```

The first run pulls the Postgres and Redis container images, so give it a moment.

## 2. Open the dashboard

The console prints a **dashboard** URL (with a login token). Open it. You'll see each resource
and its state:

| Resource | What it is |
| --- | --- |
| `postgres` / `catalogdb` | PostgreSQL container + the catalog database |
| `basketcache` | Redis container backing the shopping basket |
| `catalogdbmanager` | Seeds and migrates the catalog database |
| `catalogservice` | REST + OpenAPI catalog API |
| `basketservice` | gRPC basket service |
| `frontend` | The Blazor storefront (has an external endpoint) |
| `docs` | This documentation site |

## 3. Browse the storefront

From the dashboard, open the **frontend** endpoint (labelled *Online Store*). Browse the
catalog and add items to your basket — that exercises the catalog API, the basket gRPC service,
Postgres, and Redis together.

## 4. Read the docs in-graph

Open the **docs** endpoint from the dashboard — that's this site, running as just another
resource. In development it hot-reloads as you edit Markdown under `Content/`.

## Next steps

- [Reset the database](/how-to/reset-the-database) if you want a clean catalog.
- [Call the catalog API](/how-to/call-the-catalog-api) directly.
- Read the [architecture explanation](/explanation/architecture) to understand the shape.
