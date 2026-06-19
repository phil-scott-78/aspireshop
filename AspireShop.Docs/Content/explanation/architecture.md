---
title: Architecture
description: How the Aspire Shop services, data stores, and orchestration fit together.
uid: explanation.architecture
---

Aspire Shop is a deliberately small microservice system. The point isn't the domain — it's
showing how .NET Aspire composes services, data stores, and tooling into one orchestrated graph.

## The pieces

- **Storefront (`frontend`)** — a Blazor Web App. It's the only resource with an *external*
  endpoint. It reads the catalog over HTTP and manages baskets over gRPC, using Aspire's
  service discovery so it never hardcodes URLs.
- **Catalog (`catalogservice` + `catalogdb` + `catalogdbmanager`)** — a REST API over a
  PostgreSQL database, using EF Core. A separate manager project owns seeding and migrations so
  the API can stay stateless and start fast.
- **Basket (`basketservice` + `basketcache`)** — a gRPC service backed by Redis. Baskets are
  ephemeral key/value data, which is what Redis is good at.

## Why Aspire

Everything above is wired in a single **AppHost** program. Aspire gives each service:

- **Service discovery** — references like `https+http://catalogservice` resolve at runtime.
- **Observability** — OpenTelemetry traces, metrics, and logs flow to the dashboard via the
  shared `ServiceDefaults` project.
- **Health checks and orchestration** — `WaitFor` and health checks sequence startup
  (the catalog API waits for the DB manager; the frontend waits for the catalog).

## Where these docs fit

This documentation site is itself a resource in that same graph (`docs`). That's what makes it
practical to keep it *self-documenting*: the docs can read the catalog service's OpenAPI document
and the Aspire app model directly, and turn them into reference pages that track the code instead
of drifting from it.
