---
title: Call the catalog API
description: Hit the catalog REST endpoints directly while the app is running.
order: 2
uid: how-to.call-the-catalog-api
---

The **`catalogservice`** resource exposes a small REST API under `/api/v1/catalog`. Grab its
endpoint URL from the dashboard (the `catalogservice` resource), then call it.

## List catalog items

```bash
# Page through all items (default page size is 8)
curl "$CATALOG/api/v1/catalog/items/type/all"
```

## A single item

```bash
curl "$CATALOG/api/v1/catalog/items/1"
```

## An item's image

```bash
curl "$CATALOG/api/v1/catalog/items/1/image" --output item-1.jpg
```

## Filter by brand

```bash
curl "$CATALOG/api/v1/catalog/items/type/all/brand/1"
```

> [!TIP]
> In development the service also serves an OpenAPI document at `/openapi/v1.json` and an
> interactive [Scalar](https://scalar.com) reference at `/scalar/v1`. The [Reference](/reference)
> section turns that same OpenAPI document into browsable, searchable docs.
