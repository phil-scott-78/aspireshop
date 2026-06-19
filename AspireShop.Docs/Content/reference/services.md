---
title: Services and resources
description: Every resource in the Aspire Shop AppHost graph and how they connect.
order: 1
uid: reference.services
---

The AppHost (`AspireShop.AppHost/AppHost.cs`) defines the whole system as a graph of resources.

## Resources

| Resource | Kind | Depends on | Notes |
| --- | --- | --- | --- |
| `postgres` | PostgreSQL container | — | pgAdmin attached; persistent lifetime |
| `catalogdb` | Database | `postgres` | The catalog database |
| `basketcache` | Redis container | — | Redis Commander attached; data volume |
| `catalogdbmanager` | Project | `catalogdb` | Seeds/migrates the DB; `/reset-db` command |
| `catalogservice` | Project (REST + OpenAPI) | `catalogdb` | Serves `/api/v1/catalog` |
| `basketservice` | Project (gRPC) | `basketcache` | Basket operations |
| `frontend` | Project (Blazor) | `catalogservice`, `basketservice` | External endpoint (the storefront) |
| `docs` | Project (Pennington) | — | This documentation site |

## Catalog API surface

The `catalogservice` exposes:

- `GET /api/v1/catalog/items/type/all` — paged list of all items.
- `GET /api/v1/catalog/items/type/all/brand/{catalogBrandId}` — paged list filtered by brand.
- `GET /api/v1/catalog/items/{catalogItemId}` — a single item.
- `GET /api/v1/catalog/items/{catalogItemId}/image` — an item's image (JPEG).

## Basket service surface

The `basketservice` is gRPC (`Protos/basket.proto`): `GetBasketById`, `UpdateBasket`,
`CheckoutBasket`, and `DeleteBasket`.
